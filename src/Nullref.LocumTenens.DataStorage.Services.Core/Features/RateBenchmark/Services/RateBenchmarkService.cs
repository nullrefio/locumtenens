using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Services;

public interface IRateBenchmarkService
{
    /// <summary>Anonymous: typical advertised pay for a market, with the fallback it needed.</summary>
    [QueryMethod]
    Task<RateBenchmarkModel> Get(RateBenchmarkQueryModel query);

    /// <summary>Anonymous: the BLS staff wage for a market's occupation beside what this board advertises, on an hourly axis, with price parity.</summary>
    [QueryMethod]
    Task<PayContextModel> GetPayContext(PayContextQueryModel query);

    /// <summary>Anonymous: how that market's typical pay has moved over recent weeks.</summary>
    [QueryMethod]
    Task<RateTrendModel> GetTrend(RateTrendQueryModel query);

    /// <summary>Anonymous: the weekly pay arithmetic. Stores nothing.</summary>
    [QueryMethod]
    Task<PayCalculatorResultModel> Calculate(PayCalculatorInputModel model);

    /// <summary>Anonymous: the federal per diem for a place.</summary>
    [QueryMethod]
    Task<PerDiemModel> GetPerDiem(PerDiemQueryModel query);

    /// <summary>Facility seats: where a proposed pay rate falls against advertised pay.</summary>
    [QueryMethod]
    Task<RateCheckModel> CheckRate(RateCheckQueryModel query);

    /// <summary>Facility seats: the facility's own open postings priced below the typical range.</summary>
    [QueryMethod]
    Task<ListItemsModel<UnderpricedJobModel>> GetUnderpriced();
}

/// <summary>
/// Reads Rate Benchmarks. Pages read <b>snapshots</b> (<c>PayRateSnapshot</c>), never postings, so a
/// read is a handful of indexed lookups and one facility's rate cannot be recovered from the tool.
/// </summary>
/// <remarks>
/// <para>
/// <b>Fallback.</b> A cell under the posting minimum is never written, so a read that finds no cell
/// widens: the cell as asked → the credential in the state → the specialty nationally. The answer
/// says which it used (<see cref="RateBenchmarkLevelConstants"/>). If none exists the answer is
/// "no data" with every figure null — never zero.
/// </para>
/// <para>
/// <b>One unit per read.</b> Pay is never averaged across comp units. When the caller does not name a
/// unit, the one with the most postings in the market is used.
/// </para>
/// </remarks>
[ScopedLifetime]
public partial class RateBenchmarkService : ServiceBase, IRateBenchmarkService
{
    /// <summary>Not covered by GSA's CONUS rates.</summary>
    private static readonly HashSet<string> NonConusAbbreviations =
        new(StringComparer.OrdinalIgnoreCase) { "AK", "HI", "PR", "GU", "VI", "AS", "MP" };

    private readonly RateBenchmarkSettings _settings;

    public RateBenchmarkService(IServiceConfiguration serviceConfiguration, RateBenchmarkSettings settings)
        : base(serviceConfiguration)
    {
        _settings = settings.ThrowIfArgumentNull();
    }

    // ------------------------------------------------------------------------------------ benchmark

    public async Task<RateBenchmarkModel> Get(RateBenchmarkQueryModel query)
    {
        var market = ResolveMarket(query.DisciplineSlug, query.SpecialtySlug, query.StateSlug);
        var read = await Read(market, query.CompUnit);
        return ToModel(read);
    }

    public async Task<RateTrendModel> GetTrend(RateTrendQueryModel query)
    {
        var market = ResolveMarket(query.DisciplineSlug, query.SpecialtySlug, query.StateSlug);
        var read = await Read(market, query.CompUnit);

        var model = new RateTrendModel { CompUnit = read.Unit, HasData = read.Cell is not null, Level = read.Level };
        if (read.Cell is not { } cell || read.AsOf is not { } asOf)
            return model;

        var from = asOf.AddDays(-7 * query.Weeks);
        var rows = await _context.PayRateSnapshot
            .AsNoTracking()
            .Where(x => x.SnapshotDate >= from
                && x.DisciplineId == cell.DisciplineId
                && x.SpecialtyId == cell.SpecialtyId
                && x.StateId == cell.StateId
                && x.CompUnit == read.Unit)
            .OrderBy(x => x.SnapshotDate)
            .ToListAsync();

        // One point per week: the last snapshot taken in it.
        model.Points = rows
            .GroupBy(x => WeekStart(x.SnapshotDate))
            .OrderBy(x => x.Key)
            .Select(g => g.OrderBy(x => x.SnapshotDate).Last())
            .Select(x => new RateTrendPointModel
            {
                WeekStart = LocalDate.FromDateTime(WeekStart(x.SnapshotDate)),
                PostingCount = x.PostingCount,
                P25 = x.P25,
                Median = x.Median,
                P75 = x.P75,
            })
            .ToList();

        return model;
    }

