namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Services;

public class HirehubUserServiceTests : HirehubTestBase
{
    private Guid SeatId(Action<DbEntity.FacilityUser>? change = null)
    {
        var seat = context.FacilityUser.First();
        if (change is not null)
        {
            change(seat);
            context.SaveChanges();
            context.ChangeTracker.Clear();
        }

        return seat.Id;
    }

    [Fact]
    public async Task Push_ActiveSeat_SendsABatchOfOneStaffUserWithoutRoles()
    {
        // Arrange
        var id = SeatId(x => { x.Email = "  Sam.Smith@Example.com "; x.JobTitle = "Director"; });

        // Act
        var result = await NewUserService().Push(id);

        // Assert
        Assert.True(result.Succeeded);
        var sent = Assert.Single(pushedUsers);
        Assert.Equal(id.ToString(), sent.ExternalId);
        Assert.Equal([1], userBatchSizes);
        Assert.Equal("sam.smith@example.com", sent.Email);
        Assert.StartsWith("Director - ", sent.Title);
        Assert.True(sent.IsActive);
        Assert.True(sent.ExternalRoles is null || !sent.ExternalRoles.Any());
    }

    [Fact]
    public async Task Push_PendingInvitation_IsSkippedAndNothingIsSent()
    {
        // Arrange
        var id = SeatId(x => { x.IsActive = false; x.LastLoginTimestamp = null; });

        // Act
        var result = await NewUserService().Push(id);

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
        Assert.Empty(pushedUsers);
        Assert.Empty(deactivatedUsers);
    }

    [Fact]
    public async Task Push_DeactivatedSeatThatSignedIn_DeactivatesTheHireHubUser()
    {
        // Arrange
        var id = SeatId(x => { x.IsActive = false; x.LastLoginTimestamp = DateTime.UtcNow.AddDays(-3); });

        // Act
        var result = await NewUserService().Push(id);

        // Assert
        Assert.True(result.Succeeded);
        Assert.Empty(pushedUsers);
        Assert.Equal([HirehubExternalId.For(id)], deactivatedUsers);
    }

    [Fact]
    public async Task Push_DeactivatedSeatHireHubNeverHeardOf_IsSkipped()
    {
        // Arrange
        var id = SeatId(x => { x.IsActive = false; x.LastLoginTimestamp = DateTime.UtcNow.AddDays(-3); });
        userClient.Setup(x => x.DeactivateBatchAsync(It.IsAny<string>(), It.IsAny<IntegrationUserActionBatchModel>()))
            .ReturnsAsync((string _, IntegrationUserActionBatchModel body) =>
                UserAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Failed, "user_not_found"));

        // Act
        var result = await NewUserService().Push(id);

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
    }

    [Fact]
    public async Task Push_HireHubSendsAnInvite_ItIsCountedOnTheResult()
    {
        // Act
        var result = await NewUserService().Push(SeatId());

        // Assert
        Assert.True(result.InviteSent);
        Assert.Equal(HirehubPushOutcome.Created, result.Outcome);
    }

    [Fact]
    public async Task Sync_SendsEveryActiveSeat_AndReportsProgress()
    {
        // Arrange
        var expected = context.FacilityUser.Count(x => x.IsActive);
        var stages = new List<HirehubSyncStage>();
        var progress = new Mock<IHirehubSyncProgress>();
        progress.Setup(x => x.Report(It.IsAny<HirehubSyncStage>(), It.IsAny<HirehubSyncResult>()))
            .Callback((HirehubSyncStage stage, HirehubSyncResult _) => stages.Add(stage))
            .Returns(Task.CompletedTask);

        // Act
        var result = await NewUserService().Sync(progress: progress.Object);

        // Assert
        Assert.Equal(expected, pushedUsers.Count);
        Assert.Equal(expected, result.Created);
        Assert.Equal(expected, result.InvitesSent);
        Assert.Equal(expected, result.Planned);
        Assert.All(stages, x => Assert.Equal(HirehubSyncStage.Users, x));
        Assert.NotEmpty(stages);
    }

    [Fact]
    public async Task Sync_IntegrationNotConfigured_AbortsWithoutCalling()
    {
        // Arrange
        settings.Enabled = false;

        // Act
        var result = await NewUserService().Sync();

        // Assert
        Assert.True(result.Aborted);
        Assert.Empty(pushedUsers);
    }

    [Fact]
    public async Task Sync_RateLimited_WaitsAndRetriesTheSameBatch()
    {
        // Arrange
        settings.MaxRateLimitWaitSeconds = 0;
        var calls = 0;
        userClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationUsersModel>()))
            .Returns((string _, BatchUpsertIntegrationUsersModel body) =>
                ++calls == 1
                    ? throw new ApiException("slow down", 429, string.Empty, new Dictionary<string, IEnumerable<string>>(), null)
                    : Task.FromResult(UserAnswer(body, _ => IntegrationBatchItemStatusConstants.Created)));

        // Act
        var result = await NewUserService().Sync();

        // Assert
        Assert.False(result.Aborted);
        Assert.Equal(0, result.Failed);
        Assert.True(calls > 1);
    }

    [Fact]
    public async Task Sync_SendsManySeatsPerRequest_AndDeactivatesTheOnesThatLeft()
    {
        // Arrange
        var seats = context.FacilityUser.ToList();
        Assert.True(seats.Count >= 2);
        var left = seats[0];
        left.IsActive = false;
        left.LastLoginTimestamp = DateTime.UtcNow.AddDays(-3);
        context.SaveChanges();
        context.ChangeTracker.Clear();

        // Act
        var result = await NewUserService().Sync();

        // Assert
        Assert.Equal([HirehubExternalId.For(left.Id)], deactivatedUsers);
        Assert.DoesNotContain(pushedUsers, x => x.ExternalId == HirehubExternalId.For(left.Id));
        Assert.All(userBatchSizes, size => Assert.True(size <= UserClientExtensions.MaxBatchSize));
        Assert.Equal(0, result.Failed);
    }

    [Fact]
    public async Task Sync_BatchSizeSettingAboveHirehubsLimit_IsCappedAtTheLimit()
    {
        // Arrange
        settings.SyncBatchSize = 100_000;

        // Act
        await NewUserService().Sync();

        // Assert
        Assert.All(userBatchSizes, size => Assert.True(size <= UserClientExtensions.MaxBatchSize));
    }

    [Fact]
    public async Task Sync_ItemHireHubRefuses_FailsThatSeatWithItsCode()
    {
        // Arrange
        userClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationUsersModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationUsersModel body) =>
                UserAnswer(body, _ => IntegrationBatchItemStatusConstants.Failed, "email_belongs_to_non_integration_user"));

        // Act
        var result = await NewUserService().Sync();

        // Assert
        Assert.Equal(context.FacilityUser.Count(x => x.IsActive), result.Failed);
        Assert.False(result.Aborted);
    }
}
