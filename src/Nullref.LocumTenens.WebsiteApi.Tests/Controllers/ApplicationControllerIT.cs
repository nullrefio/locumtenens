namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// The applicant pipeline and the two dashboards, over HTTP.
/// </summary>
public class ApplicationControllerIT : IntegrationTestBase
{
    public ApplicationControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    [Fact]
    public async Task List_Is403ForAClinician()
    {
        await SignInAsClinician();

        var response = await _client.GetAsync($"{BaseApiUrl}application");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task List_ReturnsTheFacilitysApplications()
    {
        await CreateApplicationAsSignedInFacility();

        var response = await _client.GetAsync($"{BaseApiUrl}application?pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("totalItems").GetInt32() > 0);
    }

    /// <summary>
    /// The stage goes on the wire as a name, and only the five stages exist. If a sixth ever
    /// appears, this is where it shows up before the board grows a column nobody designed.
    /// </summary>
    [Fact]
    public async Task List_SerializesTheStageAsOneOfTheFiveNames()
    {
        await CreateApplicationAsSignedInFacility();

        using var body = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}application?pageSize=100"));

        var stages = new[] { "New", "Reviewed", "Interviewing", "Offer", "Hired" };
        foreach (var item in body.RootElement.GetProperty("items").EnumerateArray())
        {
            var status = item.GetProperty("status");
            Assert.Equal(JsonValueKind.String, status.ValueKind);
            Assert.Contains(status.GetString()!, stages);
        }
    }

    [Fact]
    public async Task FacilityDashboard_ReportsAllFiveStages()
    {
        await CreateApplicationAsSignedInFacility();

        using var body = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}application/facility/dashboard"));

        var statusCounts = body.RootElement.GetProperty("statusCounts");
        Assert.Equal(5, statusCounts.GetArrayLength());
        Assert.Equal(
            new[] { "New", "Reviewed", "Interviewing", "Offer", "Hired" },
            statusCounts.EnumerateArray().Select(x => x.GetProperty("status").GetString()).ToArray());
    }

    [Fact]
    public async Task FacilityDashboard_Is403ForAClinician()
    {
        await SignInAsClinician();

        var response = await _client.GetAsync($"{BaseApiUrl}application/facility/dashboard");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ClinicianDashboard_Is403ForAFacilityUser()
    {
        await SignInAsFacility();

        var response = await _client.GetAsync($"{BaseApiUrl}application/clinician/dashboard");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ClinicianDashboard_ReturnsTheCallersOwnCounts()
    {
        await RegisterAndSignInAsClinician();

        using var body = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}application/clinician/dashboard"));

        var root = body.RootElement;
        Assert.True(root.GetProperty("totalApplications").GetInt32() >= 0);
        Assert.InRange(root.GetProperty("profileCompleteness").GetInt32(), 0, 100);
        Assert.Equal(JsonValueKind.Array, root.GetProperty("recommendedJobs").ValueKind);
    }

    /// <summary>
    /// Moving a card, over HTTP, with the stage sent as a name — which is how the board sends it.
    /// </summary>
    [Fact]
    public async Task UpdateStatus_MovesTheApplication()
    {
        var applicationId = await CreateApplicationAsSignedInFacility();

        var response = await _client.PutAsJsonAsync($"{BaseApiUrl}application/{applicationId}", new
        {
            status = "Interviewing",
            facilityNote = (string?)null,
        });

        Assert.True(
            response.IsSuccessStatusCode,
            $"Move failed ({(int)response.StatusCode}): {await response.Content.ReadAsStringAsync()}");

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Interviewing", body.RootElement.GetProperty("status").GetString());
    }

    /// <summary>
    /// A stage outside the five is a 400 from validation, not a row written with a number nothing
    /// can render.
    /// </summary>
    [Fact]
    public async Task UpdateStatus_Is400ForAStageOutsideThePipeline()
    {
        var applicationId = await CreateApplicationAsSignedInFacility();

        var response = await _client.PutAsJsonAsync($"{BaseApiUrl}application/{applicationId}", new
        {
            status = "Rejected",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_Is404ForAnUnknownApplication()
    {
        await RegisterAndSignInAsFacility();

        var response = await _client.GetAsync($"{BaseApiUrl}application/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>
    /// The whole applicant surface is behind a login. None of it leaks to an anonymous caller.
    /// </summary>
    [Theory]
    [InlineData("application")]
    [InlineData("application/facility/dashboard")]
    [InlineData("application/clinician")]
    [InlineData("application/clinician/dashboard")]
    public async Task Endpoints_Are401ForAnAnonymousCaller(string path)
    {
        SignOut();

        var response = await _client.GetAsync($"{BaseApiUrl}{path}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ------------------------------------------------------------------------------ fixture help

    /// <summary>
    /// Registers a fresh facility and clinician, posts a job as the facility, applies to it as
    /// the clinician — which is what creates the <c>JobApplication</c> row — and leaves the
    /// facility signed back in. <c>smallTest</c> seeding carries no pre-built applications.
    /// </summary>
    /// <returns>The id of the created application.</returns>
    private async Task<Guid> CreateApplicationAsSignedInFacility()
    {
        var facilityEmail = await RegisterAndSignInAsFacility();
        var jobId = await PostJobAsSignedInFacility();

        await RegisterAndSignInAsClinician();
        await ApplyAsSignedInClinician(jobId);

        await SignInAs($"{BaseApiUrl}facility-user/login", facilityEmail);

        using var list = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}application?pageSize=50"));
        return list.RootElement.GetProperty("items")[0].GetProperty("applicationId").GetGuid();
    }
}
