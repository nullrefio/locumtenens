namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Services;

public class HirehubJobServiceTests : HirehubTestBase
{
    [Fact]
    public async Task Push_PublishedJob_SendsABatchOfOneUnderItsIdAndReportsCreated()
    {
        // Arrange
        var job = LoadJob();

        // Act
        var result = await NewJobService().Push(job);

        // Assert
        Assert.Equal(HirehubPushOutcome.Created, result.Outcome);
        Assert.Equal(job.Id, result.EntityId);
        Assert.NotNull(result.HirehubId);
        jobClient.Verify(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()), Times.Once);
        var sent = Assert.Single(pushedJobs);
        Assert.Equal(job.Id.ToString(), sent.ExternalId);
        Assert.Equal(job.Title, sent.Title);
        Assert.Equal([1], jobBatchSizes);
    }

    [Fact]
    public async Task Push_JobWithoutItsLookupsLoaded_IsReadAgainFromTheDatabase()
    {
        // Arrange
        var bare = context.Job.AsNoTracking().First();

        // Act
        var result = await NewJobService().Push(bare);

        // Assert
        Assert.Equal(HirehubPushOutcome.Created, result.Outcome);
        Assert.False(string.IsNullOrEmpty(Assert.Single(pushedJobs).Facility));
    }

    [Fact]
    public async Task Push_ById_LoadsAndPushesTheJob()
    {
        // Arrange
        var job = LoadJob();

        // Act
        var result = await NewJobService().Push(job.Id);

        // Assert
        Assert.Equal(HirehubPushOutcome.Created, result.Outcome);
    }

    [Fact]
    public async Task Push_UnknownJob_FailsWithoutCallingHirehub()
    {
        // Act
        var result = await NewJobService().Push(Guid.NewGuid());

        // Assert
        Assert.Equal(HirehubPushOutcome.Failed, result.Outcome);
        Assert.Equal("entity_not_found", result.Code);
        Assert.Empty(pushedJobs);
    }

    [Fact]
    public async Task Push_IntegrationDisabled_SkipsWithoutTouchingTheDatabaseOrHirehub()
    {
        // Arrange
        settings.Enabled = false;

        // Act
        var result = await NewJobService().Push(LoadJob());

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
        client.VerifyGet(x => x.Jobs, Times.Never);
    }

    [Fact]
    public async Task Push_NoTokenConfigured_Skips()
    {
        // Arrange
        settings.ApiToken = string.Empty;

        // Act
        var result = await NewJobService().Push(LoadJob());

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
    }

    [Fact]
    public async Task Push_DraftJob_IsSkipped()
    {
        // Act
        var result = await NewJobService().Push(LoadJob(status: JobStatusConstants.Draft));

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
        Assert.Empty(pushedJobs);
    }

    [Fact]
    public async Task Push_HirehubHoldsANewerCopy_ReportsUnchanged()
    {
        // Arrange
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationJobsModel body) => BatchAnswer(body, _ => IntegrationBatchItemStatusConstants.Ignored));

        // Act
        var result = await NewJobService().Push(LoadJob());

        // Assert
        Assert.Equal(HirehubPushOutcome.Unchanged, result.Outcome);
    }

    [Fact]
    public async Task Push_SecondPushOfAKnownJob_ReportsUpdated()
    {
        // Arrange
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationJobsModel body) => BatchAnswer(body, _ => IntegrationBatchItemStatusConstants.Updated));

        // Act
        var result = await NewJobService().Push(LoadJob());

        // Assert
        Assert.Equal(HirehubPushOutcome.Updated, result.Outcome);
    }

    [Fact]
    public async Task Push_HirehubRejectsThePayload_ReturnsTheCodeInsteadOfThrowing()
    {
        // Arrange
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ThrowsAsync(Problem(422, "validation_failed", "title is required"));

        // Act
        var result = await NewJobService().Push(LoadJob());

        // Assert
        Assert.Equal(HirehubPushOutcome.Failed, result.Outcome);
        Assert.False(result.Succeeded);
        Assert.False(result.IsFatal);
        Assert.Equal("validation_failed", result.Code);
        Assert.Contains("title is required", result.Message);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(429)]
    public async Task Push_BadTokenOrRateLimit_IsFatal(int status)
    {
        // Arrange
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ThrowsAsync(new ApiException("status", status, string.Empty, new Dictionary<string, IEnumerable<string>>(), null));

        // Act
        var result = await NewJobService().Push(LoadJob());

        // Assert
        Assert.Equal(HirehubPushOutcome.Failed, result.Outcome);
        Assert.True(result.IsFatal);
    }

    [Fact]
    public async Task Push_HirehubUnreachable_ReturnsAFailureInsteadOfThrowing()
    {
        // Arrange
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ThrowsAsync(new HttpRequestException("connection refused"));

        // Act
        var result = await NewJobService().Push(LoadJob());

        // Assert
        Assert.Equal(HirehubPushOutcome.Failed, result.Outcome);
        Assert.False(result.IsFatal);
        Assert.Contains("connection refused", result.Message);
    }

    [Fact]
    public async Task Push_HirehubDoesNotKnowTheRecruiter_ResendsTheJobWithoutOne()
    {
        // Arrange: the job was written by an active seat, which HireHub does not know.
        var job = LoadJob();
        var seat = context.FacilityUser.AsNoTracking().First(x => x.IsActive).Id;
        var tracked = context.Job.First(x => x.Id == job.Id);
        tracked.CreatedByFacilityUserId = seat;
        context.SaveChanges();
        context.ChangeTracker.Clear();
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .Callback((string _, BatchUpsertIntegrationJobsModel body) =>
            {
                jobBatchSizes.Add(body.Items.Count);
                pushedJobs.AddRange(body.Items.Select(x => new BatchIntegrationJobItemModel { ExternalId = x.ExternalId, ExternalRecruiterUserId = x.ExternalRecruiterUserId }));
            })
            .ReturnsAsync((string _, BatchUpsertIntegrationJobsModel body) => BatchAnswer(
                body,
                item => item.ExternalRecruiterUserId is not null ? IntegrationBatchItemStatusConstants.Failed : IntegrationBatchItemStatusConstants.Created,
                "user_not_found"));

        // Act
        var result = await NewJobService().Push(job.Id);

        // Assert: two requests of one job each; the second one carries no recruiter.
        Assert.Equal(HirehubPushOutcome.Created, result.Outcome);
        Assert.Equal([1, 1], jobBatchSizes);
        Assert.NotNull(pushedJobs[0].ExternalRecruiterUserId);
        Assert.Null(pushedJobs[1].ExternalRecruiterUserId);
    }

    [Fact]
    public async Task Sync_PushesEveryNonDraftJobInBatches_AndLeavesDraftsOut()
    {
        // Arrange
        LoadJob(0, JobStatusConstants.Draft);
        LoadJob(1, JobStatusConstants.Draft);
        var expected = context.Job.AsNoTracking().Count(x => x.Status != JobStatusConstants.Draft);

        // Act
        var result = await NewJobService().Sync();

        // Assert
        Assert.Equal(expected, result.Created);
        Assert.Equal(expected, pushedJobs.Count);
        Assert.False(result.Aborted);
    }

    [Fact]
    public async Task Sync_SendsManyJobsPerRequest_NotOneRequestPerJob()
    {
        // Arrange
        var expected = context.Job.AsNoTracking().Count(x => x.Status != JobStatusConstants.Draft);

        // Act
        await NewJobService().Sync();

        // Assert: SyncBatchSize is 2 in the test settings, so six jobs go in three requests of two.
        Assert.Equal(expected, jobBatchSizes.Sum());
        Assert.All(jobBatchSizes, size => Assert.True(size is > 1 and <= 2));
        Assert.Equal((int)Math.Ceiling(expected / 2d), jobBatchSizes.Count);
    }

    [Fact]
    public async Task Sync_BatchSizeSettingAboveHirehubsLimit_IsCappedAtTheLimit()
    {
        // Arrange
        settings.SyncBatchSize = 10_000;

        // Act
        await NewJobService().Sync();

        // Assert
        Assert.All(jobBatchSizes, size => Assert.True(size <= JobClientExtensions.MaxBatchSize));
    }

    [Fact]
    public async Task Sync_SendsEachJobUnderItsIdWithTheMappersFields()
    {
        // Arrange
        var job = LoadJob();

        // Act
        await NewJobService().Sync();

        // Assert
        var expected = job.ToHirehubModel(settings)!;
        var sent = Assert.Single(pushedJobs, x => x.ExternalId == HirehubExternalId.For(job.Id));
        Assert.Equal(expected.Title, sent.Title);
        Assert.Equal(expected.Status, sent.Status);
        Assert.Equal(expected.Facility, sent.Facility);
        Assert.Equal(expected.ExternalRecruiterUserId, sent.ExternalRecruiterUserId);
        Assert.Equal(expected.SourceUpdatedAt, sent.SourceUpdatedAt);
    }

    [Fact]
    public async Task Sync_ItemsHirehubReportsByStatus_AreTalliedAsCreatedUpdatedAndUnchanged()
    {
        // Arrange
        var ids = context.Job.AsNoTracking().Where(x => x.Status != JobStatusConstants.Draft).OrderBy(x => x.CreatedTimestamp).Select(x => x.Id).ToList();
        var updated = HirehubExternalId.For(ids[0]);
        var ignored = HirehubExternalId.For(ids[1]);
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationJobsModel body) => BatchAnswer(body, item =>
                item.ExternalId == updated ? IntegrationBatchItemStatusConstants.Updated
                : item.ExternalId == ignored ? IntegrationBatchItemStatusConstants.Ignored
                : IntegrationBatchItemStatusConstants.Created));

        // Act
        var result = await NewJobService().Sync();

        // Assert
        Assert.Equal(1, result.Updated);
        Assert.Equal(1, result.Unchanged);
        Assert.Equal(ids.Count - 2, result.Created);
        Assert.Equal(0, result.Failed);
    }

    [Fact]
    public async Task Sync_HirehubDoesNotKnowTheRecruiter_ResendsThoseJobsWithoutOne()
    {
        // Arrange: every job was written by an active seat, which HireHub does not know.
        var seat = context.FacilityUser.AsNoTracking().First(x => x.IsActive).Id;
        foreach (var job in context.Job.ToList())
        {
            job.CreatedByFacilityUserId = seat;
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();
        var expected = context.Job.AsNoTracking().Count(x => x.Status != JobStatusConstants.Draft);
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .Callback((string _, BatchUpsertIntegrationJobsModel body) => jobBatchSizes.Add(body.Items.Count))
            .ReturnsAsync((string _, BatchUpsertIntegrationJobsModel body) => BatchAnswer(
                body,
                item => item.ExternalRecruiterUserId is not null ? IntegrationBatchItemStatusConstants.Failed : IntegrationBatchItemStatusConstants.Created,
                "user_not_found"));

        // Act
        var result = await NewJobService().Sync();

        // Assert: nothing is lost to the unknown recruiter; each chunk went out, then again without recruiters.
        Assert.Equal(0, result.Failed);
        Assert.Equal(expected, result.Created);
        Assert.Equal(2 * (int)Math.Ceiling(expected / 2d), jobBatchSizes.Count);
    }

    [Fact]
    public async Task Sync_WholeBatchRequestFailsWithAServerError_FailsThoseJobsAndKeepsGoing()
    {
        // Arrange
        var calls = 0;
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .Returns((string _, BatchUpsertIntegrationJobsModel body) =>
                ++calls == 1
                    ? throw new ApiException("status", 503, string.Empty, new Dictionary<string, IEnumerable<string>>(), null)
                    : Task.FromResult(BatchAnswer(body, _ => IntegrationBatchItemStatusConstants.Created)));

        // Act
        var result = await NewJobService().Sync();

        // Assert: the first request's two jobs failed, the rest were still sent.
        Assert.Equal(2, result.Failed);
        Assert.True(result.Created > 0);
        Assert.False(result.Aborted);
    }

    [Fact]
    public async Task Sync_HirehubAnswersWithoutAResultForAJob_ReportsThatJobFailed()
    {
        // Arrange
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationJobsModel body) =>
            {
                body.Items = new System.Collections.ObjectModel.Collection<BatchIntegrationJobItemModel>(body.Items.Skip(1).ToList());
                return BatchAnswer(body, _ => IntegrationBatchItemStatusConstants.Created);
            });

        // Act
        var result = await NewJobService().Sync();

        // Assert
        Assert.True(result.Failed > 0);
        Assert.All(result.Failures, failure => Assert.Equal("missing_batch_result", failure.Code));
    }

    [Fact]
    public async Task Sync_Since_PushesOnlyWhatChangedAtOrAfterIt()
    {
        // Act
        var none = await NewJobService().Sync(DateTime.UtcNow.AddDays(1));
        var all = await NewJobService().Sync(DateTime.UtcNow.AddDays(-1));

        // Assert
        Assert.Equal(0, none.Total);
        Assert.True(all.Total > 0);
    }

    [Fact]
    public async Task Sync_FatalFailure_StopsTheRun()
    {
        // Arrange
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ThrowsAsync(Problem(403, "integration_client_inactive"));

        // Act
        var result = await NewJobService().Sync();

        // Assert: the first request (two jobs, see SyncBatchSize) failed as a whole and nothing after it was sent.
        Assert.True(result.Aborted);
        Assert.Equal(2, result.Failed);
        Assert.Equal(2, result.Total);
        Assert.Contains("integration_client_inactive", result.AbortReason);
        jobClient.Verify(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()), Times.Once);
    }

    [Fact]
    public async Task Sync_OneJobFails_TheRestStillGo()
    {
        // Arrange
        var bad = LoadJob().Id;
        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationJobsModel body) => BatchAnswer(body, item =>
                item.ExternalId == bad.ToString() ? IntegrationBatchItemStatusConstants.Failed : IntegrationBatchItemStatusConstants.Created));

        // Act
        var result = await NewJobService().Sync();

        // Assert
        Assert.Equal(1, result.Failed);
        Assert.Equal(bad, Assert.Single(result.Failures).EntityId);
        Assert.True(result.Created > 0);
        Assert.False(result.Aborted);
    }

    [Fact]
    public async Task Sync_IntegrationDisabled_DoesNothing()
    {
        // Arrange
        settings.Enabled = false;

        // Act
        var result = await NewJobService().Sync();

        // Assert
        Assert.True(result.Aborted);
        Assert.Equal(0, result.Total);
        client.VerifyGet(x => x.Jobs, Times.Never);
    }
}