    // ------------------------------------------------------------------------------------ calculator

    public async Task<PayCalculatorResultModel> Calculate(PayCalculatorInputModel model)
    {
        model.Validate();

        var weeklyTaxable = model.HourlyRate is { } hourly
            ? hourly * model.HoursPerWeek
            : model.WeeklyTaxablePay!.Value;

        var result = PayCalculator.Calculate(
            weeklyTaxable, model.HousingStipendWeekly, model.MealsStipendWeekly, model.HoursPerWeek, model.Weeks);

        // The federal reference sits beside the answer and is never an input to it.
        PerDiemModel? reference = null;
        if (model.UseGsaReference)
        {
            reference = await GetPerDiem(new PerDiemQueryModel { StateSlug = model.StateSlug!, City = model.City });
        }

        return new PayCalculatorResultModel
        {
            WeeklyTaxable = result.WeeklyTaxable,
            WeeklyStipends = result.WeeklyStipends,
            WeeklyGross = result.WeeklyGross,
            ContractTotal = result.ContractTotal,
            BlendedHourly = result.BlendedHourly,
            GsaReference = reference,
        };
    }

    public async Task<PerDiemModel> GetPerDiem(PerDiemQueryModel query)
    {
        var state = _serviceConfiguration.StateResolver.Resolve(query.StateSlug)
            ?? throw new EntityNotFoundException(nameof(_context.State));

        // GSA's standard rate is the standard CONUS rate. Alaska, Hawaii and the territories are
        // not CONUS (their rates are set separately, by the Department of Defense), so the
        // standard row must not be offered for them: no reference is better than a wrong one.
        if (NonConusAbbreviations.Contains(state.Abbr))
            throw new EntityNotFoundException(nameof(_context.GsaPerDiemRate));

        var on = (query.OnDate ?? LocalDate.FromDateTime(_dateService.CurrentDate)).AtMidnight().ToDateTimeUnspecified();

        // The fiscal year that contains the date: it starts on October 1.
        var fiscalYear = on.Month >= 10 ? on.Year + 1 : on.Year;

        var rows = await _context.GsaPerDiemRate
            .AsNoTracking()
            .Where(x => x.FiscalYear == fiscalYear && (x.StateId == state.Id || x.StateId == null))
            .ToListAsync();

        if (rows.Count == 0)
        {
            // No file loaded for that year yet (a start date past the loaded fiscal year). Use the latest
            // year that is loaded, read at the same point in its cycle; the model says which year it is.
            var latest = await _context.GsaPerDiemRate.AsNoTracking().MaxAsync(x => (int?)x.FiscalYear);
            if (latest is null)
                throw new EntityNotFoundException(nameof(_context.GsaPerDiemRate));

            fiscalYear = latest.Value;
            var year = on.Month >= 10 ? fiscalYear - 1 : fiscalYear;
            on = new DateTime(year, on.Month, Math.Min(on.Day, DateTime.DaysInMonth(year, on.Month)));

            rows = await _context.GsaPerDiemRate
                .AsNoTracking()
                .Where(x => x.FiscalYear == fiscalYear && (x.StateId == state.Id || x.StateId == null))
                .ToListAsync();
        }

        var inSeason = rows.Where(x => x.SeasonBegin <= on && on <= x.SeasonEnd).ToList();
        var city = query.City?.Trim();

        // A place GSA names beats the standard rate. Matched against both the destination and the
        // county text ("Birmingham" / "Jefferson") because a clinician types whichever they know.
        var named = string.IsNullOrEmpty(city)
            ? null
            : inSeason
                .Where(x => x.StateId == state.Id)
                .FirstOrDefault(x => Mentions(x.Destination, city) || Mentions(x.County, city));

        var chosen = named
            ?? inSeason.FirstOrDefault(x => x.StateId is null)
            ?? throw new EntityNotFoundException(nameof(_context.GsaPerDiemRate));

        return chosen.ToModel();
    }

    // ------------------------------------------------------------------------------------ facility

    public async Task<RateCheckModel> CheckRate(RateCheckQueryModel query)
    {
        await GetCallerFacilityUser();

        var market = ResolveMarket(query.DisciplineSlug, query.SpecialtySlug, query.StateSlug);
        var read = await Read(market, query.CompUnit);

        var compared = RateStatistics.PostingValue(query.ProposedRate, query.ProposedRateMax);

        return new RateCheckModel
        {
            ComparedRate = compared,
            Benchmark = ToModel(read),
            Band = read.Cell is { } cell ? RateStatistics.Band(compared, cell.P25, cell.P75) : null,
        };
    }

