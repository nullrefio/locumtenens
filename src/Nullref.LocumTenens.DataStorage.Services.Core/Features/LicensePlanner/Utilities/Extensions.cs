using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Utilities;

public static class Extensions
{
    private static LocalDate ToDate(DateTime value) => LocalDate.FromDateTime(value);

    public static StateLicensingRequirementModel ToModel(this DbEntity.StateLicensingRequirement item)
    {
        return new StateLicensingRequirementModel
        {
            BoardName = item.BoardName,
            BoardUrl = item.BoardUrl,
            ApplicationFeeUsd = item.ApplicationFeeUsd,
            TypicalProcessingDaysLow = item.TypicalProcessingDaysLow,
            TypicalProcessingDaysHigh = item.TypicalProcessingDaysHigh,
            TemporaryLicenseAvailable = item.TemporaryLicenseAvailable,
            RequiresJurisprudenceExam = item.RequiresJurisprudenceExam,
            RequiresFingerprints = item.RequiresFingerprints,
            Notes = item.Notes,
            SourceUrl = item.SourceUrl,
            AsOfDate = ToDate(item.AsOfDate),
        };
    }

    public static StateLicensingRequirementModel ToModel(this PlannerRequirement item)
    {
        return new StateLicensingRequirementModel
        {
            BoardName = item.BoardName,
            BoardUrl = item.BoardUrl,
            ApplicationFeeUsd = item.ApplicationFeeUsd,
            TypicalProcessingDaysLow = item.DaysLow,
            TypicalProcessingDaysHigh = item.DaysHigh,
            TemporaryLicenseAvailable = item.TemporaryLicenseAvailable,
            RequiresJurisprudenceExam = item.RequiresJurisprudenceExam,
            RequiresFingerprints = item.RequiresFingerprints,
            Notes = item.Notes,
            SourceUrl = item.SourceUrl,
            AsOfDate = ToDate(item.AsOfDate),
        };
    }

    public static LicenseStateResultModel ToModel(this PlannerResult item)
    {
        return new LicenseStateResultModel
        {
            StateId = item.State.Id,
            StateAbbr = item.State.Abbr,
            StateName = item.State.Name,
            StateSlug = item.State.Slug,
            Path = item.Path,
            Reasons = item.Reasons,
            CompactCode = item.Compact?.Code,
            CompactName = item.Compact?.Name,
            CompactNotes = item.TargetMember?.Notes,
            PossibleIfHomeStateIsMember = item.PossibleIfHomeStateIsMember,
            Requirement = item.Requirement?.ToModel(),
            AsOfDate = item.AsOfDate is { } asOf ? ToDate(asOf) : null,
        };
    }

    public static LicensureCompactModel ToModel(this DbEntity.LicensureCompact item, IReadOnlyList<string> disciplineSlugs)
    {
        return new LicensureCompactModel
        {
            Code = item.Code,
            Name = item.Name,
            Kind = item.Kind,
            Description = item.Description,
            OfficialUrl = item.OfficialUrl,
            SourceUrl = item.SourceUrl,
            AsOfDate = ToDate(item.AsOfDate),
            DisciplineSlugs = disciplineSlugs,
            Members = item.MemberList
                .OrderBy(x => x.State.Name, StringComparer.Ordinal)
                .Select(x => new LicensureCompactMemberModel
                {
                    StateAbbr = x.State.Abbr,
                    StateName = x.State.Name,
                    Status = x.Status,
                    EffectiveDate = x.EffectiveDate is { } date ? ToDate(date) : null,
                    Notes = x.Notes,
                    SourceUrl = x.SourceUrl,
                    AsOfDate = ToDate(x.AsOfDate),
                })
                .ToList(),
        };
    }

    public static PlannerCompact ToPlanner(this DbEntity.LicensureCompact item)
    {
        return new PlannerCompact(item.Code, item.Name, item.Kind, item.OfficialUrl, item.AsOfDate,
            item.MemberList
                .Select(x => new PlannerMember(x.StateId, x.Status, x.Notes, x.SourceUrl, x.AsOfDate))
                .ToList());
    }

    public static PlannerRequirement ToPlanner(this DbEntity.StateLicensingRequirement item)
    {
        return new PlannerRequirement(item.StateId, item.BoardName, item.BoardUrl, item.ApplicationFeeUsd,
            item.TypicalProcessingDaysLow, item.TypicalProcessingDaysHigh, item.TemporaryLicenseAvailable,
            item.RequiresJurisprudenceExam, item.RequiresFingerprints, item.Notes, item.SourceUrl, item.AsOfDate);
    }

    public static PlannerState ToPlanner(this DbEntity.State item)
        => new(item.Id, item.Abbr, item.Name, item.Slug, item.IsJobLocation);
}
