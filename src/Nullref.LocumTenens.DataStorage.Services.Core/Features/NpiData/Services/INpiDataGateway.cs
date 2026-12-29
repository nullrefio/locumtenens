using Microsoft.Extensions.Logging;
using Nullref.NpiData.ApiClient;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiData.Services;

/// <summary>
/// The result of asking the registry whether an NPI and last name belong to the same active
/// provider. <see cref="Reachable"/> separates "the registry said no" from "we could not ask":
/// only the first may ever be recorded as a mismatch.
/// </summary>
/// <param name="Reachable">False when the call failed, timed out or was refused. Then the other two are meaningless.</param>
/// <param name="IsMatch">An active provider with this NPI and last name exists.</param>
/// <param name="IsExcluded">The provider appears on an exclusion list. Never shown to facilities.</param>
public readonly record struct NpiVerifyOutcome(bool Reachable, bool IsMatch, bool IsExcluded)
{
    public static NpiVerifyOutcome Unreachable => new(false, false, false);
}

/// <summary>
/// The two registry details kept for a matched NPI. Everything else the registry knows about a
/// provider (addresses, phone numbers, licenses) is deliberately not read into this application.
/// </summary>
public sealed record NpiProviderSummary(string? Specialty, string? State);

/// <summary>
/// The registry figures this application keeps from a market brief. Read straight from the JSON
/// rather than through the generated <c>MarketClient</c>: the published client package wires
/// NodaTime date handling into only some of its area clients, and the market area is not one of
/// them, so every brief (each carries <c>asOf</c> dates) fails to deserialize through it.
/// </summary>
public sealed record NpiMarketBrief(
    int ProviderCount,
    double? Per100k,
    double? StatePer100k,
    double? NationalPer100k,
    double? RetirementExposure,
    double? KnownGraduationShare,
    int NewNpiLast90Days,
    int NewNpiLast12Months,
    string? Source);

/// <summary>
/// The only door to the NpiData API. Every call is server-side, bounded by a timeout, and
/// <b>never throws</b>: an outage or a bad response is a normal outcome callers already handle.
/// </summary>
public interface INpiDataGateway
{
    /// <summary>Checks one NPI + last name pair. Returns <see cref="NpiVerifyOutcome.Unreachable"/> on any failure.</summary>
    Task<NpiVerifyOutcome> Verify(string npi, string lastName);

    /// <summary>The practice state and primary specialty of one NPI. <c>null</c> on any failure, including an unknown NPI.</summary>
    Task<NpiProviderSummary?> GetProviderSummary(string npi);

    /// <summary>
    /// The market brief for a registry specialty slug, optionally narrowed to a state. Slow
    /// upstream (about 17 s for a state), so only the background refresh calls it. <c>null</c> on any failure.
    /// </summary>
    Task<NpiMarketBrief?> GetMarketBrief(string registrySlug, string? state);

    /// <summary>The largest employing organizations for a specialty in a state. <c>null</c> on any failure.</summary>
    Task<IReadOnlyList<OrganizationListModel>?> GetEmployers(string registrySlug, string state, int count);
}

/// <summary>
/// Calls the NpiData API through the generated <see cref="ProviderClient"/> and
/// <see cref="MarketClient"/>. The per-area clients are built directly over the shared HTTP factory.
/// </summary>
[ScopedLifetime]
public class NpiDataGateway : INpiDataGateway
{
    private readonly ProviderClient _provider;
    private readonly MarketClient _market;
    private readonly NpiDataSettings _settings;
    private readonly ILogger<NpiDataGateway> _logger;

    public NpiDataGateway(
        IHttpClientFactory httpClientFactory,
        NpiDataSettings settings,
        ILogger<NpiDataGateway> logger)
    {
        var http = httpClientFactory.CreateClient(nameof(NpiDataGateway));
        // The per-call CancellationTokenSource below owns the timeout; HttpClient's 100 s default
        // would otherwise cut a brief short or outlast a verify.
        http.Timeout = Timeout.InfiniteTimeSpan;
        _provider = new ProviderClient(settings.BaseUrl, http);
        _market = new MarketClient(settings.BaseUrl, http);
        _settings = settings;
        _logger = logger;
    }

    public async Task<NpiVerifyOutcome> Verify(string npi, string lastName)
    {
        if (string.IsNullOrWhiteSpace(npi) || string.IsNullOrWhiteSpace(lastName))
        {
            return NpiVerifyOutcome.Unreachable;
        }

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(_settings.VerifyTimeoutSeconds));
            var result = await _provider.VerifyAsync(
                new ProviderVerifyModel { Npi = npi.Trim(), LastName = lastName.Trim() }, cts.Token);
            return new NpiVerifyOutcome(true, result.IsMatch, result.IsExcluded);
        }
        catch (Exception exception)
        {
            // Deliberately logs no NPI or name: the log line is enough to see an outage.
            _logger.LogWarning(exception, "NpiData verify failed.");
            return NpiVerifyOutcome.Unreachable;
        }
    }

    public async Task<NpiProviderSummary?> GetProviderSummary(string npi)
    {
        if (string.IsNullOrWhiteSpace(npi)) return null;

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(_settings.VerifyTimeoutSeconds));
            var provider = await _provider.ProviderGetAsync(npi.Trim(), cts.Token);
            return new NpiProviderSummary(provider.PrimaryTaxonomy, provider.PracticeState);
        }
        catch (Exception exception)
        {
            _logger.LogInformation(exception, "NpiData provider lookup failed.");
            return null;
        }
    }

    public async Task<NpiMarketBrief?> GetMarketBrief(string registrySlug, string? state)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(_settings.BriefTimeoutSeconds));
            var brief = await _market.MarketAsync(
                registrySlug, string.IsNullOrWhiteSpace(state) ? null : state.Trim(), null, null, cts.Token);
            return ToBrief(brief);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "NpiData market brief failed for {Slug} {State}.", registrySlug, state);
            return null;
        }
    }

    /// <summary>Pulls the kept figures out of a brief. Missing sections read as zero/null, never as an error.</summary>
    internal static NpiMarketBrief ToBrief(MarketBriefModel brief)
        => new(
            brief.Supply?.ProviderCount ?? 0,
            (double?)brief.Supply?.Per100k,
            (double?)brief.Supply?.StatePer100k,
            (double?)brief.Supply?.NationalPer100k,
            (double?)brief.Age?.RetirementExposure,
            (double?)brief.Age?.KnownShare,
            brief.Pipeline?.NewNpiLast90Days ?? 0,
            brief.Pipeline?.NewNpiLast12Months ?? 0,
            brief.Supply?.Source);

    public async Task<IReadOnlyList<OrganizationListModel>?> GetEmployers(string registrySlug, string state, int count)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(_settings.BriefTimeoutSeconds));
            var page = await _market.EmployersAsync(registrySlug, state, null, null, 1, count, null, null, cts.Token);
            return page.Items.ToList();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "NpiData employers failed for {Slug} {State}.", registrySlug, state);
            return null;
        }
    }
}
