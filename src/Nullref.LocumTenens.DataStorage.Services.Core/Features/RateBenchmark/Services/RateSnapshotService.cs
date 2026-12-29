using Microsoft.Extensions.Logging;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Services;

/// <summary>
/// Builds the day's pay snapshot from the open postings. Not an API surface: it is called by the
/// daily hosted job in the API project (and by the seeder's history back-fill, which uses the same
/// arithmetic), so it carries no <c>[QueryMethod]</c>.
/// </summary>
public interface IRateSnapshotService
{
    /// <summary>
    /// Replaces the snapshot for <paramref name="day"/> (its date part, UTC) with one computed from the
    /// postings open now. Idempotent: running a date twice leaves one snapshot, not two. Returns the
    /// number of cells written.
    /// </summary>
    Task<int> ComputeSnapshot(DateTime day);

    /// <summary>Deletes snapshots older than the retention window. Returns the number of rows removed.</summary>
    Task<int> PruneOld(DateTime today);
}

/// <summary>
/// Rate Benchmarks' aggregate. Percentiles are computed in C# over the grouped values rather than with
/// <c>percentile_cont</c> in SQL, for the reason <c>HiringAnalyticsService</c> aggregates in memory:
/// the in-memory provider behind the tests cannot translate it. Revisit only if the posting count makes
/// the single projection below too slow.
/// </summary>
[ScopedLifetime]
public class RateSnapshotService : ServiceBase, IRateSnapshotService
{
    private readonly RateBenchmarkSettings _settings;

    public RateSnapshotService(IServiceConfiguration serviceConfiguration, RateBenchmarkSettings settings)
        : base(serviceConfiguration)
    {
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task<int> ComputeSnapshot(DateTime day)
    {
        var date = day.Date;

        // What counts as "open" is the same filter every public read uses: a published, active, live row.
        var rows = await _context.Job
            .AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted && x.Status == JobStatusConstants.Published)
            .Select(x => new { x.DisciplineId, x.SpecialtyId, x.StateId, x.CompUnit, x.CompValue, x.CompValueMax })
            .ToListAsync();

        var facts = rows
            .Select(x => new PostingRateFact(
                x.DisciplineId, x.SpecialtyId, x.StateId, x.CompUnit,
                RateStatistics.PostingValue(x.CompValue, x.CompValueMax)));

        var cells = RateStatistics.ComputeCells(facts, _settings.MinimumPostings);

        // Rewrite the day rather than update it: the set of cells a day has changes as postings open and close.
        var existing = await _context.PayRateSnapshot.Where(x => x.SnapshotDate == date).ToListAsync();
        _context.PayRateSnapshot.RemoveRange(existing);

        _context.PayRateSnapshot.AddRange(cells.Select(x => new DbEntity.PayRateSnapshot
        {
            SnapshotDate = date,
            DisciplineId = x.DisciplineId,
            SpecialtyId = x.SpecialtyId,
            StateId = x.StateId,
            CompUnit = x.Unit,
            PostingCount = x.PostingCount,
            P25 = x.P25,
            Median = x.Median,
            P75 = x.P75,
        }));

        await _context.SaveChangesAsync();
        _logger.LogInformation("Pay snapshot for {Date:yyyy-MM-dd}: {Cells} cells from {Postings} open postings.", date, cells.Count, rows.Count);

        return cells.Count;
    }

    public async Task<int> PruneOld(DateTime today)
    {
        var cutoff = today.Date.AddMonths(-_settings.RetentionMonths);
        var old = await _context.PayRateSnapshot.Where(x => x.SnapshotDate < cutoff).ToListAsync();
        if (old.Count == 0) return 0;

        _context.PayRateSnapshot.RemoveRange(old);
        await _context.SaveChangesAsync();
        return old.Count;
    }
}
