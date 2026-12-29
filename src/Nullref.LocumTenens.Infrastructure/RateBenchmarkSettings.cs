namespace Nullref.LocumTenens.Infrastructure;

/// <summary>
/// Bound from the <c>RateBenchmarks</c> configuration section. Read by the snapshot job and the
/// benchmark reads in <c>Services.Core/Features/RateBenchmark</c>.
/// </summary>
public class RateBenchmarkSettings
{
    /// <summary>
    /// A snapshot cell with fewer open postings than this is not written, so it can never show a
    /// number: one facility's rate cannot be read back out of the tool, and a median of two
    /// postings is not a market. Reads then fall back to the next wider cell.
    /// </summary>
    public int MinimumPostings { get; set; } = 5;

    /// <summary>Snapshots older than this many months are pruned by the daily job.</summary>
    public int RetentionMonths { get; set; } = 18;

    /// <summary>The UTC hour at which the daily snapshot job runs (0-23).</summary>
    public int SnapshotHourUtc { get; set; } = 3;

    /// <summary>
    /// Whether the API process runs the daily snapshot job. On by default; off in the API integration
    /// tests so a background job never writes to their in-memory database mid-test.
    /// </summary>
    public bool SnapshotWorkerEnabled { get; set; } = true;
}
