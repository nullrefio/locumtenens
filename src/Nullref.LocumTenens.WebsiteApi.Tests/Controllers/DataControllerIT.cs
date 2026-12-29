namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// The taxonomy endpoints, which the website loads once at boot and then builds every filter,
/// dropdown and landing-page link from.
/// </summary>
public class DataControllerIT : IntegrationTestBase
{
    public DataControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    [Theory]
    [InlineData("discipline")]
    [InlineData("specialty")]
    [InlineData("state")]
    [InlineData("region")]
    [InlineData("job-type")]
    public async Task Lists_AreAnonymouslyReadable_AndNonEmpty(string path)
    {
        SignOut();

        var response = await _client.GetAsync($"{BaseApiUrl}data/{path}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = document.RootElement.GetProperty("items");
        Assert.Equal(JsonValueKind.Array, items.ValueKind);
        Assert.True(items.GetArrayLength() > 0);
    }

    /// <summary>
    /// The slug on the wire is what the website turns into <c>/{slug}-jobs</c>. If it is absent or
    /// blank, that link is <c>/-jobs</c> and the page 404s.
    /// </summary>
    [Theory]
    [InlineData("discipline")]
    [InlineData("specialty")]
    [InlineData("state")]
    public async Task Lists_CarryASlugOnEveryRow(string path)
    {
        using var document = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}data/{path}"));

        foreach (var item in document.RootElement.GetProperty("items").EnumerateArray())
        {
            Assert.True(item.TryGetProperty("slug", out var slug), $"{path} row has no slug");
            Assert.False(string.IsNullOrWhiteSpace(slug.GetString()));
        }
    }

    /// <summary>
    /// Enums go on the wire as names, not integers. The numeric values are contractual in the
    /// database; the JSON contract is the name, which is what makes a client's switch statement
    /// safe. This checks it on the one taxonomy payload that carries one.
    /// </summary>
    [Fact]
    public async Task Specialties_AttachEachRowToADiscipline()
    {
        using var document = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}data/specialty"));

        foreach (var item in document.RootElement.GetProperty("items").EnumerateArray())
        {
            Assert.NotEqual(Guid.Empty, item.GetProperty("disciplineId").GetGuid());
            Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("discipline").GetString()));
        }
    }
}
