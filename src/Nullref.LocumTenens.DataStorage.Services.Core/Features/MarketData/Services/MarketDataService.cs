using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Services;

public interface IMarketDataService
{
    /// <summary>Anonymous: every public source behind the market panels, with its publisher, as-of date and licence.</summary>
    [QueryMethod]
    Task<ListItemsModel<MarketSourceModel>> GetSources();

    /// <summary>Anonymous: the professions the market pages offer.</summary>
    [QueryMethod]
    Task<ListItemsModel<MarketProfessionModel>> GetProfessions();

    /// <summary>Anonymous: one public measure for every state (projected adequacy, nursing-home agency share, hospital contract labor, price parity).</summary>
    [QueryMethod]
    Task<StateMetricModel> GetStateMetric(StateMetricQueryModel query);

    /// <summary>Anonymous: the Indeed Hiring Lab postings index since 2020 for the healthcare sectors.</summary>
    [QueryMethod]
    Task<PostingsIndexModel> GetPostingsIndex(PostingsIndexQueryModel query);

    /// <summary>Anonymous: per state, real projected adequacy, real staff wage and the demo postings on this board.</summary>
    [QueryMethod]
    Task<ShortagePayModel> GetShortagePay(ShortagePayQueryModel query);

    /// <summary>Anonymous: every county of a state with its HRSA shortage-area designation (primary care, dental or mental health).</summary>
    [QueryMethod]
    Task<CountyShortageModel> GetCountyShortage(CountyShortageQueryModel query);

    /// <summary>Anonymous: what the public data says about where one job is (county, shortage areas, rent, price level, outlook).</summary>
    [QueryMethod]
    Task<LocationInsightModel> GetLocationInsight(LocationInsightQueryModel query);

    /// <summary>Anonymous: HRSA's supply and demand projection for a profession, 2023 to 2038, nationally or for one state.</summary>
    [QueryMethod]
    Task<ProjectionModel> GetProjection(ProjectionQueryModel query);

    /// <summary>Anonymous: what a state's hospitals and nursing homes spend on agency labor, as counts and shares; no facility is named.</summary>
    [QueryMethod]
    Task<StateBuyersModel> GetStateBuyers(StateBuyersQueryModel query);

    /// <summary>The calling facility's market from public data: its county's shortage status and how real hospitals and nursing homes in its state use agency labor. Facility users only.</summary>
    [QueryMethod]
    Task<FacilityMarketModel> GetFacilityMarket();
}

/// <summary>
/// Reads the market data reference tables (market data plan): real public aggregates loaded by the
/// seeder's market data loader, plus, for the scatter only, a count of this board's seeded postings.
/// </summary>
/// <remarks>
/// <para>
/// <b>Public and demo never mix silently.</b> Every response carries the <see cref="MarketSourceModel"/>s its
/// figures came from. The one demo figure here, <see cref="ShortagePayPointModel.DemoPostings"/>, is named for
/// what it is in the model and the website labels it "demo postings".
/// </para>
/// <para>
/// <b>A figure nobody published is null with a note, never zero.</b> A ratio whose denominator is zero, or
/// built on fewer than <see cref="MinimumReports"/> hospital reports, is null as well.
/// </para>
/// <para>
/// Everything read here changes only when the loader runs, so the website may cache a response hard.
/// </para>
/// </remarks>
[ScopedLifetime]
public partial class MarketDataService : ServiceBase, IMarketDataService
{
    /// <summary>A state's hospital contract-labor share needs at least this many cost reports with salaries to be shown.</summary>
    internal const int MinimumReports = 5;

    internal const string UnitFraction = "Fraction";
    internal const string UnitIndex = "Index";

    private const int DefaultProjectionYear = 2038;
    private const string TotalRurality = "Total";
    private const string NotPublished = "not published";

    // The source keys the build script writes into manifest.json.
    internal const string HrsaKey = "hrsa-projections";
    internal const string BlsKey = "bls-oews";
    internal const string BeaKey = "bea-rpp";
    internal const string CostReportKey = "cms-cost-report";
    internal const string PbjKey = "cms-pbj";
    internal const string IndeedKey = "indeed-postings";
    internal const string HpsaKey = "hrsa-hpsa";
    internal const string CountyProfileKey = "census-county";
    internal const string BoundariesKey = "census-boundaries";
    internal const string ZipKey = "geonames-zip";

    public MarketDataService(IServiceConfiguration serviceConfiguration) : base(serviceConfiguration)
    {
    }

    // ------------------------------------------------------------------------------------ sources

