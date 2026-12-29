namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// The facility profile — public by id and slug, editable only by its own users.
/// </summary>
public class FacilityControllerIT : IntegrationTestBase
{
    public FacilityControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    /// <summary>
    /// The facility page is a public, indexed URL. It has to render for someone arriving from a
    /// search engine with no session at all.
    /// </summary>
    [Fact]
    public async Task BySlug_IsAnonymouslyReadable()
    {
        await SignInAsFacility();
        using var mine = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}facility/mine"));
        var slug = mine.RootElement.GetProperty("slug").GetString();

        SignOut();
        var response = await _client.GetAsync($"{BaseApiUrl}facility/slug/{slug}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(slug, body.RootElement.GetProperty("slug").GetString());
        Assert.True(body.RootElement.GetProperty("openJobCount").GetInt32() >= 0);
    }

    [Fact]
    public async Task BySlug_Is404ForAnUnknownSlug()
    {
        SignOut();

        var response = await _client.GetAsync($"{BaseApiUrl}facility/slug/no-such-facility");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Mine_Is401ForAnAnonymousCaller()
    {
        SignOut();

        var response = await _client.GetAsync($"{BaseApiUrl}facility/mine");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Mine_Is403ForAClinician()
    {
        await SignInAsClinician();

        var response = await _client.GetAsync($"{BaseApiUrl}facility/mine");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// A rename does not move the facility's public URL. Search engines and saved links already
    /// point at the slug, and a typo correction should not 404 every one of them.
    /// </summary>
    [Fact]
    public async Task UpdateMine_DoesNotRewriteTheSlug()
    {
        await RegisterAndSignInAsFacility();

        using var before = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}facility/mine"));
        var slug = before.RootElement.GetProperty("slug").GetString();
        var city = before.RootElement.GetProperty("city").GetString();
        var stateId = before.RootElement.GetProperty("stateId").GetGuid();

        var response = await _client.PutAsJsonAsync($"{BaseApiUrl}facility/mine", new
        {
            name = "Renamed Regional Medical Center",
            city,
            stateId,
        });

        Assert.True(
            response.IsSuccessStatusCode,
            $"Update failed ({(int)response.StatusCode}): {await response.Content.ReadAsStringAsync()}");

        using var after = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Renamed Regional Medical Center", after.RootElement.GetProperty("name").GetString());
        Assert.Equal(slug, after.RootElement.GetProperty("slug").GetString());
    }

    [Fact]
    public async Task Contacts_ListThatFacilitysUsers()
    {
        await SignInAsFacility();
        using var mine = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}facility/mine"));
        var facilityId = mine.RootElement.GetProperty("facilityId").GetGuid();

        SignOut();
        using var body = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}facility-user/contacts/{facilityId}"));

        var items = body.RootElement.GetProperty("items");
        Assert.True(items.GetArrayLength() > 0);
        foreach (var item in items.EnumerateArray())
        {
            Assert.Equal(facilityId, item.GetProperty("facilityId").GetGuid());

            // Anonymous callers must not receive direct contact info for facility staff.
            Assert.False(item.TryGetProperty("email", out _));
            Assert.False(item.TryGetProperty("phoneOffice", out _));
            Assert.False(item.TryGetProperty("phoneMobile", out _));
            Assert.False(item.TryGetProperty("postalCode", out _));
        }
    }
}
