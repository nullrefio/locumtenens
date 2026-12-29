namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// Job search and the job detail lookup — the endpoints behind every public page on the site.
/// </summary>
public class JobsControllerIT : IntegrationTestBase
{
    public JobsControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    [Fact]
    public async Task Search_IsAnonymouslyReadable()
    {
        SignOut();

        var response = await _client.GetAsync($"{BaseApiUrl}jobs/search");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<PagedResponse<JobRow>>(JsonOptions);
        Assert.NotNull(page);
        Assert.NotEmpty(page!.Items);
        Assert.True(page.TotalItems > 0);
    }

    [Fact]
    public async Task Search_HonorsPageSize()
    {
        await RegisterAndSignInAsFacility();
        for (var i = 0; i < 5; i++)
            await PostJobAsSignedInFacility();
        SignOut();

        var page = await _client.GetFromJsonAsync<PagedResponse<JobRow>>(
            $"{BaseApiUrl}jobs/search?pageNumber=1&pageSize=5", JsonOptions);

        Assert.NotNull(page);
        Assert.Equal(5, page!.Items.Count);
        Assert.Equal(1, page.PageNumber);
    }

    /// <summary>
    /// A pay range with no unit is a 400, not a silently wrong result set — an hourly rate and an
    /// annual salary are not comparable on one scale.
    /// </summary>
    [Fact]
    public async Task Search_RejectsAPayRangeWithNoUnit()
    {
        var response = await _client.GetAsync($"{BaseApiUrl}jobs/search?compValueMin=150");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// The detail URL's last segment is <c>job-4K9QXTA2</c>; the stored value is the number alone.
    /// Both spellings resolve, because both are in the wild.
    /// </summary>
    [Fact]
    public async Task ByReference_AcceptsBothTheBareIdAndThePrefixedSegment()
    {
        var page = await _client.GetFromJsonAsync<PagedResponse<JobRow>>(
            $"{BaseApiUrl}jobs/search?pageSize=1", JsonOptions);
        var referenceId = page!.Items[0].ReferenceId;

        var bare = await _client.GetAsync($"{BaseApiUrl}jobs/reference/{referenceId}");
        var prefixed = await _client.GetAsync($"{BaseApiUrl}jobs/reference/job-{referenceId}");

        Assert.Equal(HttpStatusCode.OK, bare.StatusCode);
        Assert.Equal(HttpStatusCode.OK, prefixed.StatusCode);
    }

    [Fact]
    public async Task ByReference_Returns404ForAnUnknownReference()
    {
        var response = await _client.GetAsync($"{BaseApiUrl}jobs/reference/0000000");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>
    /// Enums on the wire are names. <c>"Week"</c>, not <c>2</c> — the website switches on the
    /// string to render "/wk".
    /// </summary>
    [Fact]
    public async Task Search_SerializesEnumsAsNames()
    {
        using var document = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}jobs/search?pageSize=5"));

        foreach (var item in document.RootElement.GetProperty("items").EnumerateArray())
        {
            var compUnit = item.GetProperty("compUnit");
            Assert.Equal(JsonValueKind.String, compUnit.ValueKind);
            Assert.Contains(compUnit.GetString()!, new[] { "Hour", "Day", "Week", "Year" });
        }
    }

    [Fact]
    public async Task Facets_AreAnonymouslyReadable_AndCoverTheTaxonomy()
    {
        SignOut();

        using var document = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}jobs/facets"));
        var root = document.RootElement;

        Assert.True(root.GetProperty("totalJobs").GetInt32() > 0);
        Assert.True(root.GetProperty("specialties").GetArrayLength() > 0);
        Assert.True(root.GetProperty("disciplines").GetArrayLength() > 0);
        Assert.True(root.GetProperty("states").GetArrayLength() > 0);
    }

    // ------------------------------------------------------------------------------- authorization

