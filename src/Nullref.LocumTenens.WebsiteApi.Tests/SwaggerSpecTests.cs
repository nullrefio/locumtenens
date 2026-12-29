namespace Nullref.LocumTenens.WebsiteApi.Tests;

/// <summary>
/// The generated OpenAPI document.
/// </summary>
/// <remarks>
/// Swagger generation fails loudly on things nothing else notices: two actions colliding on one
/// route, an ambiguous schema id, an unsupported parameter binding. Fetching the document is a
/// cheap way to catch all of it, and a broken document is also a broken client-generation step for
/// whoever consumes this API next.
/// </remarks>
public class SwaggerSpecTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public SwaggerSpecTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task TheDocumentGenerates()
    {
        var response = await _client.GetAsync("api/swagger/v1/swagger.json");

        Assert.True(
            response.IsSuccessStatusCode,
            $"Swagger generation failed ({(int)response.StatusCode}): {await response.Content.ReadAsStringAsync()}");
    }

    /// <summary>
    /// Spot-checks that the paths the website actually calls are in the document — proof the
    /// controllers are being discovered rather than that the endpoint merely returned 200.
    /// </summary>
    [Theory]
    [InlineData("/api/v1/jobs/search")]
    [InlineData("/api/v1/jobs/facets")]
    [InlineData("/api/v1/data/specialty")]
    [InlineData("/api/v1/clinician/login")]
    [InlineData("/api/v1/facility-user/login")]
    [InlineData("/api/v1/application/facility/dashboard")]
    public async Task TheDocumentDescribesTheEndpointsTheWebsiteCalls(string path)
    {
        using var document = JsonDocument.Parse(
            await _client.GetStringAsync("api/swagger/v1/swagger.json"));

        Assert.True(
            document.RootElement.GetProperty("paths").TryGetProperty(path, out _),
            $"{path} is missing from the OpenAPI document.");
    }

    /// <summary>
    /// The pipeline stage is documented as a string enum with exactly the five stages. A client
    /// generated from this document switches on those names.
    /// </summary>
    [Fact]
    public async Task TheDocumentDescribesTheFiveStageEnum()
    {
        using var document = JsonDocument.Parse(
            await _client.GetStringAsync("api/swagger/v1/swagger.json"));

        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");

        Assert.True(
            schemas.TryGetProperty("JobApplicationStatusConstants", out var status),
            "JobApplicationStatusConstants is missing from the OpenAPI schema components.");

        var names = status.GetProperty("enum").EnumerateArray().Select(x => x.GetString()).ToArray();
        Assert.Equal(new[] { "New", "Reviewed", "Interviewing", "Offer", "Hired" }, names);
    }
}
