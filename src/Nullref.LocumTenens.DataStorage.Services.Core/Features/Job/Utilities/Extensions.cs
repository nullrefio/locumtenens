using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Utilities;

public static class Extensions
{
    /// <summary>
    /// The five navigations every job mapper touches. Lazy loading and proxies are both off, so a
    /// missing <c>Include</c> here is a null reference in <see cref="ToListModel"/> rather than a
    /// silent extra query — which is the trade this repo wants, but it means every query feeding a
    /// mapper has to go through this.
    /// </summary>
    public static IQueryable<DbEntity.Job> WithJobIncludes(this IQueryable<DbEntity.Job> source)
        => source
            .Include(x => x.Discipline)
            .Include(x => x.Specialty)
            .Include(x => x.JobType)
            .Include(x => x.State).ThenInclude(x => x.Region)
            .Include(x => x.Facility);

    /// <summary>
    /// What the owning facility's own reads need on top of <see cref="WithJobIncludes"/>: the
    /// applications, so a board row can say how many came in.
    /// </summary>
    /// <remarks>
    /// This is a real cost — it pulls every application row for every posting on the page — and it
    /// is paid only on the facility's own board, which is one facility's postings behind a login
    /// rather than the public catalog. The alternative, a second grouped query joined in memory,
    /// buys back that cost at the price of the count and the rows being read at two different
    /// instants; on a page that exists to be looked at rather than reconciled, the simpler thing
    /// that is always self-consistent is the better trade. Revisit it if a facility with thousands
    /// of applications per posting ever turns up.
    /// </remarks>
    public static IQueryable<DbEntity.Job> WithFacilityJobIncludes(this IQueryable<DbEntity.Job> source)
        => source.WithJobIncludes().Include(x => x.JobApplicationList);

    /// <summary>
    /// The full posting.
    /// </summary>
    /// <param name="facilityView">
    /// True only for the owning facility's own read. It is what unlocks the numbers that belong to
    /// the employer rather than to the public — the ZIP the posting was geocoded from, its view and
    /// application counts. This flag is the single place that decision is made; no caller decides
    /// it by omitting a field.
    /// </param>
    public static JobModel ToModel(this DbEntity.Job item, bool facilityView = false)
    {
        return new JobModel
        {
            JobId = item.Id,
            ReferenceId = item.ReferenceId,
            Title = item.Title,
            Summary = item.Summary,
            SpecialtyId = item.SpecialtyId,
            Specialty = item.Specialty.Name,
            SpecialtySlug = item.Specialty.Slug,
            DisciplineId = item.DisciplineId,
            Discipline = item.Discipline.Name,
            DisciplineSlug = item.Discipline.Slug,
            JobTypeId = item.JobTypeId,
            JobType = item.JobType.Name,
            StateId = item.StateId,
            State = item.State.Name,
            StateAbbr = item.State.Abbr,
            StateSlug = item.State.Slug,
            RegionId = item.State.RegionId,
            Region = item.State.Region.Name,
            City = item.City ?? string.Empty,
            FacilityId = item.FacilityId,
            Facility = item.Facility.Name,
            Setting = item.Setting,
            StartDate = item.StartDate.ToLocalDateTime(),
            EndDate = item.EndDate?.ToLocalDateTime(),
            DurationWeeks = item.DurationWeeks,
            HoursPerWeek = item.HoursPerWeek,
            Shift = item.Shift,
            Call = item.Call,
            CompUnit = item.CompUnit,
            CompValue = item.CompValue,
            CompValueMax = item.CompValueMax,
            IsTelehealth = item.IsTelehealth,
            PostedDate = item.PostedDate.ToLocalDateTime(),
            PostedDaysAgo = item.PostedDate.ToPostedDaysAgo(),
            Featured = item.IsFeatured,
            Hot = item.IsHot,
            OpenPositions = item.OpenPositions,
            Latitude = item.Latitude,
            Longitude = item.Longitude,
            CountyFips = item.CountyFips,
            Status = item.Status,
            Zip = facilityView ? item.Zip : null,
            FilledDate = item.FilledDate?.ToLocalDateTime(),
            ViewCount = facilityView ? item.ViewCount : null,
            ApplicationCount = facilityView ? item.JobApplicationList.Count : null,
            Requirements = (item.Requirements ?? []).ToList(),
            Description = (item.Description ?? []).ToList(),
            Highlights = (item.Highlights ?? []).ToList(),
            IsBoardCertificationRequired = item.IsBoardCertificationRequired,
            FacilitySetting = item.Facility.Setting,
            FacilityCity = item.Facility.City,
            FacilityBedCount = item.Facility.BedCount,
            FacilitySlug = item.Facility.Slug,
        };
    }

