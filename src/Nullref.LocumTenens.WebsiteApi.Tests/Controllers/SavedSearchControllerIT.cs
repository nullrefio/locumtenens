namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// Saved searches — clinician-only, and the one endpoint that stores a query and replays it.
/// </summary>
public class SavedSearchControllerIT : IntegrationTestBase
{
    public SavedSearchControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    [Fact]
    public async Task List_Is401ForAnAnonymousCaller()
    {
        SignOut();

        var response = await _client.GetAsync($"{BaseApiUrl}saved-search");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task List_Is403ForAFacilityUser()
    {
        await SignInAsFacility();

        var response = await _client.GetAsync($"{BaseApiUrl}saved-search");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// Create, replay, delete. The replay is the interesting half: the stored query has to survive
    /// a round trip through JSON and come back as the same filter.
    /// </summary>
    [Fact]
    public async Task Create_Replay_Delete_RoundTrips()
    {
        await RegisterAndSignInAsClinician();

        using var specialties = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}data/specialty"));
        var specialtyId = specialties.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid();

        var created = await _client.PostAsJsonAsync($"{BaseApiUrl}saved-search", new
        {
            name = "Anything in my specialty",
            query = new { specialtyFilter = new[] { specialtyId } },
            alertsEnabled = true,
        });

        Assert.True(
            created.IsSuccessStatusCode,
            $"Create failed ({(int)created.StatusCode}): {await created.Content.ReadAsStringAsync()}");

        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var savedSearchId = body.RootElement.GetProperty("savedSearchId").GetGuid();

        using var results = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}saved-search/{savedSearchId}/results"));

        var items = results.RootElement.GetProperty("items");
        Assert.True(items.GetArrayLength() > 0);
        foreach (var item in items.EnumerateArray())
            Assert.Equal(specialtyId, item.GetProperty("specialtyId").GetGuid());

        var deleted = await _client.DeleteAsync($"{BaseApiUrl}saved-search/{savedSearchId}");
        Assert.True(deleted.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Create_Is400ForAMissingName()
    {
        await RegisterAndSignInAsClinician();

        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}saved-search", new
        {
            query = new { },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// One clinician's saved search is invisible to another — it is not merely unlisted, it is
    /// not addressable by id either.
    /// </summary>
    [Fact]
    public async Task Results_Is404ForAnotherCliniciansSavedSearch()
    {
        await RegisterAndSignInAsClinician();

        var created = await _client.PostAsJsonAsync($"{BaseApiUrl}saved-search", new
        {
            name = "Private to clinician 7",
            query = new { },
        });
        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var savedSearchId = body.RootElement.GetProperty("savedSearchId").GetGuid();

        await RegisterAndSignInAsClinician();

        var response = await _client.GetAsync($"{BaseApiUrl}saved-search/{savedSearchId}/results");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
