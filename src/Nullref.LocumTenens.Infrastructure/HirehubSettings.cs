namespace Nullref.LocumTenens.Infrastructure;

/// <summary>
/// Bound from the <c>Hirehub</c> configuration section. Points
/// <c>Nullref.LocumTenens.Integrations.Hirehub</c> at the HireHub Integration API, the applicant
/// tracking platform jobs, candidates and applications are pushed to.
/// </summary>
/// <remarks>
/// Off by default: <see cref="Enabled"/> is the kill switch, and every push and sync quietly does
/// nothing until it is on and <see cref="ApiToken"/> is set. The token (<c>hh_...</c>) is created for
/// the integration client in HireHub under Admin &gt; Integrations and is never committed - a
/// deployment supplies it as <c>Hirehub__ApiToken</c>.
/// </remarks>
public class HirehubSettings
{
    public const string DefaultBaseUrl = "https://integration.hirehub.cc";

    /// <summary>The kill switch. While false nothing leaves the building.</summary>
    public bool Enabled { get; set; }

    private readonly object _storedLock = new();
    private bool _configurationCaptured;
    private bool _configuredEnabled;
    private string _configuredApiToken = string.Empty;

    /// <summary>The API host only - the client's paths already carry <c>/api/v1</c>.</summary>
    public string BaseUrl { get; set; } = DefaultBaseUrl;

    /// <summary>The integration client's API token (<c>hh_...</c>). Empty in every committed file.</summary>
    public string ApiToken { get; set; } = string.Empty;

    /// <summary>
    /// The public website's root, used to build the link back to a job
    /// (<c>{SiteBaseUrl}/{specialty}-jobs/{state}/job-{referenceId}</c>) and to a candidate's public
    /// profile. Empty leaves those links out.
    /// </summary>
    public string SiteBaseUrl { get; set; } = "https://www.locumtenens.cc";

    /// <summary>The ISO currency sent with a job's pay range.</summary>
    public string Currency { get; set; } = "USD";

    /// <summary>
    /// Also list an open job on the company's HireHub career site as an external job pointing back
    /// at <see cref="SiteBaseUrl"/>. Needs <see cref="SiteBaseUrl"/> and a pay range on the job.
    /// </summary>
    public bool PostJobsToCareerSite { get; set; }

    /// <summary>How many rows a sync loads from the database at a time.</summary>
    public int SyncBatchSize { get; set; } = 100;

    /// <summary>
    /// How many requests a sync lets itself start per minute. HireHub allows 600 per integration
    /// client, so the default leaves a little room for whatever else shares the client. 0 turns the
    /// pacing off (the tests do).
    /// </summary>
    public int SyncRequestsPerMinute { get; set; } = 540;

    /// <summary>
    /// How often, in minutes, the background worker queues a sync of what changed since the last
    /// clean one, without anyone pressing the button. 0 turns automatic syncing off (the Admin
    /// screen's Sync button works either way). It never starts the very first sync: that is left to
    /// a person, because it sends every user and HireHub emails each new one.
    /// </summary>
    public int AutoSyncIntervalMinutes { get; set; } = 15;

    /// <summary>
    /// How many times a sync waits out a 429 (<c>Retry-After</c>) and retries the same record
    /// before giving up and stopping the run. Only a sync waits; a push made while saving a record
    /// never does.
    /// </summary>
    public int RateLimitRetries { get; set; } = 5;

    /// <summary>The longest a sync waits for a single <c>Retry-After</c>, in seconds.</summary>
    public int MaxRateLimitWaitSeconds { get; set; } = 90;

    /// <summary>
    /// Applies the credentials a site admin saved on the Admin screen over what configuration says.
    /// A stored token wins and switches the integration on or off by <paramref name="storedEnabled"/>;
    /// no stored token puts the configured values (<c>Hirehub:Enabled</c>, <c>Hirehub:ApiToken</c>)
    /// back. The singleton is read by the services on every call, so this takes effect at once.
    /// </summary>
    public void ApplyStored(string? storedToken, bool storedEnabled)
    {
        lock (_storedLock)
        {
            if (!_configurationCaptured)
            {
                _configuredEnabled = Enabled;
                _configuredApiToken = ApiToken;
                _configurationCaptured = true;
            }

            if (!string.IsNullOrWhiteSpace(storedToken))
            {
                ApiToken = storedToken.Trim();
                Enabled = storedEnabled;
            }
            else
            {
                ApiToken = _configuredApiToken;
                Enabled = _configuredEnabled;
            }
        }
    }

    /// <summary>Whether <c>Hirehub:ApiToken</c> was supplied by configuration (an environment variable), as opposed to the Admin screen.</summary>
    public bool HasConfiguredToken
    {
        get
        {
            lock (_storedLock)
            {
                return !string.IsNullOrWhiteSpace(_configurationCaptured ? _configuredApiToken : ApiToken);
            }
        }
    }

    /// <summary>True when a call to HireHub can actually be made.</summary>
    public bool IsConfigured =>
        Enabled
        && !string.IsNullOrWhiteSpace(ApiToken)
        && Uri.TryCreate(BaseUrl, UriKind.Absolute, out _);
}