    public async Task<ListItemsModel<MarketSourceModel>> GetSources()
    {
        var sources = await _context.MarketDataSource.AsNoTracking().OrderBy(x => x.Name).ToListAsync();
        return sources.Select(ToModel).ToListModel(new SearchCriteriaModel());
    }

    public Task<ListItemsModel<MarketProfessionModel>> GetProfessions()
    {
        var items = MarketProfessionMap.All
            .Select(x => new MarketProfessionModel { Key = x.Key, Label = x.Label, Group = x.Group })
            .ToListModel(new SearchCriteriaModel());
        return Task.FromResult(items);
    }

    // ------------------------------------------------------------------------------------ state metrics

    public async Task<StateMetricModel> GetStateMetric(StateMetricQueryModel query)
    {
        var metric = query.Metric
            ?? throw new RequestValidationException(nameof(query.Metric), "Choose a measure to map.");

        return metric switch
        {
            MarketMetricConstants.ProjectedAdequacy => await ProjectedAdequacy(query),
            MarketMetricConstants.NursingHomeAgencyShare => await NursingHomeAgencyShare(),
            MarketMetricConstants.HospitalContractLaborShare => await HospitalContractLaborShare(),
            MarketMetricConstants.PriceParity => await PriceParityMetric(),
            _ => throw new RequestValidationException(nameof(query.Metric), "That measure is not available."),
        };
    }

    private async Task<StateMetricModel> ProjectedAdequacy(StateMetricQueryModel query)
    {
        var profession = RequireProfession(query.Profession, nameof(query.Profession));
        var year = query.Year ?? DefaultProjectionYear;
        var states = await ReadStates();

        var rows = await _context.WorkforceProjection.AsNoTracking()
            .Where(x => x.Profession == profession.HrsaProfession && x.Rurality == TotalRurality && x.Year == year)
            .ToListAsync();

        var national = rows.FirstOrDefault(x => x.StateId is null);
        var byState = rows.Where(x => x.StateId is not null).ToDictionary(x => x.StateId!.Value);

        var points = states.Select(state =>
        {
            byState.TryGetValue(state.Id, out var row);
            return Point(state, row?.Adequacy, row is null ? "not in the HRSA file" : NotPublished);
        }).ToList();

        return new StateMetricModel
        {
            Metric = MarketMetricConstants.ProjectedAdequacy,
            Title = $"{profession.Label}: projected supply as a share of demand, {year}",
            Unit = UnitFraction,
            Profession = profession.Key,
            ProfessionLabel = profession.Label,
            Period = year.ToString(),
            NationalValue = national?.Adequacy,
            States = points,
            Sources = await ReadSources(HrsaKey),
            Caveat = "HRSA model output in full-time equivalents, rounded by HRSA, not head counts. The projection changes with each release, and some states publish no supply for a profession.",
        };
    }

    private async Task<StateMetricModel> NursingHomeAgencyShare()
    {
        var states = await ReadStates();
        var quarter = await _context.NursingHomeStaffingState.AsNoTracking().MaxAsync(x => x.Quarter);
        var rows = quarter is null
            ? []
            : await _context.NursingHomeStaffingState.AsNoTracking().Where(x => x.Quarter == quarter).ToListAsync();
        var byState = rows.ToDictionary(x => x.StateId);

        static decimal? Share(DbEntity.NursingHomeStaffingState x)
        {
            var total = x.RnHours + x.LpnHours + x.CnaHours;
            return total > 0 ? (x.RnContractHours + x.LpnContractHours + x.CnaContractHours) / total : null;
        }

        var points = states.Select(state =>
        {
            byState.TryGetValue(state.Id, out var row);
            var value = row is null ? null : Share(row);
            return Point(state, value, NotPublished);
        }).ToList();

        decimal? nationalValue = null;
        var allHours = rows.Sum(x => x.RnHours + x.LpnHours + x.CnaHours);
        if (allHours > 0)
            nationalValue = rows.Sum(x => x.RnContractHours + x.LpnContractHours + x.CnaContractHours) / allHours;

        return new StateMetricModel
        {
            Metric = MarketMetricConstants.NursingHomeAgencyShare,
            Title = "Nursing homes: share of RN, LPN and nursing-assistant hours bought from staffing agencies",
            Unit = UnitFraction,
            Period = quarter ?? "not published",
            NationalValue = nationalValue,
            States = points,
            Sources = await ReadSources(PbjKey),
            Caveat = "Nursing homes only, direct-care hours only (directors of nursing and administrative RNs are left out). CMS Payroll-Based Journal covers nursing homes, not hospitals.",
        };
    }

