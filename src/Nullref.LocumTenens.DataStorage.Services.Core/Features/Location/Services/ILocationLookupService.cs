using Microsoft.Extensions.Logging;
using Nullref.Geolocation.ApiGateway.ApiClient;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Location.Services;

/// <summary>
/// Resolves a place — a ZIP code, a "city, state" pair, or partial city text — to the coordinate
/// pair the mile-radius facet searches from and a posting is pinned at.
/// </summary>
public interface ILocationLookupService
{
    /// <summary>
    /// Resolves <paramref name="term"/> to a coordinate, or <c>null</c> when it matches no known
    /// location — or when the lookup could not be performed at all. <b>Never throws.</b> A failed
    /// lookup is a normal outcome every caller already has a fallback for, not an error: the job
    /// search falls back to a substring match on the city column, and a job write falls back to
    /// storing no coordinates, which simply keeps the posting out of every radius search.
    /// </summary>
    Task<(double Latitude, double Longitude)?> ResolveCoordinates(string term);
}

/// <summary>
/// The real implementation: calls the GeoLocation ApiGateway (<c>C:\code\Nullref.GeoLocation</c>,
/// at <see cref="GeoLocationSettings.BaseUrl"/>) through the generated
/// <see cref="LocationClient"/>.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="LocationClient.ZipAsync"/> maps to <c>GET api/v1/Location/zip?term=</c>, backed by
/// <c>Nullref.Geolocation.LocationService.GeoLocationService.GetZip</c> — which already does
/// exactly the parsing this platform needs: a numeric term is a ZIP code, two comma-separated
/// parts are an explicit "city, state" pair, and anything else is a fuzzy city/state/ZIP match.
/// There is no branching worth duplicating here; the term goes through as typed and the ApiGateway
/// decides.
/// </para>
/// <para>
/// <b>Nothing in this repo hosts that service.</b> With nothing listening on
/// <see cref="GeoLocationSettings.BaseUrl"/> every call lands in the catch below and returns
/// <c>null</c>, so the platform keeps working with the radius facet quietly inert. That is the
/// intended failure mode and it is also the one that is hardest to notice, which is why it is
/// written down in <c>Services.Core/AGENTS.md</c> as well as here.
/// </para>
/// </remarks>
[ScopedLifetime]
public class GeoLocationLookupService : ILocationLookupService
{
    private readonly LocationClient _client;
    private readonly ILogger<GeoLocationLookupService> _logger;

    public GeoLocationLookupService(
        IHttpClientFactory httpClientFactory,
        GeoLocationSettings settings,
        ILogger<GeoLocationLookupService> logger)
    {
        _client = new LocationClient(settings.BaseUrl, httpClientFactory.CreateClient(nameof(GeoLocationLookupService)));
        _logger = logger;
    }

    public async Task<(double Latitude, double Longitude)?> ResolveCoordinates(string term)
    {
        if (string.IsNullOrWhiteSpace(term)) return null;

        var trimmed = term.Trim();

        try
        {
            if (IsNumeric(trimmed))
            {
                var zip = await _client.ZipAsync(trimmed);
                return (zip.Latitude, zip.Longitude);
            }

            var parts = trimmed.Split(',');
            if (parts.Length != 2) return null;

            var city = await _client.CityStateAsync(parts[0].Trim(), parts[1].Trim());
            return (city.Latitude, city.Longitude);
        }
        catch (ApiException apiException) when (apiException.StatusCode == 404)
        {
            // LocationController.GetZip answers 404 for a place it does not know, which is not an
            // error — it is "no radius search for this term", and the caller has a fallback.
            _logger.LogDebug("GeoLocation lookup found no match for {Term}.", trimmed);
            return null;
        }
        catch (Exception exception)
        {
            // The geocoder is a nice-to-have for the radius facet, not a dependency the job search
            // should go down for. JobService.ResolveCityToRadius leaves the plain-text City filter
            // in place when this returns null, so an outage degrades to a substring search rather
            // than a 500 on every result page.
            _logger.LogWarning(exception, "GeoLocation lookup failed for {Term}.", trimmed);
            return null;
        }
    }

    /// <summary>
    /// A ZIP is all digits, allowing for the ZIP+4 hyphen. Written out rather than reaching for a
    /// regex because the only question being asked is "should this go down the ZIP branch", and
    /// the ApiGateway is the thing that actually validates it.
    /// </summary>
    private static bool IsNumeric(string term)
        => term.Length > 0 && term.All(c => char.IsAsciiDigit(c) || c == '-');
}
