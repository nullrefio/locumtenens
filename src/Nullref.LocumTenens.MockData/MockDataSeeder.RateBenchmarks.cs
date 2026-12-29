namespace Nullref.LocumTenens.MockData;

/// <summary>
/// Rate Benchmarks demo data: the federal per diem reference and the snapshot history behind the
/// trend chart.
/// </summary>
/// <remarks>
/// The GSA rows are <b>not</b> synthetic: they are GSA's published FY2027 rates, loaded from the
/// embedded CSV with the source URL and the date the file was validated, and (like the licensing
/// reference data) never moved by <c>RebaseTimestampsToToday</c>. The snapshot rows are derived from
/// the seeded postings. Today's snapshot is the exact aggregate; the weeks before it are
/// <b>invented history</b> — today's figures scaled by a small, deterministic per-market drift — so a
/// freshly seeded database has a trend to draw. Every page that reads them says demo data is loaded.
/// </remarks>
public static partial class MockDataSeeder
{
    private const string GsaResourceName = "Nullref.LocumTenens.MockData.Resources.RateBenchmarks.gsa_per_diem_fy2027.csv";
    private const string GsaFileName = "gsa_per_diem_fy2027.csv";
    private const int GsaFiscalYear = 2027;
    private const string GsaSourceUrl = "https://www.gsa.gov/travel/plan-a-trip/per-diem-rates/per-diem-files";