    private async Task<StateMetricModel> HospitalContractLaborShare()
    {
        var states = await ReadStates();
        var rows = await _context.HospitalContractLaborState.AsNoTracking().ToListAsync();
        var byState = rows.ToDictionary(x => x.StateId);

        var points = states.Select(state =>
        {
            if (!byState.TryGetValue(state.Id, out var row))
                return Point(state, null, NotPublished);
            if (row.ReportsWithSalaries < MinimumReports || row.TotalSalaries <= 0)
                return Point(state, null, $"fewer than {MinimumReports} reports");
            return Point(state, row.ContractLaborOnSalariedReports / row.TotalSalaries, null);
        }).ToList();

        var totalSalaries = rows.Sum(x => x.TotalSalaries);
        decimal? nationalValue = totalSalaries > 0 ? rows.Sum(x => x.ContractLaborOnSalariedReports) / totalSalaries : null;

        var sources = await ReadSources(CostReportKey);
        return new StateMetricModel
        {
            Metric = MarketMetricConstants.HospitalContractLaborShare,
            Title = "Hospitals: contract labor for direct patient care as a share of total salaries",
            Unit = UnitFraction,
            Period = sources.FirstOrDefault()?.AsOf ?? "not published",
            NationalValue = nationalValue,
            States = points,
            Sources = sources,
            Caveat = "Self-reported by hospitals and a year or more old. The contract-labor line is not split by profession, and a blank line is counted as none claimed. A state with fewer than five reports is not shown.",
        };
    }

    private async Task<StateMetricModel> PriceParityMetric()
    {
        var states = await ReadStates();
        var year = await _context.PriceParity.AsNoTracking().MaxAsync(x => (int?)x.Year);
        var rows = year is null
            ? []
            : await _context.PriceParity.AsNoTracking().Where(x => x.Year == year).ToListAsync();
        var byState = rows.Where(x => x.StateId is not null).ToDictionary(x => x.StateId!.Value);

        var points = states.Select(state =>
        {
            byState.TryGetValue(state.Id, out var row);
            return Point(state, row?.AllItems, NotPublished);
        }).ToList();

        return new StateMetricModel
        {
            Metric = MarketMetricConstants.PriceParity,
            Title = "Price level: regional price parity, all items (US = 100)",
            Unit = UnitIndex,
            Period = year?.ToString() ?? "not published",
            NationalValue = rows.FirstOrDefault(x => x.StateId is null)?.AllItems,
            States = points,
            Sources = await ReadSources(BeaKey),
            Caveat = "What the same basket of goods and services costs in the state relative to the national average. A 2024 figure until BEA's next release.",
        };
    }

    // ------------------------------------------------------------------------------------ postings index

    public async Task<PostingsIndexModel> GetPostingsIndex(PostingsIndexQueryModel query)
    {
        var rows = _context.PostingsIndex.AsNoTracking().Where(x => x.Series == "total");
        if (!string.IsNullOrEmpty(query.Sector))
            rows = rows.Where(x => x.Sector == query.Sector);

        var all = await rows.OrderBy(x => x.Sector).ThenBy(x => x.Date).ToListAsync();

        var series = all
            .GroupBy(x => x.Sector)
            .Select(g => new PostingsIndexSeriesModel
            {
                Sector = g.Key,
                Points = g.Select(x => new PostingsIndexPointModel
                {
                    Date = LocalDate.FromDateTime(x.Date),
                    Value = x.IndexValue,
                }).ToList(),
            })
            .ToList();

        return new PostingsIndexModel
        {
            Series = series,
            Baseline = "1 February 2020 = 100",
            LatestDate = all.Count == 0 ? null : LocalDate.FromDateTime(all.Max(x => x.Date)),
            Sources = await ReadSources(IndeedKey),
            Caveat = "Counts job postings on Indeed, nationally, not hires and not postings on this site. One point a week, from Indeed's seven-day average.",
        };
    }

    // ------------------------------------------------------------------------------------ shortage meets pay

