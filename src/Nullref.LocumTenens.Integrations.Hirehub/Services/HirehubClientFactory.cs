namespace Nullref.LocumTenens.Integrations.Hirehub.Services;

/// <summary>
/// Builds a HireHub client from the settings <i>as they are now</i>. The token can change while the
/// API is running (a site admin saves one on the Admin screen), so a client built once at startup
/// would keep using the old one; anything that needs a fresh client asks here.
/// </summary>
public interface IHirehubClientFactory
{
    IHireHubIntegrationClient Create();
}

public sealed class HirehubClientFactory : IHirehubClientFactory
{
    public const string HttpClientName = "HireHubIntegration";

    /// <summary>
    /// The client refuses to be built without a token, but the integration is off until one is
    /// configured, so the host still has to start. The services check
    /// <see cref="HirehubSettings.IsConfigured"/> before every call, so this never goes on the wire.
    /// </summary>
    internal const string UnconfiguredToken = "hirehub-not-configured";

    private readonly HirehubSettings _settings;
    private readonly IHttpClientFactory _httpClientFactory;

    public HirehubClientFactory(HirehubSettings settings, IHttpClientFactory httpClientFactory)
    {
        _settings = settings.ThrowIfArgumentNull();
        _httpClientFactory = httpClientFactory.ThrowIfArgumentNull();
    }

    public IHireHubIntegrationClient Create()
    {
        var baseUrl = Uri.TryCreate(_settings.BaseUrl, UriKind.Absolute, out var parsed)
            ? parsed
            : new Uri(HirehubSettings.DefaultBaseUrl);
        var token = string.IsNullOrWhiteSpace(_settings.ApiToken) ? UnconfiguredToken : _settings.ApiToken;

        return new HireHubIntegrationClient(baseUrl, token, _httpClientFactory.CreateClient(HttpClientName), disposeHttpClient: false);
    }
}
