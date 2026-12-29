using Nullref.Common.SwaggerGeneration;

namespace Nullref.LocumTenens.WebsiteApi.Tests;

/// <summary>
/// Keeps the committed API contract — <c>Nullref.LocumTenens.Website/openapi.json</c>, which the
/// website's TypeScript types are generated from — in step with the code (standards.md §16).
/// </summary>
/// <remarks>
/// <para>
/// <b>Debug</b>: regenerates the file from the running API whenever it differs, so a developer who
/// changed an endpoint gets the new contract by running the tests. Commit it (and regenerate the
/// website types with <c>npm run generate:api</c>) in the same change as the endpoint.
/// </para>
/// <para>
/// <b>Release / CI</b>: never writes; fails if the committed file is stale. A stale contract means
/// the website was built against an API that no longer exists.
/// </para>
/// </remarks>
public class ApiSpecTest : IClassFixture<CustomWebApplicationFactory>
{
    private const string SwaggerUrl = "api/swagger/v1/swagger.json";
    private readonly HttpClient _client;

    public ApiSpecTest(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task TheCommittedContract_IsCurrent()
    {
        var swaggerFile = LocateContract();

#if DEBUG
        var result = await new JsonGenerator().Generate(new JsonGeneratorConfiguration
        {
            Client = _client,
            SwaggerFile = swaggerFile,
            SwaggerUrl = SwaggerUrl,
        });
        Assert.True(true, result.WasOverwrite ? $"{swaggerFile} was regenerated — commit it." : "Contract unchanged.");
#else
        var live = await _client.GetStringAsync(SwaggerUrl);
        var committed = await File.ReadAllTextAsync(swaggerFile);
        Assert.True(
            new JsonGenerator().IsSwaggerMatch(committed, live),
            $"{swaggerFile} is stale. Run the tests in Debug to regenerate it, then run `npm run generate:api` in the website and commit both.");
#endif
    }

    private static string LocateContract()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "Nullref.LocumTenens.Website", "openapi.json");
            if (File.Exists(candidate)) return candidate;
        }

        throw new FileNotFoundException("Could not find Nullref.LocumTenens.Website/openapi.json above " + AppContext.BaseDirectory);
    }
}
