using Moq;
using System.Text.Json;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Services;
using Nullref.LocumTenens.Integrations.Hirehub.Models;
using Nullref.LocumTenens.Integrations.Hirehub.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.AdminHirehub;

/// <summary>
/// The HireHub tab's facade. The connection and run services have their own tests in the Hirehub
/// project; here: only site admins get in, and the token never comes back out.
/// </summary>
public class AdminHirehubServiceTests : TestBase
{
    private readonly Mock<IHirehubConnectionService> _connection = new();
    private readonly Mock<IHirehubSyncRunService> _runs = new();
    private readonly AdminHirehubService _sut;
    private readonly DbEntity.FacilityUser _siteAdmin;

    public AdminHirehubServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<AdminHirehubService>(_connection.Object, _runs.Object);

        _siteAdmin = new DbEntity.FacilityUser
        {
            FacilityId = context.Facility.First().Id,
            FirstName = "Ada", LastName = "Admin", Email = "ada.admin@example.com", PasswordHash = "x",
            Role = FacilityUserRoleConstants.Admin, IsActive = true, IsSiteAdmin = true,
        };
        context.FacilityUser.Add(_siteAdmin);
        context.SaveChanges();
        SignInAs(_siteAdmin.Id);
    }

    private static HirehubConnectionStatus Status(bool configured = true) => new()
    {
        TokenSource = configured ? HirehubTokenSourceConstants.Stored : HirehubTokenSourceConstants.None,
        TokenHint = configured ? "3456" : null,
        TokenSavedTimestamp = configured ? DateTime.UtcNow : null,
        IsEnabled = configured,
        IsConfigured = configured,
        BaseUrl = "https://integration.hirehub.cc",
    };

    [Fact]
    public async Task EveryAction_ByANonSiteAdmin_IsForbidden_AndTouchesNothing()
    {
        SignInAs(context.FacilityUser.First(x => !x.IsSiteAdmin).Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetConnection());
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.UpdateConnection(new UpdateHirehubConnectionModel { ApiToken = "hh_live_abcdef123456", IsEnabled = true }));
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.DeleteToken());
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Test());
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Sync(new ExecuteHirehubSyncModel()));
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetSyncs());

        _connection.VerifyNoOtherCalls();
        _runs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetConnection_SaysWhetherThereIsATokenAndWhetherSyncIsAvailable()
    {
        _connection.Setup(x => x.GetStatus()).ReturnsAsync(Status());

        var result = await _sut.GetConnection();

        Assert.True(result.HasToken);
        Assert.True(result.CanSync);
        Assert.Equal("3456", result.TokenHint);
        Assert.Equal(HirehubTokenSourceConstants.Stored, result.TokenSource);
    }

    [Fact]
    public async Task GetConnection_NoToken_CannotSync()
    {
        _connection.Setup(x => x.GetStatus()).ReturnsAsync(Status(configured: false));

        var result = await _sut.GetConnection();

        Assert.False(result.HasToken);
        Assert.False(result.CanSync);
    }

    [Fact]
    public async Task UpdateConnection_PassesTheTokenAndWhoSavedIt_AndNeverEchoesTheToken()
    {
        _connection.Setup(x => x.Save("hh_live_abcdef123456", true, _siteAdmin.Id)).ReturnsAsync(Status());

        var result = await _sut.UpdateConnection(new UpdateHirehubConnectionModel { ApiToken = "hh_live_abcdef123456", IsEnabled = true });

        _connection.Verify(x => x.Save("hh_live_abcdef123456", true, _siteAdmin.Id), Times.Once);
        Assert.DoesNotContain("abcdef", JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task DeleteToken_RemovesIt()
    {
        _connection.Setup(x => x.RemoveToken()).ReturnsAsync(Status(configured: false));

        var result = await _sut.DeleteToken();

        Assert.False(result.CanSync);
        _connection.Verify(x => x.RemoveToken(), Times.Once);
    }

    [Fact]
    public async Task Test_ReturnsWhatHireHubSaid()
    {
        _connection.Setup(x => x.Test()).ReturnsAsync(new HirehubConnectionTest { Succeeded = true, ClientName = "Locum Tenens Partners" });

        var result = await _sut.Test();

        Assert.True(result.Succeeded);
        Assert.Equal("Locum Tenens Partners", result.ClientName);
    }

    [Fact]
    public async Task Sync_QueuesARunForTheCaller()
    {
        var run = new DbEntity.HirehubSyncRun { Status = HirehubSyncStatusConstants.Queued, RequestedByFacilityUserId = _siteAdmin.Id };
        _runs.Setup(x => x.Queue(_siteAdmin.Id, true)).ReturnsAsync(run);

        var result = await _sut.Sync(new ExecuteHirehubSyncModel { FullSync = true });

        Assert.Equal(run.Id, result.Id);
        Assert.Equal(HirehubSyncStatusConstants.Queued, result.Status);
        Assert.Equal("Ada Admin", result.RequestedBy);
    }

    [Fact]
    public async Task GetSyncs_MapsProgressFromTheRow_AndSurvivesDamagedJson()
    {
        var progress = new HirehubRunProgress();
        progress.Users.Started = true;
        progress.Users.Planned = 10;
        progress.Users.Created = 4;
        progress.Users.InvitesSent = 4;
        progress.Users.StartedTimestamp = new DateTime(2026, 10, 1, 10, 0, 5, DateTimeKind.Utc);
        progress.Users.FinishedTimestamp = new DateTime(2026, 10, 1, 10, 0, 35, DateTimeKind.Utc);
        progress.Failures.Add(new HirehubRunFailure { Stage = "Users", EntityId = Guid.NewGuid(), Code = "validation_failed", Message = "bad email" });
        var good = new DbEntity.HirehubSyncRun
        {
            Status = HirehubSyncStatusConstants.Running,
            Stage = "Users",
            ResultJson = JsonSerializer.Serialize(progress, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
        };
        var damaged = new DbEntity.HirehubSyncRun { Status = HirehubSyncStatusConstants.Failed, ResultJson = "{not json" };
        _runs.Setup(x => x.GetRecent(It.IsAny<int>())).ReturnsAsync([good, damaged]);

        var result = await _sut.GetSyncs();

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(10, result.Items[0].Users.Planned);
        Assert.Equal(4, result.Items[0].Users.InvitesSent);
        Assert.Equal(new NodaTime.LocalDateTime(2026, 10, 1, 10, 0, 5), result.Items[0].Users.StartedTimestamp);
        Assert.Equal(new NodaTime.LocalDateTime(2026, 10, 1, 10, 0, 35), result.Items[0].Users.FinishedTimestamp);
        Assert.Null(result.Items[0].Candidates.StartedTimestamp);
        Assert.Single(result.Items[0].Failures);
        Assert.Equal(0, result.Items[1].Users.Planned);
    }
}
