namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Services;

public class HirehubSyncServiceTests : HirehubTestBase
{
    private HirehubSyncService NewSyncService()
        => new(NullLoggerFactory.Instance, NewUserService(), NewJobService(), NewClinicianService(), NewApplicationService());

    [Fact]
    public async Task Sync_PushesUsersThenCliniciansThenJobsThenApplications()
    {
        // Arrange
        AddApplication();
        var order = new List<string>();
        jobClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .Callback(() => order.Add("job"))
            .ReturnsAsync((string _, BatchUpsertIntegrationJobsModel body) => BatchAnswer(body, _ => IntegrationBatchItemStatusConstants.Created));
        candidateClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationCandidatesModel>()))
            .Callback(() => order.Add("clinician"))
            .ReturnsAsync((string _, BatchUpsertIntegrationCandidatesModel body) =>
                CandidateAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Created));
        applicationClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationApplicationsModel>()))
            .Callback(() => order.Add("application"))
            .ReturnsAsync((string _, BatchUpsertIntegrationApplicationsModel body) =>
                ApplicationAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Created));

        // Act
        var result = await NewSyncService().Sync();

        // Assert
        Assert.False(result.Aborted);
        Assert.Equal(0, result.Failed);
        Assert.True(result.Jobs.Created > 0);
        Assert.Equal(1, result.Candidates.Created);
        Assert.Equal(1, result.JobApplications.Created);
        Assert.Equal("clinician", order.First());
        Assert.Equal("application", order.Last());
        Assert.True(order.IndexOf("job") > order.LastIndexOf("clinician"));
        Assert.True(result.Users.Created > 0);
    }

    [Fact]
    public async Task Sync_FatalUserFailure_DoesNotAttemptAnythingElse()
    {
        // Arrange
        AddApplication();
        userClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationUsersModel>()))
            .ThrowsAsync(Problem(403, "token_not_bound_to_client"));

        // Act
        var result = await NewSyncService().Sync();

        // Assert
        Assert.True(result.Aborted);
        Assert.Empty(pushedCandidates);
        Assert.Empty(pushedJobs);
        Assert.Empty(pushedApplications);
        Assert.Equal(0, result.Candidates.Total);
    }

    [Fact]
    public async Task Sync_FatalJobFailure_DoesNotAttemptApplications()
    {
        // Arrange
        AddApplication();
        jobClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ThrowsAsync(Problem(403, "token_not_bound_to_client"));

        // Act
        var result = await NewSyncService().Sync();

        // Assert
        Assert.True(result.Aborted);
        Assert.Empty(pushedApplications);
    }

    [Fact]
    public async Task Sync_IntegrationDisabled_DoesNothing()
    {
        // Arrange
        settings.Enabled = false;

        // Act
        var result = await NewSyncService().Sync();

        // Assert
        Assert.True(result.Aborted);
        Assert.Empty(pushedJobs);
    }
}
