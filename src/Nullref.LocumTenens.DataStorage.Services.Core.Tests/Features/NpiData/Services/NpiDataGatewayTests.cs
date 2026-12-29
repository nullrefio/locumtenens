using System.Net;
using System.Text;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiData.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.NpiData.Services;

/// <summary>The gateway against a stubbed HTTP layer: it must never throw, and must tell "no" from "could not ask".</summary>
public class NpiDataGatewayTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static NpiDataGateway Gateway(StubHandler handler)
        => new(new StubFactory(handler), new NpiDataSettings { BaseUrl = "https://registry.test", VerifyTimeoutSeconds = 2 }, NullLogger<NpiDataGateway>.Instance);

    private static HttpResponseMessage Json(HttpStatusCode code, string body)
        => new(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Verify_ReturnsTheRegistryAnswer()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, """{"isMatch":true,"isExcluded":false}"""));

        var outcome = await Gateway(handler).Verify("1234567890", "Smith");

        Assert.True(outcome.Reachable);
        Assert.True(outcome.IsMatch);
        Assert.False(outcome.IsExcluded);
        Assert.Contains("provider/verify", handler.Requests.Single().RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task Verify_ANoIsAnAnswer_NotAnOutage()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, """{"isMatch":false,"isExcluded":false}"""));

        var outcome = await Gateway(handler).Verify("1234567890", "Smith");

        Assert.True(outcome.Reachable);
        Assert.False(outcome.IsMatch);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Verify_AnErrorStatus_IsUnreachable_NeverAMismatch(HttpStatusCode code)
    {
        var outcome = await Gateway(new StubHandler(_ => Json(code, "{}"))).Verify("1234567890", "Smith");

        Assert.False(outcome.Reachable);
        Assert.False(outcome.IsMatch);
    }

    [Fact]
    public async Task Verify_ANetworkFailure_IsUnreachable()
    {
        var outcome = await Gateway(new StubHandler(_ => throw new HttpRequestException("boom"))).Verify("1234567890", "Smith");

        Assert.False(outcome.Reachable);
    }

    [Fact]
    public async Task Verify_WithABlankNameOrNpi_DoesNotCallTheRegistry()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, """{"isMatch":true,"isExcluded":false}"""));

        Assert.False((await Gateway(handler).Verify("", "Smith")).Reachable);
        Assert.False((await Gateway(handler).Verify("1234567890", " ")).Reachable);
        Assert.Empty(handler.Requests);
    }

    /// <summary>The shape npidata.cc really returns, including the date fields the generated client must parse.</summary>
    private const string RealShapedBrief = """
        {"specialty":{"slug":"anesthesiology","name":"Anesthesiology"},
         "area":{"level":"State","code":"OH"},
         "supply":{"providerCount":1738,"per100k":14.75,"statePer100k":14.75,"nationalPer100k":17.17,"asOf":"2026-10-29T14:03:51.728002","source":"NPPES (computed) and Census ACS"},
         "age":{"providerCount":1738,"retirementExposure":0.3231,"knownShare":0.6588,"asOf":"2026-10-29T14:03:51.728002"},
         "pipeline":{"newNpiLast90Days":7,"newNpiLast12Months":61,"asOf":"2026-10-29T14:03:51.728002"},
         "demand":{"asOf":"2026-10-04T16:54:34.135011"}}
        """;

    [Fact]
    public async Task GetMarketBrief_ReadsABriefWithDateFields_AndAsksForTheState()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, RealShapedBrief));

        var brief = await Gateway(handler).GetMarketBrief("anesthesiology", "OH");

        Assert.NotNull(brief);
        Assert.Equal(1738, brief!.ProviderCount);
        Assert.Equal(14.75, brief.Per100k);
        Assert.Equal(0.3231, brief.RetirementExposure);
        Assert.Equal(61, brief.NewNpiLast12Months);
        Assert.Equal("NPPES (computed) and Census ACS", brief.Source);
        Assert.EndsWith("/api/v1/market/anesthesiology?State=OH", handler.Requests.Single().RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task GetMarketBrief_ForTheWholeCountry_SendsNoStateFilter()
    {
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, "{}"));

        var brief = await Gateway(handler).GetMarketBrief("anesthesiology", null);

        Assert.Equal(0, brief!.ProviderCount);
        Assert.EndsWith("/api/v1/market/anesthesiology", handler.Requests.Single().RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task GetMarketBrief_On500_ReturnsNull()
        => Assert.Null(await Gateway(new StubHandler(_ => Json(HttpStatusCode.InternalServerError, "{}"))).GetMarketBrief("family-medicine", "OH"));

    [Fact]
    public async Task GetEmployers_On500_ReturnsNull()
        => Assert.Null(await Gateway(new StubHandler(_ => Json(HttpStatusCode.InternalServerError, "{}"))).GetEmployers("anesthesiology", "TX", 5));
}
