using Nullref.LocumTenens.WebsiteApi.Controllers;

namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// Integration tests for <see cref="AdminHirehubController"/>. No test queues a sync once a token
/// is saved: the hosted worker would pick it up and call the real HireHub address.
/// </summary>
public class AdminHirehubControllerIT : IntegrationTestBase
{
    private const string Token = "hh_live_abcdef123456";

    public AdminHirehubControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper)
    {
    }

    private static string ConnectionPath => $"{BaseApiUrl}{AdminHirehubController.ControllerMainPath}/{AdminHirehubController.ConnectionPath}";
    private static string SyncPath => $"{BaseApiUrl}{AdminHirehubController.ControllerMainPath}/{AdminHirehubController.SyncPath}";
    private static string TokenPath => $"{ConnectionPath}/{AdminHirehubController.TokenPath}";
    private static string TestPath => $"{ConnectionPath}/{AdminHirehubController.TestAction}";

    private record ConnectionDto(string TokenSource, bool HasToken, string? TokenHint, bool IsEnabled, bool CanSync);

    /// <summary><c>facility1@test.com</c> is the seeded site admin.</summary>
    private Task SignInAsSiteAdmin() => SignInAsFacility(1);

    /// <summary>A freshly registered facility's founder is an Admin of that facility, and not a site admin.</summary>
    private Task SignInAsFacilityAdminWhoIsNotASiteAdmin() => RegisterAndSignInAsFacility();

    [Fact]
    public async Task GetConnection_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync(ConnectionPath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetConnection_ByAClinician_ReturnsForbidden()
    {
        await SignInAsClinician();

        var response = await _client.GetAsync(ConnectionPath);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetConnection_ByAFacilityAdminWhoIsNotASiteAdmin_ReturnsForbidden()
    {
        await SignInAsFacilityAdminWhoIsNotASiteAdmin();

        var response = await _client.GetAsync(ConnectionPath);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UpdateConnection_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.PutAsJsonAsync(ConnectionPath, new { apiToken = Token, isEnabled = true });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UpdateConnection_ByAFacilityAdminWhoIsNotASiteAdmin_ReturnsForbidden()
    {
        await SignInAsFacilityAdminWhoIsNotASiteAdmin();

        var response = await _client.PutAsJsonAsync(ConnectionPath, new { apiToken = Token, isEnabled = true });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>The Sync button is disabled until a token is saved: <c>canSync</c> is the flag it reads.</summary>
    [Fact]
    public async Task Connection_BeforeAndAfterSavingAToken_CanSyncFollowsTheToken_AndTheTokenIsNeverReturned()
    {
        await SignInAsSiteAdmin();

        var before = await _client.GetAsync(ConnectionPath);
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.False((await before.Content.ReadFromJsonAsync<ConnectionDto>(JsonOptions))!.CanSync);

        var saved = await _client.PutAsJsonAsync(ConnectionPath, new { apiToken = Token, isEnabled = true });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var savedText = await saved.Content.ReadAsStringAsync();
        Assert.DoesNotContain("abcdef", savedText);
        var after = System.Text.Json.JsonSerializer.Deserialize<ConnectionDto>(savedText, JsonOptions)!;
        Assert.True(after.HasToken);
        Assert.True(after.CanSync);
        Assert.Equal("3456", after.TokenHint);

        var reread = await _client.GetAsync(ConnectionPath);
        Assert.DoesNotContain("abcdef", await reread.Content.ReadAsStringAsync());

        var switchedOff = await _client.PutAsJsonAsync(ConnectionPath, new { isEnabled = false });
        Assert.False((await switchedOff.Content.ReadFromJsonAsync<ConnectionDto>(JsonOptions))!.CanSync);

        var removed = await _client.DeleteAsync(TokenPath);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.False((await removed.Content.ReadFromJsonAsync<ConnectionDto>(JsonOptions))!.HasToken);
    }

    [Fact]
    public async Task UpdateConnection_ANonsenseToken_ReturnsBadRequest()
    {
        await SignInAsSiteAdmin();

        var response = await _client.PutAsJsonAsync(ConnectionPath, new { apiToken = "not a token", isEnabled = true });

        Assert.True(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task DeleteToken_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.DeleteAsync(TokenPath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ExecuteTest_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.PostAsync(TestPath, null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ExecuteTest_NoTokenSaved_ReportsFailureInsteadOfAnError()
    {
        await SignInAsSiteAdmin();

        var response = await _client.PostAsync(TestPath, null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"succeeded\":false", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ExecuteSync_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.PostAsJsonAsync(SyncPath, new { fullSync = false });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ExecuteSync_ByAFacilityAdminWhoIsNotASiteAdmin_ReturnsForbidden()
    {
        await SignInAsFacilityAdminWhoIsNotASiteAdmin();

        var response = await _client.PostAsJsonAsync(SyncPath, new { fullSync = false });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>Nothing configured, so there is nothing to send to: refused, and no run row is left behind.</summary>
    [Fact]
    public async Task ExecuteSync_BeforeATokenIsSaved_IsRefused()
    {
        await SignInAsSiteAdmin();

        var response = await _client.PostAsJsonAsync(SyncPath, new { fullSync = true });

        Assert.True(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity);
        var syncs = await _client.GetAsync(SyncPath);
        using var body = System.Text.Json.JsonDocument.Parse(await syncs.Content.ReadAsStringAsync());
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task GetSyncs_WithoutToken_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync(SyncPath);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
