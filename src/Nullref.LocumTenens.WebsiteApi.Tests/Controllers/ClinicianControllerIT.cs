namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// The clinician's own actions: saving, applying and withdrawing.
/// </summary>
public class ClinicianControllerIT : IntegrationTestBase
{
    public ClinicianControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    [Theory]
    [InlineData("clinician/profile")]
    [InlineData("clinician/jobs/action-ids")]
    [InlineData("clinician/jobs/saved")]
    public async Task Endpoints_Are401ForAnAnonymousCaller(string path)
    {
        SignOut();

        var response = await _client.GetAsync($"{BaseApiUrl}{path}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Profile_Is403ForAFacilityUser()
    {
        await SignInAsFacility();

        var response = await _client.GetAsync($"{BaseApiUrl}clinician/profile");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// Save, confirm, unsave, confirm — over HTTP, because the bookmark button is one of the few
    /// places the website writes without navigating and a silent failure there is invisible.
    /// </summary>
    [Fact]
    public async Task SaveAndUnsaveAJob_RoundTrips()
    {
        var jobId = await PostJobAsAFreshFacility();
        await RegisterAndSignInAsClinician();

        var saved = await _client.PutAsync($"{BaseApiUrl}clinician/jobs/{jobId}/save", null);
        Assert.True(saved.IsSuccessStatusCode, $"Save failed ({(int)saved.StatusCode})");

        Assert.Contains(jobId, await SavedJobIds());

        var unsaved = await _client.DeleteAsync($"{BaseApiUrl}clinician/jobs/{jobId}/save");
        Assert.True(unsaved.IsSuccessStatusCode, $"Unsave failed ({(int)unsaved.StatusCode})");

        Assert.DoesNotContain(jobId, await SavedJobIds());
    }

    [Fact]
    public async Task SaveAJob_Is404ForAnUnknownJob()
    {
        await RegisterAndSignInAsClinician();

        var response = await _client.PutAsync($"{BaseApiUrl}clinician/jobs/{Guid.NewGuid()}/save", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>
    /// Applying is the one write on the public side that has to work every time. It creates the
    /// application, opens a message thread, and the second attempt is a conflict rather than a
    /// duplicate row.
    /// </summary>
    [Fact]
    public async Task Apply_ThenReapply_IsRejected()
    {
        var jobId = await PostJobAsAFreshFacility();
        await RegisterAndSignInAsClinician();

        var first = await _client.PostAsJsonAsync($"{BaseApiUrl}clinician/jobs/{jobId}/apply", new
        {
            text = "I have eight years in this specialty and I am licensed in three neighboring states.",
        });
        Assert.True(
            first.IsSuccessStatusCode,
            $"Apply failed ({(int)first.StatusCode}): {await first.Content.ReadAsStringAsync()}");

        Assert.Contains(jobId, await AppliedJobIds());

        var second = await _client.PostAsJsonAsync($"{BaseApiUrl}clinician/jobs/{jobId}/apply", new
        {
            text = "Applying again by mistake.",
        });
        Assert.False(second.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Apply_Is400ForAnEmptyMessage()
    {
        var jobId = await PostJobAsAFreshFacility();
        await RegisterAndSignInAsClinician();

        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}clinician/jobs/{jobId}/apply", new { text = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Apply_Is403ForAFacilityUser()
    {
        var jobId = await PostJobAsAFreshFacility();
        await SignInAsFacility();

        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}clinician/jobs/{jobId}/apply", new
        {
            text = "A facility should not be able to apply to a job.",
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// Withdrawing moves the job from applied to withdrawn without losing the record of it.
    /// </summary>
    [Fact]
    public async Task Withdraw_MovesTheJobToWithdrawn()
    {
        var jobId = await PostJobAsAFreshFacility();
        await RegisterAndSignInAsClinician();

        await _client.PostAsJsonAsync($"{BaseApiUrl}clinician/jobs/{jobId}/apply", new
        {
            text = "Interested, but I may need to withdraw.",
        });

        var response = await _client.PutAsync($"{BaseApiUrl}clinician/jobs/{jobId}/withdraw", null);
        Assert.True(response.IsSuccessStatusCode, $"Withdraw failed ({(int)response.StatusCode})");

        Assert.Contains(jobId, await WithdrawnJobIds());
    }

    // ------------------------------------------------------------------------------ fixture help

    /// <summary>
    /// Posts a job as a freshly registered facility, then signs the caller back out — the caller
    /// is left anonymous so the test can sign in as whichever clinician it needs next.
    /// <c>smallTest</c> seeding carries only a couple of jobs, so a test that needs a job nobody
    /// else has touched makes its own rather than picking one out of search results.
    /// </summary>
    private async Task<Guid> PostJobAsAFreshFacility()
    {
        await RegisterAndSignInAsFacility();
        var jobId = await PostJobAsSignedInFacility();
        SignOut();
        return jobId;
    }

    private Task<HashSet<Guid>> SavedJobIds() => ActionIds("savedJobIds");
    private Task<HashSet<Guid>> AppliedJobIds() => ActionIds("appliedJobIds");
    private Task<HashSet<Guid>> WithdrawnJobIds() => ActionIds("withdrawnJobIds");

    private async Task<HashSet<Guid>> ActionIds(string property)
    {
        using var body = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}clinician/jobs/action-ids"));

        return body.RootElement
            .GetProperty(property)
            .EnumerateArray()
            .Select(x => x.GetGuid())
            .ToHashSet();
    }
}
