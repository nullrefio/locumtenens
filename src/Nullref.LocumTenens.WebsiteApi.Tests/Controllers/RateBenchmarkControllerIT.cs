namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// Rate Benchmarks over HTTP: four anonymous reads and two facility-only routes. What this layer adds
/// over the service tests is the role gate, the model binding of the query strings, the status codes
/// and the shape of the JSON. The numbers themselves are covered by the service tests.
/// </summary>
public class RateBenchmarkControllerIT : IntegrationTestBase
{
    private const string Pay = BaseApiUrl + "pay/";

    public RateBenchmarkControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    [Fact]
    public async Task Calculate_WorksAnonymously_AndKeepsTheStipendOutOfTheTaxablePay()
    {
        // Arrange
        SignOut();

        // Act
        var response = await _client.PostAsJsonAsync($"{Pay}calculate", new
        {
            hourlyRate = 50m,
            hoursPerWeek = 36m,
            weeks = 13,
            housingStipendWeekly = 1000m,
            mealsStipendWeekly = 200m,
        });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1800m, body.RootElement.GetProperty("weeklyTaxable").GetDecimal());
        Assert.Equal(3000m, body.RootElement.GetProperty("weeklyGross").GetDecimal());
    }

    [Fact]
    public async Task Calculate_Is400WhenNeitherAnHourlyRateNorAWeeklyFigureIsGiven()
    {
        SignOut();

        var response = await _client.PostAsJsonAsync($"{Pay}calculate", new { hoursPerWeek = 36m, weeks = 13 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Calculate_Is400ForAnOutOfRangeNumberOfWeeks()
    {
        SignOut();

        var response = await _client.PostAsJsonAsync($"{Pay}calculate", new { hourlyRate = 50m, hoursPerWeek = 36m, weeks = 5000 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Benchmark_IsAnonymouslyReadable_AndBindsTheQueryString()
    {
        // Arrange
        SignOut();
        var discipline = await FirstDisciplineSlug();

        // Act
        var response = await _client.GetAsync($"{Pay}benchmark?disciplineSlug={discipline}");

        // Assert: with no postings in the snapshot table the answer is "not enough data", not an error.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Object, body.RootElement.ValueKind);
    }

    [Fact]
    public async Task Trend_IsAnonymouslyReadable_AndRejectsAnOutOfRangeWindow()
    {
        SignOut();
        var discipline = await FirstDisciplineSlug();

        var ok = await _client.GetAsync($"{Pay}trend?disciplineSlug={discipline}&weeks=12");
        var tooLong = await _client.GetAsync($"{Pay}trend?disciplineSlug={discipline}&weeks=500");

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task PerDiem_IsAnonymouslyReadable_AndIs400WhenTheStateIsMissing()
    {
        SignOut();

        var missing = await _client.GetAsync($"{Pay}per-diem");
        var unknown = await _client.GetAsync($"{Pay}per-diem?stateSlug=no-such-state");

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Check_Is401ForAnAnonymousCaller()
    {
        SignOut();

        var response = await _client.PostAsJsonAsync($"{Pay}check", CheckBody());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Check_Is403ForAClinician()
    {
        await SignInAsClinician();

        var response = await _client.PostAsJsonAsync($"{Pay}check", CheckBody());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Underpriced_Is401WhenSignedOut_And403ForAClinician()
    {
        SignOut();
        var signedOut = await _client.GetAsync($"{Pay}underpriced");
        await SignInAsClinician();
        var clinician = await _client.GetAsync($"{Pay}underpriced");

        Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, clinician.StatusCode);
    }

    [Fact]
    public async Task Underpriced_IsAListForAFacilityUser()
    {
        await SignInAsFacility();

        var response = await _client.GetAsync($"{Pay}underpriced");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Array, body.RootElement.GetProperty("items").ValueKind);
    }

    [Fact(Skip = "Gap: the shared CustomWebApplicationFactory pins RateLimiting:PayBenchmarkPermitLimit to 100000, so the "
        + "named pay-benchmark policy cannot trip. A test needs its own factory with a limit of 2 (same Serilog "
        + "'logger is already frozen' concern as the licensing policy). Expected: the third request is 429.")]
    public Task Benchmark_IsRateLimited_ByTheNamedPolicy() => Task.CompletedTask;

    private static object CheckBody() => new
    {
        specialtySlug = "any",
        stateSlug = "any",
        compUnit = 0,
        proposedRate = 80m,
    };

    private async Task<string> FirstDisciplineSlug()
    {
        using var disciplines = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}data/discipline"));
        return disciplines.RootElement.GetProperty("items")[0].GetProperty("slug").GetString()!;
    }
}
