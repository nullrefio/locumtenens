using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Services;

/// <summary>
/// The county half of the market data service (phase 2): HRSA shortage-area designations by county, and the
/// "location insight" for one job. Public data except <see cref="CountyShortagePointModel.DemoPostings"/>.
/// </summary>
public partial class MarketDataService
{
    private const string NotDesignatedCaveat =
        "Shading shows geographic designations: the area is short of providers. Many counties also have designations for a population group or a facility (a health center, a clinic, a prison), shown apart because they say a group or a site is underserved, not the county. " +
        "Scores run 0 to 26 and a higher score means a greater shortage. Only a geographic designation qualifies for the Medicare 10% HPSA bonus; a clinician should confirm the status of a site with HRSA.";

    // Most rural first.
    private static readonly string[] RuralOrder = ["Rural", "Partially Rural", "Non-Rural", "Unknown"];

    public async Task<CountyShortageModel> GetCountyShortage(CountyShortageQueryModel query)
    {
        if (string.IsNullOrWhiteSpace(query.State))
            throw new RequestValidationException(nameof(query.State), "Choose a state.");

        var term = query.State.Trim();
        var state = await _context.State.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IsJobLocation && (x.Slug == term.ToLower() || x.Abbr == term.ToUpper()))
            ?? throw new RequestValidationException(nameof(query.State), "That state is not available.");
        var discipline = query.Discipline ?? ShortageDisciplineConstants.Primary;

        var counties = await _context.CountyProfile.AsNoTracking()
            .Where(x => x.StateId == state.Id)
            .OrderBy(x => x.Name)
            .ToListAsync();
        var designations = (await _context.ShortageAreaCounty.AsNoTracking()
                .Where(x => x.StateId == state.Id && x.Discipline == discipline)
                .ToListAsync())
            .ToDictionary(x => x.CountyFips);
        var postings = (await _context.Job.AsNoTracking()
                .Where(x => x.IsActive && !x.IsDeleted && x.Status == JobStatusConstants.Published
                    && x.StateId == state.Id && x.CountyFips != null)
                .GroupBy(x => x.CountyFips!)
                .Select(g => new { Fips = g.Key, Count = g.Count() })
                .ToListAsync())
            .ToDictionary(x => x.Fips, x => x.Count);

        var points = counties.Select(county =>
        {
            designations.TryGetValue(county.CountyFips, out var row);
            return new CountyShortagePointModel
            {
                CountyFips = county.CountyFips,
                Name = county.Name,
                Population = county.Population,
                IsDesignated = row is not null,
                IsGeographic = row?.HasGeographic ?? false,
                GeographicScore = row?.GeographicMaxScore,
                Coverage = row?.GeographicCoverage,
                OtherScore = row?.OtherMaxScore,
                MaxScore = row?.MaxScore,
                HasGeographic = row?.HasGeographic ?? false,
                RuralStatus = row?.RuralStatus,
                DesignationCount = row?.DesignationCount ?? 0,
                DesignatedPopulation = row?.DesignatedPopulation,
                DemoPostings = postings.GetValueOrDefault(county.CountyFips),
            };
        }).ToList();

        return new CountyShortageModel
        {
            StateAbbr = state.Abbr,
            StateName = state.Name,
            StateSlug = state.Slug,
            Discipline = discipline,
            CountyCount = points.Count,
            DesignatedCount = points.Count(x => x.IsDesignated),
            GeographicCount = points.Count(x => x.IsGeographic),
            GeographicWholeCount = points.Count(x => x.Coverage == ShortageCoverageConstants.Whole),
            OtherOnlyCount = points.Count(x => x.IsDesignated && !x.IsGeographic),
            Counties = points,
            Sources = await ReadSources(HpsaKey, CountyProfileKey, BoundariesKey),
            Caveat = NotDesignatedCaveat,
        };
    }

    public async Task<LocationInsightModel> GetLocationInsight(LocationInsightQueryModel query)
    {
        if (string.IsNullOrWhiteSpace(query.JobReferenceId))
            throw new RequestValidationException(nameof(query.JobReferenceId), "Name a job.");

        var referenceId = JobReferenceIdGenerator.Normalize(query.JobReferenceId);
        var job = await _context.Job.AsNoTracking()
            .Include(x => x.State)
            .Include(x => x.Discipline)
            .Include(x => x.Specialty)
            .Where(x => x.IsActive && !x.IsDeleted && x.Status == JobStatusConstants.Published)
            .FirstOrDefaultAsync(x => x.ReferenceId == referenceId)
            .ThrowIfNotFoundAsync(nameof(_context.Job));

        var sourceKeys = new List<string>();

        DbEntity.CountyProfile? county = null;
        var shortages = new List<DbEntity.ShortageAreaCounty>();
        if (job.CountyFips is not null)
        {
            sourceKeys.Add(ZipKey);
            county = await _context.CountyProfile.AsNoTracking().FirstOrDefaultAsync(x => x.CountyFips == job.CountyFips);
            if (county is not null) sourceKeys.Add(CountyProfileKey);
            shortages = await _context.ShortageAreaCounty.AsNoTracking()
                .Where(x => x.CountyFips == job.CountyFips)
                .OrderBy(x => x.Discipline)
                .ToListAsync();
            sourceKeys.Add(HpsaKey);
        }

        var parity = await _context.PriceParity.AsNoTracking()
            .Where(x => x.StateId == job.StateId && x.AllItems != null)
            .OrderByDescending(x => x.Year)
            .FirstOrDefaultAsync();
        if (parity is not null) sourceKeys.Add(BeaKey);

        var profession = MarketProfessionMap.FindForPosting(job.Discipline.Code, job.Specialty.Slug);
        decimal? outlook = null;
        if (profession is not null)
        {
            outlook = await _context.WorkforceProjection.AsNoTracking()
                .Where(x => x.StateId == job.StateId && x.Profession == profession.HrsaProfession
                    && x.Rurality == TotalRurality && x.Year == DefaultProjectionYear)
                .Select(x => x.Adequacy)
                .FirstOrDefaultAsync();
            sourceKeys.Add(HrsaKey);
        }

        var rural = shortages.Select(x => x.RuralStatus).Where(x => x is not null)
            .OrderBy(x => Array.IndexOf(RuralOrder, x) is var i && i < 0 ? int.MaxValue : i)
            .FirstOrDefault();

        return new LocationInsightModel
        {
            JobReferenceId = job.ReferenceId,
            StateAbbr = job.State.Abbr,
            StateName = job.State.Name,
            StateSlug = job.State.Slug,
            CountyFips = job.CountyFips,
            CountyName = county?.Name,
            CountyPopulation = county?.Population,
            MedianGrossRent = county?.MedianGrossRent,
            MedianHouseholdIncome = county?.MedianHouseholdIncome,
            RuralStatus = rural,
            Shortages = shortages.Select(x => new LocationShortageModel
            {
                Discipline = x.Discipline,
                MaxScore = x.MaxScore,
                HasGeographic = x.HasGeographic,
                GeographicScore = x.GeographicMaxScore,
                Coverage = x.GeographicCoverage,
                OtherScore = x.OtherMaxScore,
                DesignationCount = x.DesignationCount,
            }).ToList(),
            StatePriceParity = parity?.AllItems,
            Profession = profession?.Key,
            ProfessionLabel = profession?.Label,
            OutlookYear = profession is null ? null : DefaultProjectionYear,
            StateOutlook = outlook,
            Sources = await ReadSources(sourceKeys.Distinct().ToArray()),
        };
    }
}