    public async Task<ListItemsModel<UnderpricedJobModel>> GetUnderpriced()
    {
        var seat = await GetCallerFacilityUser();

        var jobs = await _context.Job
            .AsNoTracking()
            .Where(x => x.FacilityId == seat.FacilityId
                && x.IsActive && !x.IsDeleted && x.Status == JobStatusConstants.Published)
            .ToListAsync();

        var applicationCounts = jobs.Count == 0
            ? new Dictionary<Guid, int>()
            : await CountApplications(jobs.Select(x => x.Id).ToList());

        var items = new List<UnderpricedJobModel>();
        var reads = new Dictionary<(Guid, Guid, CompUnitConstants), MarketRead>();

        foreach (var job in jobs)
        {
            var key = (job.SpecialtyId, job.StateId, job.CompUnit);
            if (!reads.TryGetValue(key, out var read))
            {
                var market = new Market(
                    _serviceConfiguration.DisciplineResolver.Resolve(job.DisciplineId),
                    _serviceConfiguration.SpecialtyResolver.Resolve(job.SpecialtyId),
                    _serviceConfiguration.StateResolver.Resolve(job.StateId));
                reads[key] = read = await Read(market, job.CompUnit);
            }

            if (read.Cell is not { } cell) continue;

            var posted = RateStatistics.PostingValue(job.CompValue, job.CompValueMax);
            if (RateStatistics.Band(posted, cell.P25, cell.P75) != RateBandConstants.Low) continue;

            items.Add(new UnderpricedJobModel
            {
                JobId = job.Id,
                ReferenceId = job.ReferenceId,
                Title = job.Title,
                CompUnit = job.CompUnit,
                PostedRate = posted,
                TypicalLow = cell.P25,
                TypicalMedian = cell.Median,
                Level = read.Level!.Value,
                ApplicationCount = applicationCounts.GetValueOrDefault(job.Id),
            });
        }

        // Furthest below the range first: that is the posting most worth looking at.
        return items
            .OrderBy(x => x.PostedRate / x.TypicalLow)
            .ThenBy(x => x.ReferenceId)
            .ToListModel(new SearchCriteriaModel());
    }

    // ------------------------------------------------------------------------------------ the read

    private readonly record struct Market(
        DbEntity.Discipline? Discipline, DbEntity.Specialty? Specialty, DbEntity.State? State);

    private sealed record MarketRead(
        Market Market,
        CompUnitConstants Unit,
        DbEntity.PayRateSnapshot? Cell,
        RateBenchmarkLevelConstants? Level,
        DateTime? AsOf);

    private Market ResolveMarket(string? disciplineSlug, string? specialtySlug, string? stateSlug)
    {
        DbEntity.Discipline? discipline = null;
        DbEntity.Specialty? specialty = null;
        DbEntity.State? state = null;

        if (!string.IsNullOrWhiteSpace(disciplineSlug))
            discipline = _serviceConfiguration.DisciplineResolver.Resolve(disciplineSlug)
                ?? throw new EntityNotFoundException(nameof(_context.Discipline));

        if (!string.IsNullOrWhiteSpace(specialtySlug))
            specialty = _serviceConfiguration.SpecialtyResolver.Resolve(specialtySlug)
                ?? throw new EntityNotFoundException(nameof(_context.Specialty));

        if (!string.IsNullOrWhiteSpace(stateSlug))
            state = _serviceConfiguration.StateResolver.Resolve(stateSlug)
                ?? throw new EntityNotFoundException(nameof(_context.State));

        return new Market(discipline, specialty, state);
    }

    private async Task<MarketRead> Read(Market market, CompUnitConstants? requestedUnit)
    {
        var asOf = await _context.PayRateSnapshot
            .AsNoTracking()
            .MaxAsync(x => (DateTime?)x.SnapshotDate);

        if (asOf is null)
            return new MarketRead(market, requestedUnit ?? CompUnitConstants.Week, null, null, null);

        var candidates = Candidates(market);
        var unit = requestedUnit ?? await ChooseUnit(asOf.Value, candidates);

        foreach (var (level, disciplineId, specialtyId, stateId) in candidates)
        {
            var cell = await FindCell(asOf.Value, disciplineId, specialtyId, stateId, unit);
            if (cell is not null) return new MarketRead(market, unit, cell, level, asOf);
        }

        return new MarketRead(market, unit, null, null, asOf);
    }

