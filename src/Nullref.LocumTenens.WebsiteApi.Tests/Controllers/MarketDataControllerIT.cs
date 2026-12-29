using Microsoft.Extensions.DependencyInjection;
using Nullref.LocumTenens.DataStorage;
using Nullref.LocumTenens.MockData;

namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// The public market data reads over HTTP: all anonymous, bound from the query string, answering with the
/// source of every figure. The numbers themselves are covered by the service tests; this layer adds the
/// access decision, the binding, the status codes and the JSON shape. <c>smallTest</c> seeding leaves the
/// market tables empty, so the fixture loads the real aggregates once.
/// </summary>
public class MarketDataControllerIT : IntegrationTestBase
{
    private const string Market = BaseApiUrl + "market-data/";

    private static readonly object _seedLock = new();
    private static readonly HashSet<CustomWebApplicationFactory> _seeded = [];

    public MarketDataControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper)
    {
        // A fresh instance is built per test but the factory (and its in-memory database) is shared by the
        // class, so the real aggregates are loaded once.
        lock (_seedLock)
        {
            if (!_seeded.Add(factory)) return;
            using var scope = factory.Services.CreateScope();
            MockDataSeeder.SeedMarketData(scope.ServiceProvider.GetRequiredService<DataContext>());
        }
    }

    private async Task<JsonDocument> GetJson(string url, HttpStatusCode expected = HttpStatusCode.OK)
    {
        SignOut();
        var response = await _client.GetAsync(url);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{url} answered {(int)response.StatusCode}: {text}");
        return JsonDocument.Parse(text);
    }

    [Fact]
    public async Task Sources_AreAnonymouslyReadable_AndCreditIndeedHiringLab()
    {
        using var body = await GetJson($"{Market}sources");

        var items = body.RootElement.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(10, items.Count);
        var indeed = items.Single(x => x.GetProperty("key").GetString() == "indeed-postings");
        Assert.Equal("Indeed Hiring Lab", indeed.GetProperty("publisher").GetString());
        Assert.Contains("CC BY 4.0", indeed.GetProperty("licence").GetString());
    }

    [Fact]
    public async Task Professions_ListsThePickerWithKeys()
    {
        using var body = await GetJson($"{Market}professions");

        var keys = body.RootElement.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("key").GetString()).ToList();
        Assert.Contains("anesthesiology", keys);
        Assert.Contains("nurse-practitioners", keys);
    }

    [Fact]
    public async Task State_BindsTheMetricByName_AndReturnsEveryStateWithItsSource()
    {
        using var body = await GetJson($"{Market}state?metric=ProjectedAdequacy&profession=anesthesiology&year=2038");

        Assert.Equal("ProjectedAdequacy", body.RootElement.GetProperty("metric").GetString());
        Assert.Equal("2038", body.RootElement.GetProperty("period").GetString());
        Assert.Equal(51, body.RootElement.GetProperty("states").GetArrayLength());
        Assert.Equal("hrsa-projections", body.RootElement.GetProperty("sources")[0].GetProperty("key").GetString());
    }

    [Theory]
    [InlineData("NursingHomeAgencyShare")]
    [InlineData("HospitalContractLaborShare")]
    [InlineData("PriceParity")]
    public async Task State_ServesEveryOtherMeasure(string metric)
    {
        using var body = await GetJson($"{Market}state?metric={metric}");

        Assert.Equal(51, body.RootElement.GetProperty("states").GetArrayLength());
        Assert.True(body.RootElement.GetProperty("sources").GetArrayLength() > 0);
    }

    [Fact]
    public async Task State_RejectsABadRequest_ByTheRightStatus()
    {
        using var noMetric = await GetJson($"{Market}state", HttpStatusCode.UnprocessableEntity);
        using var outOfRangeYear = await GetJson($"{Market}state?metric=ProjectedAdequacy&profession=anesthesiology&year=1999", HttpStatusCode.BadRequest);
        using var unknownMetric = await GetJson($"{Market}state?metric=Nonsense", HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task State_AnUnknownProfessionIsAValidationError()
    {
        using var body = await GetJson($"{Market}state?metric=ProjectedAdequacy&profession=astrology", HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task PostingsIndex_ReturnsWeeklySeries_AndFiltersBySector()
    {
        using var all = await GetJson($"{Market}postings-index");
        using var one = await GetJson($"{Market}postings-index?sector=Nursing");

        Assert.Equal(7, all.RootElement.GetProperty("series").GetArrayLength());
        Assert.Equal(1, one.RootElement.GetProperty("series").GetArrayLength());
        Assert.Equal("1 February 2020 = 100", all.RootElement.GetProperty("baseline").GetString());
    }

    [Fact]
    public async Task ShortagePay_ReturnsOnePointPerState()
    {
        using var body = await GetJson($"{Market}shortage-pay?profession=nurse-practitioners");

        Assert.Equal(51, body.RootElement.GetProperty("states").GetArrayLength());
        Assert.Equal(2038, body.RootElement.GetProperty("year").GetInt32());
        var first = body.RootElement.GetProperty("states")[0];
        Assert.True(first.TryGetProperty("demoPostings", out _));
    }

    [Fact]
    public async Task CountyShortage_ReturnsEveryCountyOfTheState_AnonymouslyWithItsSources()
    {
        using var body = await GetJson($"{Market}county-shortage?state=texas");

        Assert.Equal("TX", body.RootElement.GetProperty("stateAbbr").GetString());
        Assert.Equal(254, body.RootElement.GetProperty("counties").GetArrayLength());
        Assert.True(body.RootElement.GetProperty("designatedCount").GetInt32() > 0);
        var keys = body.RootElement.GetProperty("sources").EnumerateArray().Select(x => x.GetProperty("key").GetString()).ToList();
        Assert.Contains("hrsa-hpsa", keys);
    }

    [Fact]
    public async Task CountyShortage_BindsTheDisciplineByName_AndRefusesAnUnknownState()
    {
        using var dental = await GetJson($"{Market}county-shortage?state=TX&discipline=Dental");
        using var unknown = await GetJson($"{Market}county-shortage?state=atlantis", HttpStatusCode.UnprocessableEntity);
        using var none = await GetJson($"{Market}county-shortage", HttpStatusCode.UnprocessableEntity);

        Assert.Equal("Dental", dental.RootElement.GetProperty("discipline").GetString());
    }

    [Fact]
    public async Task Location_AnUnknownJobIsNotFound_AndABlankOneIsAValidationError()
    {
        using var missing = await GetJson($"{Market}location?jobReferenceId=ZZZZZZZZ", HttpStatusCode.NotFound);
        using var blank = await GetJson($"{Market}location", HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Projection_ReturnsTheSeriesForAProfession_NationallyAndForAState()
    {
        using var national = await GetJson($"{Market}projection?profession=anesthesiology");
        using var texas = await GetJson($"{Market}projection?profession=anesthesiology&state=texas");
        using var unknown = await GetJson($"{Market}projection?profession=astrology", HttpStatusCode.UnprocessableEntity);
        using var none = await GetJson($"{Market}projection", HttpStatusCode.UnprocessableEntity);

        Assert.True(national.RootElement.GetProperty("hasData").GetBoolean());
        Assert.Equal(JsonValueKind.Null, national.RootElement.GetProperty("stateSlug").ValueKind);
        Assert.Equal("texas", texas.RootElement.GetProperty("stateSlug").GetString());
        Assert.True(national.RootElement.GetProperty("points").GetArrayLength() > 10);
    }

    [Fact]
    public async Task PayContext_IsAnonymouslyReadable_ByStateAndSpecialty()
    {
        using var body = await GetJson($"{BaseApiUrl}pay/context?specialtySlug=anesthesiology&stateSlug=texas");
        using var unknown = await GetJson($"{BaseApiUrl}pay/context?specialtySlug=anesthesiology&stateSlug=atlantis", HttpStatusCode.NotFound);

        Assert.True(body.RootElement.GetProperty("hasOccupation").GetBoolean());
        Assert.Equal("29-1211", body.RootElement.GetProperty("socCode").GetString());
        Assert.Contains("2,080", body.RootElement.GetProperty("conversionRule").GetString());
        Assert.True(body.RootElement.GetProperty("sources").GetArrayLength() >= 2);
    }
}
