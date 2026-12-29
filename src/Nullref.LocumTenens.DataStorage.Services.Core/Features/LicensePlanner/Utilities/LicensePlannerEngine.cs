namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Utilities;

/// <summary>A state as the engine sees it: no entity, no DbContext.</summary>
public sealed record PlannerState(Guid Id, string Abbr, string Name, string Slug, bool IsLicensedLocation);

/// <summary>A license the clinician holds, reduced to what the rules read.</summary>
public sealed record PlannerHeldLicense(Guid StateId, Guid? DisciplineId, bool IsActive, DateTime? ExpireDate);

/// <summary>One state's membership of a compact, with how far it has got.</summary>
public sealed record PlannerMember(Guid StateId, CompactMemberStatusConstants Status, string? Notes, string SourceUrl, DateTime AsOfDate);

/// <summary>A compact restricted to the discipline being planned for.</summary>
public sealed record PlannerCompact(
    string Code, string Name, CompactKindConstants Kind, string OfficialUrl, DateTime AsOfDate,
    IReadOnlyList<PlannerMember> Members);

/// <summary>One <c>state_licensing_requirement</c> row for the discipline being planned for.</summary>
public sealed record PlannerRequirement(
    Guid StateId, string BoardName, string BoardUrl, decimal? ApplicationFeeUsd,
    int? DaysLow, int? DaysHigh, bool? TemporaryLicenseAvailable, bool? RequiresJurisprudenceExam,
    bool? RequiresFingerprints, string? Notes, string SourceUrl, DateTime AsOfDate);

/// <summary>The engine's answer for one state.</summary>
public sealed record PlannerResult(
    PlannerState State, LicensePathConstants Path, IReadOnlyList<string> Reasons,
    PlannerCompact? Compact, PlannerMember? TargetMember, PlannerRequirement? Requirement,
    DateTime? AsOfDate, bool PossibleIfHomeStateIsMember);

/// <summary>
/// The License Planner's rules, as one pure function. Takes no <c>DbContext</c> and no clock — the
/// caller passes <paramref name="nowUtc"/> — so every rule is testable without a database.
/// </summary>
/// <remarks>
/// Preference order per state: already licensed, covered by a multistate license, practice
/// privilege, expedited license, standard application, not available. A compact member only ever
/// counts when its status is <see cref="CompactMemberStatusConstants.Issuing"/>: being enacted in
/// law is not the same as issuing anything. Multistate and privilege routes (and the expedited
/// route) also need a qualifying, current license in the clinician's home state.
/// </remarks>
public static class LicensePlannerEngine
{
    public static IReadOnlyList<PlannerResult> Evaluate(
        Guid disciplineId,
        IReadOnlyCollection<PlannerHeldLicense> held,
        Guid? homeStateId,
        IReadOnlyCollection<PlannerState> states,
        IReadOnlyCollection<PlannerCompact> compacts,
        IReadOnlyCollection<PlannerRequirement> requirements,
        DateTime nowUtc)
    {
        var current = held
            .Where(x => x.DisciplineId == disciplineId && x.IsActive && (x.ExpireDate is null || x.ExpireDate > nowUtc))
            .ToList();
        var licensedStateIds = current.Select(x => x.StateId).ToHashSet();
        var requirementByState = requirements.GroupBy(x => x.StateId).ToDictionary(x => x.Key, x => x.First());

        var homeHasQualifyingLicense = homeStateId is { } home && licensedStateIds.Contains(home);

        var results = new List<PlannerResult>(states.Count);
        foreach (var state in states.OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            requirementByState.TryGetValue(state.Id, out var requirement);

            if (!state.IsLicensedLocation)
            {
                results.Add(new PlannerResult(state, LicensePathConstants.NotAvailable,
                    ["This location does not issue its own licenses."], null, null, null, null, false));
                continue;
            }

            if (licensedStateIds.Contains(state.Id))
            {
                results.Add(new PlannerResult(state, LicensePathConstants.AlreadyLicensed,
                    [$"You hold an active {state.Abbr} license for this credential."],
                    null, null, requirement, requirement?.AsOfDate, false));
                continue;
            }

            var route = FindCompactRoute(state, homeStateId, homeHasQualifyingLicense, compacts, requirement);
            results.Add(route ?? Standard(state, requirement, compacts, homeStateId));
        }

        return results;
    }

    private static PlannerResult? FindCompactRoute(
        PlannerState target, Guid? homeStateId, bool homeHasQualifyingLicense,
        IReadOnlyCollection<PlannerCompact> compacts, PlannerRequirement? requirement)
    {
        if (homeStateId is not { } home || !homeHasQualifyingLicense) return null;

        foreach (var kind in new[] { CompactKindConstants.MultistateLicense, CompactKindConstants.PracticePrivilege, CompactKindConstants.ExpeditedLicense })
        {
            foreach (var compact in compacts.Where(x => x.Kind == kind).OrderBy(x => x.Code, StringComparer.Ordinal))
            {
                var homeMember = compact.Members.FirstOrDefault(x => x.StateId == home && x.Status == CompactMemberStatusConstants.Issuing);
                var targetMember = compact.Members.FirstOrDefault(x => x.StateId == target.Id && x.Status == CompactMemberStatusConstants.Issuing);
                if (homeMember is null || targetMember is null) continue;

                var asOf = new[] { compact.AsOfDate, homeMember.AsOfDate, targetMember.AsOfDate }.Min();
                return kind switch
                {
                    CompactKindConstants.MultistateLicense => new PlannerResult(target,
                        LicensePathConstants.CoveredByMultistate,
                        [$"Your {compact.Code} multistate license from your home state is valid in {target.Abbr}."],
                        compact, targetMember, requirement, asOf, false),
                    CompactKindConstants.PracticePrivilege => new PlannerResult(target,
                        LicensePathConstants.CompactPrivilege,
                        [$"The {compact.Code} lets you practise in {target.Abbr} under your home license, subject to its limits."],
                        compact, targetMember, requirement, asOf, false),
                    _ => new PlannerResult(target,
                        LicensePathConstants.CompactExpedited,
                        [$"The {compact.Code} is a faster route to a full {target.Abbr} license. It is still a separate license."],
                        compact, targetMember, requirement, asOf, false),
                };
            }
        }

        return null;
    }

    private static PlannerResult Standard(
        PlannerState state, PlannerRequirement? requirement,
        IReadOnlyCollection<PlannerCompact> compacts, Guid? homeStateId)
    {
        // Without a home state, any issuing compact into this state is only a possibility.
        var possible = homeStateId is null && compacts.Any(c => c.Members.Any(
            m => m.StateId == state.Id && m.Status == CompactMemberStatusConstants.Issuing));

        var reasons = new List<string> { $"No compact route applies, so apply to the {state.Abbr} board directly." };
        if (possible) reasons.Add("A compact route may be possible if your home state is a member.");

        return new PlannerResult(state, LicensePathConstants.StandardApplication, reasons,
            null, null, requirement, requirement?.AsOfDate, possible);
    }
}
