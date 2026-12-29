namespace Nullref.LocumTenens.WebsiteApi.Tests.Controllers;

/// <summary>
/// Messaging, which is one set of endpoints serving both account types.
/// </summary>
/// <remarks>
/// The controller carries a bare <c>[Authorize]</c> rather than a role — that is deliberate, and
/// these tests are what hold it in place. Both types resolve to a party, and authorization is
/// participation in the thread rather than which type the caller is.
/// </remarks>
public class MessageControllerIT : IntegrationTestBase
{
    public MessageControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
        : base(factory, outputHelper) { }

    [Theory]
    [InlineData("message/conversation")]
    [InlineData("message/unread-count")]
    public async Task Endpoints_Are401ForAnAnonymousCaller(string path)
    {
        SignOut();

        var response = await _client.GetAsync($"{BaseApiUrl}{path}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>
    /// Both account types reach the same endpoint, and neither gets a 403 for being the wrong one.
    /// </summary>
    /// <remarks>
    /// A <c>Party</c> row is created at registration (or the first job application, for seeded
    /// clinicians), never at login — so this registers fresh accounts of each type rather than
    /// signing in as the seeded ones, which under <c>smallTest</c> seeding carry no activity layer
    /// and therefore no party yet.
    /// </remarks>
    [Fact]
    public async Task Conversations_AreReadableByBothAccountTypes()
    {
        await RegisterAndSignInAsClinician();
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{BaseApiUrl}message/conversation")).StatusCode);

        await RegisterAndSignInAsFacility();
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{BaseApiUrl}message/conversation")).StatusCode);
    }

    [Fact]
    public async Task UnreadCount_IsANumberForBothAccountTypes()
    {
        await RegisterAndSignInAsClinician();
        Assert.True(await UnreadCount() >= 0);

        await RegisterAndSignInAsFacility();
        Assert.True(await UnreadCount() >= 0);

        async Task<int> UnreadCount()
        {
            using var body = JsonDocument.Parse(await _client.GetStringAsync($"{BaseApiUrl}message/unread-count"));
            return body.RootElement.GetProperty("count").GetInt32();
        }
    }

    /// <summary>
    /// Membership is the authorization check for every thread operation, checked before existence
    /// — a caller who is not a participant on an unknown id gets the same 403 as a non-participant
    /// on a real thread, never a 404 that would distinguish the two.
    /// </summary>
    [Fact]
    public async Task Conversation_Is403ForAnUnknownThread()
    {
        await RegisterAndSignInAsClinician();

        var response = await _client.GetAsync($"{BaseApiUrl}message/conversation/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// Membership is the authorization check: a signed-in account that is not on the thread gets a
    /// 403 and never its contents.
    /// </summary>
    [Fact]
    public async Task Conversation_Is403ForANonParticipant()
    {
        var conversationId = await CreateConversation();

        // A different facility user, who is definitely not on that thread.
        await RegisterAndSignInAsFacility();

        var response = await _client.GetAsync($"{BaseApiUrl}message/conversation/{conversationId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// Reading a thread, replying to it, and marking it read — the loop a recruiter runs all day.
    /// </summary>
    [Fact]
    public async Task Reply_AppendsToTheThread()
    {
        var conversationId = await CreateConversationAsSignedInFacility();

        using var before = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}message/conversation/{conversationId}"));
        var countBefore = before.RootElement.GetProperty("messages").GetArrayLength();

        var response = await _client.PostAsJsonAsync(
            $"{BaseApiUrl}message/conversation/{conversationId}",
            new { body = "Thanks for applying — are you available for a call this week?" });

        Assert.True(
            response.IsSuccessStatusCode,
            $"Reply failed ({(int)response.StatusCode}): {await response.Content.ReadAsStringAsync()}");

        using var after = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}message/conversation/{conversationId}"));

        Assert.Equal(countBefore + 1, after.RootElement.GetProperty("messages").GetArrayLength());
    }

    [Fact]
    public async Task Reply_Is400ForAnEmptyBody()
    {
        var conversationId = await CreateConversationAsSignedInFacility();

        var response = await _client.PostAsJsonAsync(
            $"{BaseApiUrl}message/conversation/{conversationId}",
            new { body = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ------------------------------------------------------------------------------ fixture help

    /// <summary>
    /// Registers a fresh facility and clinician, posts a job as the facility, applies to it as
    /// the clinician — which is what opens a conversation — and leaves the facility signed back
    /// in as the participant. <c>smallTest</c> seeding carries no pre-built message threads.
    /// </summary>
    private async Task<Guid> CreateConversationAsSignedInFacility()
    {
        var facilityEmail = await RegisterAndSignInAsFacility();
        var jobId = await PostJobAsSignedInFacility();

        await RegisterAndSignInAsClinician();
        await ApplyAsSignedInClinician(jobId);

        await SignInAs($"{BaseApiUrl}facility-user/login", facilityEmail);

        using var list = JsonDocument.Parse(
            await _client.GetStringAsync($"{BaseApiUrl}message/conversation"));
        return list.RootElement.GetProperty("items")[0].GetProperty("conversationId").GetGuid();
    }

    private Task<Guid> CreateConversation() => CreateConversationAsSignedInFacility();
}
