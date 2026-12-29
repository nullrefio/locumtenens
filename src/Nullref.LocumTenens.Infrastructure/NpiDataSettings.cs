namespace Nullref.LocumTenens.Infrastructure;

/// <summary>
/// Bound from the <c>NpiData</c> configuration section. Points
/// <c>Features.NpiData.Services.NpiDataGateway</c> (Services.Core) at the NpiData API
/// (<c>https://npidata.cc</c>, source in <c>C:\code\npi</c>) — an open, unauthenticated API over
/// the public NPI registry. Only the server ever calls it; the browser never does.
/// </summary>
/// <remarks>
/// Like <see cref="GeoLocationSettings"/>, there is deliberately no "required" check: an
/// unreachable registry means NPI checks stay "not checked" and the market brief shows its last
/// snapshot, which is a degraded feature and not a reason to refuse to boot.
/// </remarks>
public class NpiDataSettings
{
    /// <summary>The NpiData API's base URL (no trailing path; the client adds <c>/api/v1</c> routes itself).</summary>
    public string BaseUrl { get; set; } = "https://npidata.cc";

    /// <summary>How long a single-NPI verify may take before it is treated as an outage.</summary>
    public int VerifyTimeoutSeconds { get; set; } = 10;

    /// <summary>
    /// How long a market brief may take. Measured at 17–18 seconds for a state brief, so this is
    /// generous on purpose; only the background refresh waits this long, never a page request.
    /// </summary>
    public int BriefTimeoutSeconds { get; set; } = 90;

    /// <summary>Whether the background refresh runs at all. Turn off where nothing should call the public registry.</summary>
    public bool WorkerEnabled { get; set; } = true;

    /// <summary>Hours between refresh passes.</summary>
    public int WorkerIntervalHours { get; set; } = 24;

    /// <summary>Most market briefs refreshed per pass (each takes about 17 seconds upstream).</summary>
    public int MaxBriefsPerRun { get; set; } = 12;

    /// <summary>A stored brief older than this many days is refreshed.</summary>
    public int BriefStaleAfterDays { get; set; } = 7;

    /// <summary>Most clinician NPI results re-checked per pass.</summary>
    public int RecheckBatchSize { get; set; } = 100;
}