    public async Task<ShortagePayModel> GetShortagePay(ShortagePayQueryModel query)
    {
        var profession = RequireProfession(query.Profession, nameof(query.Profession));
        var year = query.Year ?? DefaultProjectionYear;
        var states = await ReadStates();

        var projections = await _context.WorkforceProjection.AsNoTracking()
            .Where(x => x.Profession == profession.HrsaProfession && x.Rurality == TotalRurality
                && x.Year == year && x.StateId != null)
            .ToListAsync();
        var adequacy = projections.ToDictionary(x => x.StateId!.Value, x => x.Adequacy);

        var wageYear = await _context.OccupationWage.AsNoTracking()
            .Where(x => x.SocCode == profession.SocCode)
            .MaxAsync(x => (int?)x.Year);
        var wageRows = wageYear is null
            ? []
            : await _context.OccupationWage.AsNoTracking()
                .Where(x => x.SocCode == profession.SocCode && x.Year == wageYear && x.StateId != null)
                .ToListAsync();
        var wages = wageRows.ToDictionary(x => x.StateId!.Value);
        var wageTitle = wageRows.Select(x => x.Title).FirstOrDefault() ?? profession.Label;

        var postings = await CountDemoPostings(profession);

        var points = states.Select(state =>
        {
            wages.TryGetValue(state.Id, out var wage);
            var medianWage = wage?.AnnualMedian;
            return new ShortagePayPointModel
            {
                StateAbbr = state.Abbr,
                StateName = state.Name,
                StateSlug = state.Slug,
                Adequacy = adequacy.GetValueOrDefault(state.Id),
                MedianAnnualWage = medianWage,
                WageNote = medianWage is null ? (wage?.MedianNote ?? NotPublished) : null,
                DemoPostings = postings.GetValueOrDefault(state.Id),
            };
        }).ToList();

        return new ShortagePayModel
        {
            Profession = profession.Key,
            ProfessionLabel = profession.Label,
            Year = year,
            WageOccupation = $"{wageTitle} ({profession.SocCode})",
            WageYear = wageYear ?? 0,
            States = points,
            Sources = await ReadSources(HrsaKey, BlsKey),
            Caveat = "Projected adequacy is HRSA model output. Wages are what employers report to BLS for staff in the occupation: they exclude the self-employed, are not locum tenens pay, and BLS prints no median where it is top-coded.",
        };
    }

    /// <summary>
    /// Open, published seeded postings per state that count as the profession: its credentials and, for
    /// physicians, its specialties. This is the one demo number on the market pages.
    /// </summary>
    private async Task<Dictionary<Guid, int>> CountDemoPostings(MarketProfession profession)
    {
        var disciplineIds = await _context.Discipline.AsNoTracking()
            .Where(x => profession.DisciplineCodes.Contains(x.Code))
            .Select(x => x.Id)
            .ToListAsync();
        if (disciplineIds.Count == 0) return [];

        var jobs = _context.Job.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted && x.Status == JobStatusConstants.Published
                && disciplineIds.Contains(x.DisciplineId));

        if (profession.SpecialtySlugs.Length > 0)
        {
            var specialtyIds = await _context.Specialty.AsNoTracking()
                .Where(x => profession.SpecialtySlugs.Contains(x.Slug))
                .Select(x => x.Id)
                .ToListAsync();
            jobs = jobs.Where(x => specialtyIds.Contains(x.SpecialtyId));
        }

        var counts = await jobs.GroupBy(x => x.StateId)
            .Select(g => new { StateId = g.Key, Count = g.Count() })
            .ToListAsync();
        return counts.ToDictionary(x => x.StateId, x => x.Count);
    }

    // ------------------------------------------------------------------------------------ helpers

    private static MarketProfession RequireProfession(string? key, string field)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new RequestValidationException(field, "Choose a profession.");
        return MarketProfessionMap.Find(key)
            ?? throw new RequestValidationException(field, "That profession is not available.");
    }

    /// <summary>The 50 states and DC, which are the job locations; the public files have no rows for territories or military postings.</summary>
    private Task<List<DbEntity.State>> ReadStates()
        => _context.State.AsNoTracking().Where(x => x.IsJobLocation).OrderBy(x => x.Name).ToListAsync();

    private async Task<List<MarketSourceModel>> ReadSources(params string[] keys)
    {
        var rows = await _context.MarketDataSource.AsNoTracking()
            .Where(x => keys.Contains(x.Key))
            .OrderBy(x => x.Name)
            .ToListAsync();
        return rows.Select(ToModel).ToList();
    }

    private static StateMetricPointModel Point(DbEntity.State state, decimal? value, string? note) => new()
    {
        StateAbbr = state.Abbr,
        StateName = state.Name,
        StateSlug = state.Slug,
        Value = value,
        Note = value is null ? note : null,
    };

    internal static MarketSourceModel ToSourceModel(DbEntity.MarketDataSource item) => ToModel(item);

    private static MarketSourceModel ToModel(DbEntity.MarketDataSource item) => new()
    {
        Key = item.Key,
        Name = item.Name,
        Publisher = item.Publisher,
        Url = item.Url,
        Licence = item.Licence,
        AsOf = item.AsOf,
        RowCount = item.RowCount,
    };
}