    /// <summary>
    /// The cells to try, in order: as asked; the credential in the state (the specialty's own credential
    /// when none was named); the specialty nationally. A step that would repeat an earlier one is dropped.
    /// </summary>
    private static List<(RateBenchmarkLevelConstants Level, Guid? Discipline, Guid? Specialty, Guid? State)> Candidates(Market market)
    {
        var list = new List<(RateBenchmarkLevelConstants, Guid?, Guid?, Guid?)>
        {
            (RateBenchmarkLevelConstants.Requested, market.Discipline?.Id, market.Specialty?.Id, market.State?.Id),
        };

        if (market.Specialty is { } specialty && market.State is { } state)
            list.Add((RateBenchmarkLevelConstants.DisciplineInState, market.Discipline?.Id ?? specialty.DisciplineId, null, state.Id));

        if (market.Specialty is { } thin && market.State is not null)
            list.Add((RateBenchmarkLevelConstants.SpecialtyNationally, null, thin.Id, null));

        return list;
    }

    private async Task<CompUnitConstants> ChooseUnit(
        DateTime asOf,
        List<(RateBenchmarkLevelConstants Level, Guid? Discipline, Guid? Specialty, Guid? State)> candidates)
    {
        foreach (var (_, disciplineId, specialtyId, stateId) in candidates)
        {
            var best = await _context.PayRateSnapshot
                .AsNoTracking()
                .Where(x => x.SnapshotDate == asOf
                    && x.DisciplineId == disciplineId && x.SpecialtyId == specialtyId && x.StateId == stateId)
                .OrderByDescending(x => x.PostingCount)
                .ThenBy(x => x.CompUnit)
                .FirstOrDefaultAsync();
            if (best is not null) return best.CompUnit;
        }

        var national = await _context.PayRateSnapshot
            .AsNoTracking()
            .Where(x => x.SnapshotDate == asOf && x.DisciplineId == null && x.SpecialtyId == null && x.StateId == null)
            .OrderByDescending(x => x.PostingCount)
            .ThenBy(x => x.CompUnit)
            .FirstOrDefaultAsync();

        return national?.CompUnit ?? CompUnitConstants.Week;
    }

    private Task<DbEntity.PayRateSnapshot?> FindCell(
        DateTime asOf, Guid? disciplineId, Guid? specialtyId, Guid? stateId, CompUnitConstants unit)
        => _context.PayRateSnapshot
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.SnapshotDate == asOf
                && x.DisciplineId == disciplineId
                && x.SpecialtyId == specialtyId
                && x.StateId == stateId
                && x.CompUnit == unit);

    private RateBenchmarkModel ToModel(MarketRead read)
    {
        var model = new RateBenchmarkModel
        {
            CompUnit = read.Unit,
            HasData = read.Cell is not null,
            MinimumPostings = _settings.MinimumPostings,
            AsOfDate = read.AsOf is { } asOf ? LocalDate.FromDateTime(asOf) : null,
        };

        if (read.Cell is not { } cell) return model;

        var discipline = _serviceConfiguration.DisciplineResolver.Resolve(cell.DisciplineId);
        var specialty = _serviceConfiguration.SpecialtyResolver.Resolve(cell.SpecialtyId);
        var state = _serviceConfiguration.StateResolver.Resolve(cell.StateId);

        model.Level = read.Level;
        model.DisciplineSlug = discipline?.Slug;
        model.DisciplineName = discipline?.Name;
        model.SpecialtySlug = specialty?.Slug;
        model.SpecialtyName = specialty?.Name;
        model.StateSlug = state?.Slug;
        model.StateName = state?.Name;
        model.PostingCount = cell.PostingCount;
        model.P25 = cell.P25;
        model.Median = cell.Median;
        model.P75 = cell.P75;
        return model;
    }

    private async Task<Dictionary<Guid, int>> CountApplications(List<Guid> jobIds)
    {
        var rows = await _context.JobApplication
            .AsNoTracking()
            .Where(x => jobIds.Contains(x.JobId))
            .Select(x => x.JobId)
            .ToListAsync();

        return rows.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
    }

    /// <summary>Monday of the week containing <paramref name="date"/>.</summary>
    private static DateTime WeekStart(DateTime date)
    {
        var d = date.Date;
        var back = ((int)d.DayOfWeek + 6) % 7;
        return d.AddDays(-back);
    }

    private static bool Mentions(string? text, string needle)
        => !string.IsNullOrWhiteSpace(text) && text.Contains(needle, StringComparison.OrdinalIgnoreCase);

    private async Task<DbEntity.FacilityUser> GetCallerFacilityUser()
    {
        var seat = await _context.FacilityUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId);

        if (seat is null)
            throw new ForbiddenException();

        return seat;
    }
}
