namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Utilities;

/// <summary>
/// One question for <see cref="LicensePathCalculator"/>: "what is this clinician's best path to
/// practising in this state, for this credential?" <paramref name="Key"/> is whatever the caller
/// wants the answer filed under (an application id, a job id).
/// </summary>
public sealed record LicensePathTarget(Guid Key, Guid ClinicianId, Guid DisciplineId, Guid StateId);

/// <summary>
/// Answers many "which license path?" questions with a fixed number of queries, however many there
/// are. It is the shared core behind the job detail's <c>LicensePathForCaller</c> and the
/// applicant list's <c>LicensePathForJob</c> / <c>CompactEligible</c> filter.
/// </summary>
/// <remarks>
/// <para>
/// It loads the reference rows once (states, the compacts that cover the credentials asked about),
/// the clinicians' home states and profile abbreviations once, and their license rows once, then
/// calls <see cref="LicensePlannerEngine.Evaluate"/> in memory for each target with only the
/// target state in the state list. The rules stay in the engine; this class only feeds it, and
/// feeds it exactly what <c>LicensePlannerService.GetMine</c> does: the clinician's license rows,
/// or, when they have entered none, the abbreviations on their profile (taken to be for the
/// credential being asked about), and <c>Clinician.StateId</c> as the home state.
/// </para>
/// <para>
/// A target whose clinician id matches no <c>Clinician</c> (a facility user, an anonymous caller)
/// gets <b>no entry</b> in the result, not <see cref="LicensePathConstants.NotAvailable"/>: the
/// caller is not a clinician, so there is no answer, and "no information" would be a wrong one.
/// </para>
/// </remarks>
public static class LicensePathCalculator
{
    /// <summary>
    /// The paths that count as "licensed or compact-eligible" for the facility's separate
    /// <c>CompactEligible</c> filter (LP-D8). <see cref="LicensePathConstants.CompactExpedited"/> is
    /// included: it is a compact route, though still a separate license to be issued.
    /// </summary>
    public static bool IsLicensedOrCompactEligible(LicensePathConstants path)
        => path is LicensePathConstants.AlreadyLicensed
            or LicensePathConstants.CoveredByMultistate
            or LicensePathConstants.CompactPrivilege
            or LicensePathConstants.CompactExpedited;

    /// <summary>
    /// Evaluates every target. The returned dictionary is keyed by <see cref="LicensePathTarget.Key"/>
    /// and holds an entry only for targets whose clinician exists.
    /// </summary>
    public static async Task<Dictionary<Guid, LicensePathConstants>> Calculate(
        DataContext context, IReadOnlyCollection<LicensePathTarget> targets, DateTime nowUtc)
    {
        var result = new Dictionary<Guid, LicensePathConstants>();
        if (targets.Count == 0) return result;

        var clinicianIds = targets.Select(x => x.ClinicianId).Distinct().ToList();
        var clinicians = await context.Clinician.AsNoTracking()
            .Where(x => clinicianIds.Contains(x.Id))
            .Select(x => new { x.Id, x.StateId, x.LicensedStateAbbrs })
            .ToDictionaryAsync(x => x.Id);
        if (clinicians.Count == 0) return result;

        var states = (await context.State.AsNoTracking().ToListAsync())
            .Select(x => x.ToPlanner())
            .ToList();
        var stateById = states.ToDictionary(x => x.Id);

        var known = targets.Where(x => clinicians.ContainsKey(x.ClinicianId)).ToList();
        var knownClinicianIds = known.Select(x => x.ClinicianId).Distinct().ToList();
        var disciplineIds = known.Select(x => x.DisciplineId).Distinct().ToList();

        var licenseRows = (await context.ClinicianStateLicense.AsNoTracking()
                .Where(x => knownClinicianIds.Contains(x.ClinicianId) && x.StateId != null)
                .Select(x => new { x.ClinicianId, x.StateId, x.DisciplineId, x.IsActive, x.ExpireDate })
                .ToListAsync())
            .GroupBy(x => x.ClinicianId)
            .ToDictionary(
                x => x.Key,
                x => x.Select(r => new PlannerHeldLicense(r.StateId!.Value, r.DisciplineId, r.IsActive, r.ExpireDate)).ToList());

        var compacts = await context.LicensureCompact.AsNoTracking()
            .Include(x => x.MemberList)
            .Include(x => x.DisciplineList)
            .Where(x => x.DisciplineList.Any(d => disciplineIds.Contains(d.DisciplineId)))
            .ToListAsync();
        var compactsByDiscipline = disciplineIds.ToDictionary(
            id => id,
            id => (IReadOnlyCollection<PlannerCompact>)compacts
                .Where(c => c.DisciplineList.Any(d => d.DisciplineId == id))
                .Select(c => c.ToPlanner())
                .ToList());

        var noRequirements = Array.Empty<PlannerRequirement>();

        foreach (var target in known)
        {
            if (!stateById.TryGetValue(target.StateId, out var targetState)) continue;

            var clinician = clinicians[target.ClinicianId];
            var held = licenseRows.TryGetValue(target.ClinicianId, out var rows)
                ? (IReadOnlyCollection<PlannerHeldLicense>)rows
                : [];

            // Same fallback as LicensePlannerService.GetMine: no license rows yet, so trust the
            // clinician-controlled abbreviations, taken to be for the credential being asked about.
            if (held.Count == 0 && clinician.LicensedStateAbbrs is { Count: > 0 } abbrs)
            {
                var set = abbrs.Select(x => x.ToUpperInvariant()).ToHashSet();
                held = states
                    .Where(x => set.Contains(x.Abbr.ToUpperInvariant()))
                    .Select(x => new PlannerHeldLicense(x.Id, target.DisciplineId, true, null))
                    .ToList();
            }

            var evaluated = LicensePlannerEngine.Evaluate(
                target.DisciplineId,
                held,
                clinician.StateId,
                [targetState],
                compactsByDiscipline[target.DisciplineId],
                noRequirements,
                nowUtc);

            if (evaluated.Count > 0)
                result[target.Key] = evaluated[0].Path;
        }

        return result;
    }
}