    /// <summary>
    /// One result card. See <see cref="ToModel"/> for what <paramref name="facilityView"/> unlocks
    /// and why it is a parameter rather than a second mapper.
    /// </summary>
    public static JobListModel ToListModel(this DbEntity.Job item, bool facilityView = false)
    {
        return new JobListModel
        {
            JobId = item.Id,
            ReferenceId = item.ReferenceId,
            Title = item.Title,
            Summary = item.Summary,
            SpecialtyId = item.SpecialtyId,
            Specialty = item.Specialty.Name,
            SpecialtySlug = item.Specialty.Slug,
            DisciplineId = item.DisciplineId,
            Discipline = item.Discipline.Name,
            DisciplineSlug = item.Discipline.Slug,
            JobTypeId = item.JobTypeId,
            JobType = item.JobType.Name,
            StateId = item.StateId,
            State = item.State.Name,
            StateAbbr = item.State.Abbr,
            StateSlug = item.State.Slug,
            RegionId = item.State.RegionId,
            Region = item.State.Region.Name,
            City = item.City ?? string.Empty,
            FacilityId = item.FacilityId,
            Facility = item.Facility.Name,
            Setting = item.Setting,
            StartDate = item.StartDate.ToLocalDateTime(),
            EndDate = item.EndDate?.ToLocalDateTime(),
            DurationWeeks = item.DurationWeeks,
            HoursPerWeek = item.HoursPerWeek,
            Shift = item.Shift,
            Call = item.Call,
            CompUnit = item.CompUnit,
            CompValue = item.CompValue,
            CompValueMax = item.CompValueMax,
            IsTelehealth = item.IsTelehealth,
            PostedDate = item.PostedDate.ToLocalDateTime(),
            PostedDaysAgo = item.PostedDate.ToPostedDaysAgo(),
            Featured = item.IsFeatured,
            Hot = item.IsHot,
            OpenPositions = item.OpenPositions,
            Latitude = item.Latitude,
            Longitude = item.Longitude,
            CountyFips = item.CountyFips,
            Status = item.Status,
            ViewCount = facilityView ? item.ViewCount : null,
            ApplicationCount = facilityView ? item.JobApplicationList.Count : null,
        };
    }

    public static JobFacetModel ToFacetModel(this DbEntity.Specialty item, int count)
        => new()
        {
            Id = item.Id,
            Name = item.Name,
            Slug = item.Slug,
            DisciplineId = item.DisciplineId,
            Count = count,
        };

    public static JobFacetModel ToFacetModel(this DbEntity.Discipline item, int count)
        => new()
        {
            Id = item.Id,
            Name = item.Name,
            Slug = item.Slug,
            Count = count,
        };

    public static JobFacetModel ToFacetModel(this DbEntity.State item, int count)
        => new()
        {
            Id = item.Id,
            Name = item.Name,
            Slug = item.Slug,
            Count = count,
        };

    internal static int ToPostedDaysAgo(this DateTime item) => Math.Max(0, (DateTime.UtcNow.Date - item.Date).Days);
}
