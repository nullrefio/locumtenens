namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// Every sort the website sends is one the API accepts. Until the client was fixed to send
/// <c>order</c> (the <c>PagingCriteriaModel</c> key) rather than <c>orderBy</c>, no sort ever reached
/// the API, so these field names had never been exercised — a typo would now be a failed page load
/// instead of a silently unsorted list.
/// </summary>
public class SortOrderIT : IntegrationTestBase
{
    public SortOrderIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    [Theory]
    [InlineData("compValue,asc")]
    [InlineData("compValue,desc")]
    [InlineData("postedDate,asc")]
    [InlineData("postedDate,desc")]
    [InlineData("startDate,asc")]
    [InlineData("title,asc")]
    public async Task JobSearch_AcceptsEverySortTheWebsiteSends(string order)
    {
        var response = await _client.GetAsync($"{BaseApiUrl}jobs/search?pageSize=5&order={Uri.EscapeDataString(order)}");
        Assert.True(response.IsSuccessStatusCode, $"{order}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    [Theory]
    [InlineData("jobs/mine", "postedDate,desc")]
    [InlineData("application", "appliedTimestamp,desc")]
    [InlineData("job-template", "createdTimestamp,desc")]
    public async Task FacilityLists_AcceptTheSortTheWebsiteSends(string path, string order)
    {
        await RegisterAndSignInAsFacility();
        var response = await _client.GetAsync($"{BaseApiUrl}{path}?pageSize=5&order={Uri.EscapeDataString(order)}");
        Assert.True(response.IsSuccessStatusCode, $"{path} {order}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }
}