    /// <summary>The date GSA's FY2027 workbook was validated ("Validated090126").</summary>
    private static readonly DateTime _gsaAsOfDate = new(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly string[] _gsaHeader =
        ["StateAbbr", "Destination", "County", "SeasonBegin", "SeasonEnd", "LodgingNightly", "MealsDaily"];

    /// <summary>A snapshot cell needs this many postings to be written (mirrors <c>RateBenchmarkSettings.MinimumPostings</c>).</summary>
    private const int SnapshotMinimumPostings = 5;

    /// <summary>History is written a week apart: the trend reads one point per week, so more rows would never be shown.</summary>
    private const int SnapshotHistoryWeeks = 13;

    /// <summary>
    /// Loads GSA's per diem file. Idempotent by (fiscal year, state, destination, season start): an
    /// existing row is updated, a missing one added, nothing deleted. Throws
    /// <see cref="InvalidDataException"/> naming the line on an unknown state or a bad value. Does not call
    /// <c>SaveChanges</c>.
    /// </summary>
    private static void AddGsaPerDiemRates(DataContext context, Dictionary<string, State> states, ILogger? logger)
    {
        var assembly = typeof(MockDataSeeder).Assembly;
        using var stream = assembly.GetManifestResourceStream(GsaResourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{GsaResourceName}' not found; is Resources/RateBenchmarks/{GsaFileName} an EmbeddedResource in the .csproj?");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        var table = LicensingCsv.Parse(GsaFileName, reader.ReadToEnd(), _gsaHeader);

        var existing = context.GsaPerDiemRate
            .Where(x => x.FiscalYear == GsaFiscalYear)
            .ToList()
            .ToDictionary(x => (x.StateId, x.Destination, x.SeasonBegin));

        var seen = new Dictionary<(Guid?, string, DateTime), int>();
        var count = 0;

        foreach (var record in table.Records)
        {
            var abbr = record.Optional("StateAbbr");
            Guid? stateId = null;
            if (abbr is not null)
            {
                if (!states.TryGetValue(abbr, out var state))
                    throw record.Error($"unknown state abbreviation '{abbr}'.");
                stateId = state.Id;
            }

            var destination = record.Required("Destination", GsaPerDiemRate.MaxLengthValues.Destination);
            var county = record.OptionalText("County", GsaPerDiemRate.MaxLengthValues.County);
            var seasonBegin = record.RequiredDate("SeasonBegin");
            var seasonEnd = record.RequiredDate("SeasonEnd");
            if (seasonEnd < seasonBegin)
                throw record.Error("SeasonEnd is before SeasonBegin.");

            var lodging = record.OptionalInt("LodgingNightly") ?? throw record.Error("column 'LodgingNightly' is required but blank.");
            var meals = record.OptionalInt("MealsDaily") ?? throw record.Error("column 'MealsDaily' is required but blank.");
            if (lodging <= 0 || meals <= 0)
                throw record.Error("a per diem rate must be positive.");

            var key = (stateId, destination, seasonBegin);
            if (!seen.TryAdd(key, record.Line))
                throw record.Error($"duplicate rate for '{destination}' starting {seasonBegin:yyyy-MM-dd} (first on line {seen[key]}).");

            if (!existing.TryGetValue((stateId, destination, seasonBegin), out var row))
            {
                row = new GsaPerDiemRate { FiscalYear = GsaFiscalYear, StateId = stateId, Destination = destination, SeasonBegin = seasonBegin };
                context.GsaPerDiemRate.Add(row);
            }

            row.County = county;
            row.SeasonEnd = seasonEnd;
            row.LodgingNightly = lodging;
            row.MealsDaily = meals;
            row.SourceUrl = GsaSourceUrl;
            row.AsOfDate = _gsaAsOfDate;
            count++;
        }

        logger?.LogInformation("Loaded {Count} GSA FY{Year} per diem rates.", count, GsaFiscalYear);
    }

    /// <summary>
    /// Writes today's pay snapshot from the seeded postings, and thirteen weeks of history before it.
    /// Today's is exact (the same arithmetic the daily job runs); the history is today's figures scaled
    /// by a deterministic per-market drift, so a freshly seeded database has a believable trend.
    /// </summary>
    private static void AddRateSnapshotHistory(DataContext context, ILogger? logger)
    {
        var today = DateTime.UtcNow.Date;

        var facts = context.Job
            .Where(x => x.IsActive && !x.IsDeleted && x.Status == JobStatusConstants.Published)
            .Select(x => new { x.DisciplineId, x.SpecialtyId, x.StateId, x.CompUnit, x.CompValue, x.CompValueMax })
            .ToList()
            .Select(x => new PostingRateFact(
                x.DisciplineId, x.SpecialtyId, x.StateId, x.CompUnit,
                RateStatistics.PostingValue(x.CompValue, x.CompValueMax)))
            .ToList();

        var cells = RateStatistics.ComputeCells(facts, SnapshotMinimumPostings);

        // A seeded generator of its own, so the snapshot history cannot move the draws of anything seeded before it.
        var rng = Mulberry32(RandomSeed ^ 0x52415445);
        var rows = new List<PayRateSnapshot>(cells.Count * (SnapshotHistoryWeeks + 1));

        foreach (var cell in cells)
        {
            // Drift over the whole window: most markets move a few percent, a few move more.
            var totalDrift = -0.04 + (rng() * 0.11);

            for (var week = 0; week <= SnapshotHistoryWeeks; week++)
            {
                var weeksAgo = SnapshotHistoryWeeks - week;
                var scale = weeksAgo == 0
                    ? 1.0
                    : 1.0 - (totalDrift * weeksAgo / SnapshotHistoryWeeks) + ((rng() - 0.5) * 0.012);

                rows.Add(new PayRateSnapshot
                {
                    SnapshotDate = today.AddDays(-7 * weeksAgo),
                    DisciplineId = cell.DisciplineId,
                    SpecialtyId = cell.SpecialtyId,
                    StateId = cell.StateId,
                    CompUnit = cell.Unit,
                    PostingCount = weeksAgo == 0
                        ? cell.PostingCount
                        : Math.Max(SnapshotMinimumPostings, (int)Math.Round(cell.PostingCount * (0.92 + (rng() * 0.16)))),
                    P25 = Scale(cell.P25, scale),
                    Median = Scale(cell.Median, scale),
                    P75 = Scale(cell.P75, scale),
                });
            }
        }

        context.PayRateSnapshot.AddRange(rows);
        logger?.LogInformation("Wrote {Rows} pay snapshot rows ({Cells} cells, {Weeks} weeks of history).", rows.Count, cells.Count, SnapshotHistoryWeeks);

        static decimal Scale(decimal value, double scale) => Math.Round(value * (decimal)scale, 2, MidpointRounding.AwayFromZero);
    }
}
