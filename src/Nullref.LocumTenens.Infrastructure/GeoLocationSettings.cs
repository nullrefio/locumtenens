namespace Nullref.LocumTenens.Infrastructure;

/// <summary>
/// Bound from the <c>GeoLocation</c> configuration section. Points
/// <c>Features.Location.Services.GeoLocationLookupService</c> (Services.Core) at the GeoLocation
/// ApiGateway (<c>C:\code\Nullref.GeoLocation</c>) that turns a ZIP code or a "city, state" pair
/// into a latitude/longitude — which is what geocodes a posting on every save and what the search
/// page's mile-radius facet searches from.
/// </summary>
/// <remarks>
/// There is deliberately no "required" check here and no startup guard of the kind
/// <c>Jwt:SigningKey</c> gets. A missing signing key means every token is forgeable; an
/// unreachable geocoder means the city filter degrades to the substring match it has always been.
/// The first is worth refusing to boot over and the second is not — but see the note in
/// <c>Services.Core/AGENTS.md</c>, because "silently degrades" is a thing to know about before
/// relying on the radius search in an environment where nothing is listening on this address.
/// </remarks>
public class GeoLocationSettings
{
    /// <summary>
    /// The GeoLocation ApiGateway's base URL. Defaults to its local development port so the API
    /// still boots — with the lookup simply unreachable — when the setting is not configured.
    /// </summary>
    public string BaseUrl { get; set; } = "http://localhost:5200";
}
