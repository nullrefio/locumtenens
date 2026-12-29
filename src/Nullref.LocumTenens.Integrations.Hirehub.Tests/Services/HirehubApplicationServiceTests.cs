namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Services;

public class HirehubApplicationServiceTests : HirehubTestBase
{
    [Fact]
    public async Task Push_SendsTheJobAndClinicianFirst_ThenTheApplicationAsABatchOfOne()
    {
        // Arrange
        var application = AddApplication();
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
        var result = await NewApplicationService().Push(application);

        // Assert
        Assert.Equal(HirehubPushOutcome.Created, result.Outcome);
        Assert.Equal(["job", "clinician", "application"], order);
        applicationClient.Verify(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationApplicationsModel>()), Times.Once);
    }

    [Fact]
    public async Task Push_WithoutDependencies_SendsOnlyTheApplication()
    {
        // Arrange
        var application = AddApplication();

        // Act
        await NewApplicationService().Push(application, pushDependencies: false);

        // Assert
        Assert.Empty(pushedJobs);
        Assert.Empty(pushedCandidates);
        var pushed = Assert.Single(pushedApplications);
        Assert.Equal(HirehubExternalId.For(application.JobId), pushed.JobExternalId);
        Assert.Equal(HirehubExternalId.For(application.ClinicianId), pushed.CandidateExternalId);
    }

    [Fact]
    public async Task Push_ApplicationHirehubAlreadyHas_ReportsUnchanged()
    {
        // Arrange
        applicationClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationApplicationsModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationApplicationsModel body) =>
                ApplicationAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Ignored));

        // Act
        var result = await NewApplicationService().Push(AddApplication());

        // Assert
        Assert.Equal(HirehubPushOutcome.Unchanged, result.Outcome);
    }

    [Fact]
    public async Task Push_ApplicationForADraftJob_IsSkippedAndNothingIsSent()
    {
        // Arrange
        var application = AddApplication(LoadJob(status: JobStatusConstants.Draft).Id);

        // Act
        var result = await NewApplicationService().Push(application);

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
        Assert.Empty(pushedApplications);
    }

    [Fact]
    public async Task Push_JobPushFails_TheApplicationIsNotSent()
    {
        // Arrange
        var application = AddApplication();
        jobClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationJobsModel body) => BatchAnswer(body, _ => IntegrationBatchItemStatusConstants.Failed));

        // Act
        var result = await NewApplicationService().Push(application);

        // Assert
        Assert.Equal(HirehubPushOutcome.Failed, result.Outcome);
        Assert.Equal("validation_failed", result.Code);
        Assert.Empty(pushedApplications);
    }

    [Fact]
    public async Task Push_DuplicateApplication_ReturnsTheConflictCode()
    {
        // Arrange
        applicationClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationApplicationsModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationApplicationsModel body) =>
                ApplicationAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Failed, errorCode: "duplicate_application"));

        // Act
        var result = await NewApplicationService().Push(AddApplication());

        // Assert
        Assert.Equal(HirehubPushOutcome.Failed, result.Outcome);
        Assert.Equal("duplicate_application", result.Code);
    }

    [Fact]
    public async Task Push_WithdrawnApplication_IsAlsoWithdrawnInHirehubThroughTheWithdrawBatch()
    {
        // Arrange
        var application = AddApplication(isWithdrawn: true);
        // Act
        var result = await NewApplicationService().Push(application);

        // Assert
        Assert.Equal(HirehubPushOutcome.Created, result.Outcome);
        var withdrawn = Assert.Single(withdrawnApplications);
        Assert.Equal(application.Id.ToString(), withdrawn.ExternalId);
        Assert.False(string.IsNullOrWhiteSpace(withdrawn.Reason));
    }

    [Fact]
    public async Task Push_AlreadyWithdrawnInHirehub_DoesNotWithdrawAgain()
    {
        // Arrange
        var application = AddApplication(isWithdrawn: true);
        applicationClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationApplicationsModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationApplicationsModel body) =>
                ApplicationAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Ignored, IntegrationApplicationStatusConstants.Withdrawn));

        // Act
        var result = await NewApplicationService().Push(application);

        // Assert
        Assert.Equal(HirehubPushOutcome.Unchanged, result.Outcome);
        Assert.Empty(withdrawnApplications);
    }

    [Fact]
    public async Task Push_PendingApplication_IsNeverWithdrawn()
    {
        // Act
        await NewApplicationService().Push(AddApplication());

        // Assert
        Assert.Empty(withdrawnApplications);
    }

    [Theory]
    [InlineData(JobApplicationStatusConstants.New)]
    [InlineData(JobApplicationStatusConstants.Reviewed)]
    [InlineData(JobApplicationStatusConstants.Interviewing)]
    [InlineData(JobApplicationStatusConstants.Offer)]
    [InlineData(JobApplicationStatusConstants.Hired)]
    public async Task Push_AnyPipelineStatus_IsSubmittedAndNeverWithdrawn(JobApplicationStatusConstants status)
    {
        // Act
        var result = await NewApplicationService().Push(AddApplication(status: status));

        // Assert: HireHub runs its own pipeline, so only IsWithdrawn changes what is sent.
        Assert.Equal(HirehubPushOutcome.Created, result.Outcome);
        Assert.Single(pushedApplications);
        Assert.Empty(withdrawnApplications);
    }

    [Fact]
    public async Task Push_SendsTheClinicianLicensesAsLicensedStates()
    {
        // Arrange
        var application = AddApplication();
        var state = context.State.AsNoTracking().OrderBy(x => x.Abbr).First();
        context.ClinicianStateLicense.Add(new DbEntity.ClinicianStateLicense
        {
            ClinicianId = application.ClinicianId,
            StateId = state.Id,
            StateName = state.Name,
            Status = LicenseStatusConstants.Verified,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();

        // Act
        await NewApplicationService().Push(application, pushDependencies: false);

        // Assert
        var pushed = Assert.Single(pushedApplications);
        Assert.Equal(state.Abbr, Assert.Single(pushed.SupplementalAnswers, x => x.Question == "Licensed states").Answer);
    }

    [Fact]
    public async Task Sync_SendsEachClinicianTheirOwnLicenses()
    {
        // Arrange
        var application = AddApplication();
        var state = context.State.AsNoTracking().OrderBy(x => x.Abbr).First();
        context.ClinicianStateLicense.Add(new DbEntity.ClinicianStateLicense
        {
            ClinicianId = application.ClinicianId,
            StateId = state.Id,
            StateName = state.Name,
            Status = LicenseStatusConstants.Verified,
            IsCompact = true,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();

        // Act
        await NewApplicationService().Sync();

        // Assert
        var pushed = Assert.Single(pushedApplications);
        Assert.Equal($"{state.Abbr} (compact license held)", Assert.Single(pushed.SupplementalAnswers, x => x.Question == "Licensed states").Answer);
    }

    [Fact]
    public async Task Sync_LeavesOutApplicationsToDraftJobs()
    {
        // Arrange
        AddApplication(LoadJob(0, JobStatusConstants.Draft).Id);
        var published = AddApplication(LoadJob(1).Id);

        // Act
        var result = await NewApplicationService().Sync();

        // Assert
        Assert.Equal(1, result.Total);
        Assert.Equal(HirehubExternalId.For(published.JobId), Assert.Single(pushedApplications).JobExternalId);
    }

    [Fact]
    public async Task Sync_LeavesOutApplicationsOfInactiveClinicians()
    {
        // Arrange
        AddApplication();
        var clinician = context.Clinician.First();
        clinician.IsActive = false;
        context.SaveChanges();
        context.ChangeTracker.Clear();

        // Act
        var result = await NewApplicationService().Sync();

        // Assert
        Assert.Equal(0, result.Total);
        Assert.Empty(pushedApplications);
    }

    [Fact]
    public async Task Sync_Since_PushesOnlyWhatChangedAtOrAfterIt()
    {
        // Arrange
        AddApplication();

        // Act
        var none = await NewApplicationService().Sync(DateTime.UtcNow.AddDays(1));
        var all = await NewApplicationService().Sync(DateTime.UtcNow.AddDays(-1));

        // Assert
        Assert.Equal(0, none.Total);
        Assert.Equal(1, all.Created);
    }

    [Fact]
    public async Task Push_UnknownApplication_Fails()
    {
        // Act
        var result = await NewApplicationService().Push(Guid.NewGuid());

        // Assert
        Assert.Equal(HirehubPushOutcome.Failed, result.Outcome);
        Assert.Equal("entity_not_found", result.Code);
    }

    [Fact]
    public async Task Push_IntegrationDisabled_Skips()
    {
        // Arrange
        settings.Enabled = false;

        // Act
        var result = await NewApplicationService().Push(AddApplication());

        // Assert
        Assert.Equal(HirehubPushOutcome.Skipped, result.Outcome);
        client.VerifyGet(x => x.Applications, Times.Never);
    }

    [Fact]
    public async Task Sync_SubmitsEveryApplication_WithoutRepushingItsJobOrClinician()
    {
        // Arrange
        AddApplication(LoadJob(0).Id);
        AddApplication(LoadJob(1).Id, clinicianId: null);

        // Act
        var result = await NewApplicationService().Sync();

        // Assert - the clinician only applies to a job once, so the second row is a real second application
        Assert.Equal(2, result.Created);
        Assert.Empty(pushedJobs);
        Assert.Empty(pushedCandidates);
    }

    [Fact]
    public async Task Push_WithdrawFails_ReportsTheFailureCode()
    {
        // Arrange
        var application = AddApplication(isWithdrawn: true);
        applicationClient.Setup(x => x.WithdrawBatchAsync(It.IsAny<string>(), It.IsAny<IntegrationApplicationWithdrawBatchModel>()))
            .ReturnsAsync((string _, IntegrationApplicationWithdrawBatchModel body) =>
                ApplicationAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Failed, errorCode: "no_withdrawn_stage"));

        // Act
        var result = await NewApplicationService().Push(application);

        // Assert
        Assert.Equal(HirehubPushOutcome.Failed, result.Outcome);
        Assert.Equal("no_withdrawn_stage", result.Code);
    }

    [Fact]
    public async Task Sync_WithdrawnApplications_AreWithdrawnTogetherInOneRequest()
    {
        // Arrange
        AddApplication(LoadJob(0).Id, isWithdrawn: true);
        AddApplication(LoadJob(1).Id, isWithdrawn: true);
        AddApplication(LoadJob(2).Id);

        // Act
        var result = await NewApplicationService().Sync();

        // Assert: SyncBatchSize is 2, so the three applications go out as 2 + 1 and the two withdrawals as 2 (the chunk of the first two).
        Assert.Equal(3, result.Total);
        Assert.Equal([2, 1], applicationBatchSizes);
        Assert.Equal(2, withdrawnApplications.Count);
    }

    [Fact]
    public async Task Sync_SendsManyApplicationsPerRequest_AndCapsTheChunkAtHirehubsLimit()
    {
        // Arrange
        for (var i = 0; i < 3; i++) AddApplication(LoadJob(i).Id);

        // Act
        await NewApplicationService().Sync();
        settings.SyncBatchSize = 100_000;
        applicationBatchSizes.Clear();
        await NewApplicationService().Sync();

        // Assert
        Assert.All(applicationBatchSizes, size => Assert.True(size <= ApplicationClientExtensions.MaxBatchSize));
    }

    [Fact]
    public async Task Sync_WholeBatchRequestFails_FailsThoseApplicationsWithoutThrowing()
    {
        // Arrange
        AddApplication();
        applicationClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationApplicationsModel>()))
            .ThrowsAsync(new ApiException("boom", 500, string.Empty, new Dictionary<string, IEnumerable<string>>(), null));

        // Act
        var result = await NewApplicationService().Sync();

        // Assert
        Assert.Equal(1, result.Failed);
        Assert.False(result.Aborted);
    }
}
