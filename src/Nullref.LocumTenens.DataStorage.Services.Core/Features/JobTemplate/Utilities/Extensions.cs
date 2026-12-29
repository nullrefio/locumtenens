using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Utilities;

public static class Extensions
{
    /// <summary>
    /// Every navigation the template mappers touch. Lazy loading and proxies are both off, so a
    /// query that skips one of these is a null reference in the mapper rather than a silent extra
    /// round trip — which is the trade this repo wants, and why every call site goes through here.
    /// <c>State</c> is the only optional one: a template is allowed not to say where it is.
    /// </summary>
    public static IQueryable<DbEntity.JobTemplate> WithTemplateIncludes(this IQueryable<DbEntity.JobTemplate> source)
        => source
            .Include(x => x.Facility)
            .Include(x => x.Discipline)
            .Include(x => x.Specialty)
            .Include(x => x.JobType)
            .Include(x => x.State);

    public static JobTemplateModel ToModel(this DbEntity.JobTemplate item)
    {
        return new JobTemplateModel
        {
            JobTemplateId = item.Id,
            FacilityId = item.FacilityId,
            Facility = item.Facility.Name,
            Name = item.Name,
            Title = item.Title,
            Summary = item.Summary,
            DisciplineId = item.DisciplineId,
            Discipline = item.Discipline.Name,
            DisciplineSlug = item.Discipline.Slug,
            SpecialtyId = item.SpecialtyId,
            Specialty = item.Specialty.Name,
            SpecialtySlug = item.Specialty.Slug,
            JobTypeId = item.JobTypeId,
            JobType = item.JobType.Name,
            StateId = item.StateId,
            State = item.State?.Name,
            StateAbbr = item.State?.Abbr,
            City = item.City,
            Zip = item.Zip,
            Setting = item.Setting,
            DurationWeeks = item.DurationWeeks,
            HoursPerWeek = item.HoursPerWeek,
            Shift = item.Shift,
            Call = item.Call,
            CompUnit = item.CompUnit,
            CompValue = item.CompValue,
            CompValueMax = item.CompValueMax,
            IsTelehealth = item.IsTelehealth,
            IsBoardCertificationRequired = item.IsBoardCertificationRequired,
            Requirements = (item.Requirements ?? []).ToList(),
            Description = (item.Description ?? []).ToList(),
            Highlights = (item.Highlights ?? []).ToList(),
            CreatedByFacilityUserId = item.CreatedByFacilityUserId,
            UseCount = item.UseCount,
            LastUsedTimestamp = item.LastUsedTimestamp?.ToLocalDateTime(),
            CreatedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
        };
    }

    public static JobTemplateListModel ToListModel(this DbEntity.JobTemplate item)
    {
        return new JobTemplateListModel
        {
            JobTemplateId = item.Id,
            FacilityId = item.FacilityId,
            Name = item.Name,
            Title = item.Title,
            Summary = item.Summary,
            DisciplineId = item.DisciplineId,
            Discipline = item.Discipline.Name,
            SpecialtyId = item.SpecialtyId,
            Specialty = item.Specialty.Name,
            JobTypeId = item.JobTypeId,
            JobType = item.JobType.Name,
            StateId = item.StateId,
            StateAbbr = item.State?.Abbr,
            City = item.City,
            DurationWeeks = item.DurationWeeks,
            CompUnit = item.CompUnit,
            CompValue = item.CompValue,
            CompValueMax = item.CompValueMax,
            UseCount = item.UseCount,
            LastUsedTimestamp = item.LastUsedTimestamp?.ToLocalDateTime(),
            CreatedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
        };
    }
}
