using Microsoft.Extensions.DependencyInjection;
using Nullref.LocumTenens.DataStorage;
using Nullref.LocumTenens.MockData;

namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// The buyer reads over HTTP: the public state panel (V5, V6), the signed-in facility's own market (V10) and the
/// site-admin buyer targets (D9). The arithmetic is covered by the service tests; this layer pins who may call each.
/// </summary>
public class BuyerControllersIT : IntegrationTestBase
{
    private static readonly object _seedLock = new();
    private static readonly HashSet<CustomWebApplicationFactory> _seeded = [];

    public BuyerControllersIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper)
    {
        lock (_seedLock)
        {
            if (!_seeded.Add(factory)) return;
            using var scope = factory.Services.CreateScope();
            MockDataSeeder.SeedMarketData(scope.ServiceProvider.GetRequiredService<DataContext>(), facilityLevel: false);
        }
    }

    private const string StateBuyers = BaseApiUrl + "market-data/state-buyers";
    private const string FacilityMarket = BaseApiUrl + "analytics/market";
    private const string BuyerTargets = BaseApiUrl + "market-intel/buyer-targets";

    [Fact]
    public async Task StateBuyers_IsAnonymous_AndNamesNoOne()
    {
        SignOut();
        var response = await _client.GetAsync($"{StateBuyers}?state=texas");
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(text);
        Assert.Equal("texas", body.RootElement.GetProperty("stateSlug").GetString());
        Assert.Equal(4, body.RootElement.GetProperty("nursingHomes").GetProperty("trend").GetArrayLength());
        Assert.DoesNotContain("\"ccn\"", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("providerNumber", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StateBuyers_ForAnUnknownOrMissingState_Is422()
    {
        SignOut();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{StateBuyers}?state=atlantis")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync(StateBuyers)).StatusCode);
    }

    [Fact]
    public async Task FacilityMarket_NeedsAFacilitySignIn()
    {
        SignOut();
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(FacilityMarket)).StatusCode);

        await SignInAsClinician();
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync(FacilityMarket)).StatusCode);

        await SignInAsFacility(1);
        var ok = await _client.GetAsync(FacilityMarket);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        using var body = JsonDocument.Parse(await ok.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("facilityName").GetString()));
    }

    [Fact]
    public async Task BuyerTargets_AreForSiteAdminsOnly()
    {
        SignOut();
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync($"{BuyerTargets}?state=TX")).StatusCode);

        await SignInAsClinician();
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"{BuyerTargets}?state=TX")).StatusCode);

        await RegisterAndSignInAsFacility();
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync($"{BuyerTargets}?state=TX")).StatusCode);

        // facility1@test.com is the seeded site admin.
        await SignInAsFacility(1);
        var ok = await _client.GetAsync($"{BuyerTargets}?state=TX&count=5");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        using var body = JsonDocument.Parse(await ok.Content.ReadAsStringAsync());
        Assert.Equal("TX", body.RootElement.GetProperty("stateAbbr").GetString());
        Assert.False(body.RootElement.GetProperty("merge").GetProperty("registryAvailable").GetBoolean());
    }

    [Fact]
    public async Task BuyerTargets_ForAnUnknownState_Is422_ForASiteAdmin()
    {
        await SignInAsFacility(1);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{BuyerTargets}?state=ZZ")).StatusCode);
    }
}