    [Fact]
    public async Task Mine_Is401ForAnAnonymousCaller()
    {
        SignOut();

        var response = await _client.GetAsync($"{BaseApiUrl}jobs/mine");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>
    /// The role claim is the only discriminator between the two account types, and this is the
    /// assertion that it is actually being enforced rather than merely issued.
    /// </summary>
    [Fact]
    public async Task Mine_Is403ForAClinician()
    {
        await SignInAsClinician();

        var response = await _client.GetAsync($"{BaseApiUrl}jobs/mine");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Mine_ReturnsTheCallersOwnPostings()
    {
        await SignInAsFacility();

        var page = await _client.GetFromJsonAsync<PagedResponse<JobRow>>(
            $"{BaseApiUrl}jobs/mine?pageSize=200", JsonOptions);

        Assert.NotNull(page);
        Assert.NotEmpty(page!.Items);
        Assert.Single(page.Items.Select(x => x.FacilityId).Distinct());
    }

    [Fact]
    public async Task Post_Is401ForAnAnonymousCaller()
    {
        SignOut();

        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}jobs", new { title = "Nope" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Post_Is403ForAClinician()
    {
        await SignInAsClinician();

        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}jobs", new { title = "Nope" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// A facility user with a malformed body gets a 400 from model validation — proving the
    /// request reached the action rather than being turned away by the authorization filter.
    /// Annotation failures caught by <c>[ApiController]</c> are 400; validation raised inside a
    /// service is 422 (standards.md §17). The missing start date fails <c>[LocalDateRange]</c>.
    /// </summary>
    [Fact]
    public async Task Post_Is400ForAnIncompleteBody()
    {
        await RegisterAndSignInAsFacility();

        var response = await _client.PostAsJsonAsync($"{BaseApiUrl}jobs", new { title = "Missing everything else" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// End to end: post a job as a facility, then find it anonymously by its reference id at the
    /// URL the website would have built for it.
    /// </summary>
    [Fact]
    public async Task Post_ThenTheJobIsPubliclyFindableByItsReferenceId()
    {
        await SignInAsFacility();

        var taxonomy = await Taxonomy();

        var created = await _client.PostAsJsonAsync($"{BaseApiUrl}jobs", new
        {
            title = "Integration test posting",
            disciplineId = taxonomy.DisciplineId,
            specialtyId = taxonomy.SpecialtyId,
            jobTypeId = taxonomy.JobTypeId,
            stateId = taxonomy.StateId,
            city = "Testville",
            startDate = DateTime.UtcNow.AddDays(45).ToString("yyyy-MM-dd"),
            durationWeeks = 13,
            compUnit = "Hour",
            compValue = 210,
            compValueMax = 260,
            publishImmediately = true,
        });

        Assert.True(
            created.IsSuccessStatusCode,
            $"Create failed ({(int)created.StatusCode}): {await created.Content.ReadAsStringAsync()}");

        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var referenceId = body.RootElement.GetProperty("referenceId").GetString();

        SignOut();
        var found = await _client.GetAsync($"{BaseApiUrl}jobs/reference/job-{referenceId}");

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
    }

    private async Task<(Guid DisciplineId, Guid SpecialtyId, Guid JobTypeId, Guid StateId)> Taxonomy()
    {
        using var specialties = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}data/specialty"));
        using var jobTypes = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}data/job-type"));
        using var states = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}data/state"));

        var specialty = specialties.RootElement.GetProperty("items")[0];

        return (
            specialty.GetProperty("disciplineId").GetGuid(),
            specialty.GetProperty("id").GetGuid(),
            jobTypes.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid(),
            states.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid());
    }

    private sealed class JobRow
    {
        public Guid JobId { get; set; }
        public string ReferenceId { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public Guid FacilityId { get; set; }
        public string SpecialtySlug { get; set; } = string.Empty;
        public string DisciplineSlug { get; set; } = string.Empty;
        public string StateSlug { get; set; } = string.Empty;
    }
}
