using Microsoft.Extensions.DependencyInjection;
using Nullref.Common.ModelBases.Exceptions;

namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Services;

public class HirehubSyncRunServiceTests : HirehubTestBase
{
    private readonly Mock<IHirehubConnectionService> _connection = new();

    private HirehubSyncRunService NewRunService()
    {
        var sync = new HirehubSyncService(NullLoggerFactory.Instance, NewUserService(), NewJobService(), NewClinicianService(), NewApplicationService());
        return new(NullLoggerFactory.Instance, context, settings, sync, _connection.Object);
    }

    private DbEntity.HirehubSyncRun AddRun(HirehubSyncStatusConstants status, DateTime? started = null, DateTime? finished = null)
    {
        var run = new DbEntity.HirehubSyncRun { Status = status, StartedTimestamp = started, FinishedTimestamp = finished };
        context.HirehubSyncRun.Add(run);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return run;
    }

    [Fact]
    public async Task Queue_NotConfigured_IsRefused()
    {
        // Arrange
        settings.Enabled = false;

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => NewRunService().Queue(null, false));
        Assert.Empty(context.HirehubSyncRun);
    }

    [Theory]
    [InlineData(HirehubSyncStatusConstants.Queued)]
    [InlineData(HirehubSyncStatusConstants.Running)]
    public async Task Queue_AnotherRunInProgress_IsRefused(HirehubSyncStatusConstants busy)
    {
        // Arrange
        AddRun(busy);

        // Act / Assert
        await Assert.ThrowsAsync<EntityExistsException>(() => NewRunService().Queue(null, false));
    }

    [Fact]
    public async Task Queue_FirstRun_IsFull()
    {
        // Act
        var run = await NewRunService().Queue(Guid.NewGuid(), false);

        // Assert
        Assert.Equal(HirehubSyncStatusConstants.Queued, run.Status);
        Assert.Null(run.Since);
    }

    [Fact]
    public async Task Queue_AfterACleanRun_SendsOnlyWhatChangedSinceItStarted()
    {
        // Arrange
        var started = DateTime.UtcNow.AddHours(-2);
        AddRun(HirehubSyncStatusConstants.Completed, started);
        AddRun(HirehubSyncStatusConstants.CompletedWithErrors, DateTime.UtcNow.AddHours(-1));

        // Act
        var run = await NewRunService().Queue(null, false);

        // Assert
        Assert.Equal(started, run.Since);
    }

    [Fact]
    public async Task Queue_FullSyncRequested_IgnoresEarlierRuns()
    {
        // Arrange
        AddRun(HirehubSyncStatusConstants.Completed, DateTime.UtcNow.AddHours(-2));

        // Act
        var run = await NewRunService().Queue(null, true);

        // Assert
        Assert.Null(run.Since);
    }

    [Fact]
    public async Task ClaimNext_TakesTheOldestQueuedRun_AndMarksItRunning()
    {
        // Arrange
        var service = NewRunService();
        var queued = await service.Queue(null, false);

        // Act
        var claimed = await service.ClaimNext();

        // Assert
        Assert.Equal(queued.Id, claimed);
        Assert.Equal(HirehubSyncStatusConstants.Running, context.HirehubSyncRun.AsNoTracking().Single().Status);
        Assert.Null(await service.ClaimNext());
    }

    [Fact]
    public async Task Run_SendsEverything_AndRecordsTheTalliesOnTheRow()
    {
        // Arrange
        AddApplication();
        var service = NewRunService();
        await service.Queue(null, true);
        var id = (await service.ClaimNext())!.Value;

        // Act
        await service.Run(id);

        // Assert
        var row = context.HirehubSyncRun.AsNoTracking().Single();
        Assert.Equal(HirehubSyncStatusConstants.Completed, row.Status);
        Assert.NotNull(row.FinishedTimestamp);
        Assert.Null(row.Stage);
        var progress = System.Text.Json.JsonSerializer.Deserialize<HirehubRunProgress>(row.ResultJson!, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
        Assert.True(progress.Users.Finished);
        Assert.Equal(progress.Users.Planned, progress.Users.Created);
        Assert.True(progress.Users.InvitesSent > 0);
        Assert.Equal(1, progress.Applications.Created);
        Assert.Empty(progress.Failures);
    }

    [Fact]
    public async Task Run_SomeRecordsRefused_EndsCompletedWithErrors_AndListsThem()
    {
        // Arrange
        jobClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .ReturnsAsync((string _, BatchUpsertIntegrationJobsModel body) => BatchAnswer(body, _ => IntegrationBatchItemStatusConstants.Failed));
        var service = NewRunService();
        await service.Queue(null, true);
        var id = (await service.ClaimNext())!.Value;

        // Act
        await service.Run(id);

        // Assert
        var row = context.HirehubSyncRun.AsNoTracking().Single();
        Assert.Equal(HirehubSyncStatusConstants.CompletedWithErrors, row.Status);
        Assert.Contains("validation_failed", row.ResultJson);
    }

    [Fact]
    public async Task Run_BadToken_EndsAborted_WithTheReason()
    {
        // Arrange
        userClient.Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationUsersModel>()))
            .ThrowsAsync(Problem(403, "token_not_bound_to_client", "This token is not bound to a client."));
        var service = NewRunService();
        await service.Queue(null, true);
        var id = (await service.ClaimNext())!.Value;

        // Act
        await service.Run(id);

        // Assert
        var row = context.HirehubSyncRun.AsNoTracking().Single();
        Assert.Equal(HirehubSyncStatusConstants.Aborted, row.Status);
        Assert.False(string.IsNullOrWhiteSpace(row.Message));
        Assert.Empty(pushedJobs);
    }

    [Fact]
    public async Task Run_Crashes_EndsFailed_InsteadOfThrowing()
    {
        // Arrange
        var service = NewRunService();
        await service.Queue(null, true);
        var id = (await service.ClaimNext())!.Value;
        _connection.Setup(x => x.Load()).ThrowsAsync(new InvalidOperationException("database went away"));

        // Act
        await service.Run(id);

        // Assert
        var row = context.HirehubSyncRun.AsNoTracking().Single();
        Assert.Equal(HirehubSyncStatusConstants.Failed, row.Status);
        Assert.Contains("database went away", row.Message);
    }

    [Fact]
    public async Task RecoverInterrupted_MarksRunningRunsFailed_AndLeavesQueuedOnesAlone()
    {
        // Arrange
        var running = AddRun(HirehubSyncStatusConstants.Running);
        var queued = AddRun(HirehubSyncStatusConstants.Queued);

        // Act
        await NewRunService().RecoverInterrupted();

        // Assert
        Assert.Equal(HirehubSyncStatusConstants.Failed, context.HirehubSyncRun.AsNoTracking().Single(x => x.Id == running.Id).Status);
        Assert.Equal(HirehubSyncStatusConstants.Queued, context.HirehubSyncRun.AsNoTracking().Single(x => x.Id == queued.Id).Status);
    }

    /// <summary>
    /// A clean run that started decades ago (so every seeded row counts as changed since) and ended
    /// an hour ago: what automatic syncing needs to exist before it will do anything.
    /// </summary>
    private DbEntity.HirehubSyncRun AddCleanRun(DateTime? started = null, DateTime? finished = null)
        => AddRun(HirehubSyncStatusConstants.Completed, started ?? DateTime.UtcNow.AddYears(-30), finished ?? DateTime.UtcNow.AddHours(-1));

    [Fact]
    public async Task QueueScheduled_AfterACleanRunWithChanges_QueuesAnIncrementalRun_WithNoRequester()
    {
        // Arrange
        settings.AutoSyncIntervalMinutes = 15;
        var clean = AddCleanRun();

        // Act
        var run = await NewRunService().QueueScheduled();

        // Assert
        Assert.NotNull(run);
        Assert.Equal(HirehubSyncStatusConstants.Queued, run.Status);
        Assert.Null(run.RequestedByFacilityUserId);
        Assert.Equal(clean.StartedTimestamp, run.Since);
    }

    [Fact]
    public async Task QueueScheduled_SwitchedOff_DoesNothing()
    {
        // Arrange
        settings.AutoSyncIntervalMinutes = 0;
        AddCleanRun();

        // Act / Assert
        Assert.Null(await NewRunService().QueueScheduled());
        Assert.Single(context.HirehubSyncRun);
    }

    [Fact]
    public async Task QueueScheduled_NotConfigured_DoesNothing()
    {
        // Arrange
        settings.AutoSyncIntervalMinutes = 15;
        settings.Enabled = false;
        AddCleanRun();

        // Act / Assert
        Assert.Null(await NewRunService().QueueScheduled());
        Assert.Single(context.HirehubSyncRun);
    }

    [Fact]
    public async Task QueueScheduled_NoCleanRunYet_NeverStartsTheFirstSync()
    {
        // Arrange: nothing has run at all, then only a run that ended with errors.
        settings.AutoSyncIntervalMinutes = 15;
        var service = NewRunService();
        Assert.Null(await service.QueueScheduled());

        AddRun(HirehubSyncStatusConstants.CompletedWithErrors, DateTime.UtcNow.AddYears(-30), DateTime.UtcNow.AddHours(-1));

        // Act / Assert
        Assert.Null(await service.QueueScheduled());
        Assert.Single(context.HirehubSyncRun);
    }

    [Theory]
    [InlineData(HirehubSyncStatusConstants.Queued)]
    [InlineData(HirehubSyncStatusConstants.Running)]
    public async Task QueueScheduled_AnotherRunInProgress_DoesNothing(HirehubSyncStatusConstants busy)
    {
        // Arrange
        settings.AutoSyncIntervalMinutes = 15;
        AddCleanRun();
        AddRun(busy);

        // Act / Assert
        Assert.Null(await NewRunService().QueueScheduled());
        Assert.Equal(2, context.HirehubSyncRun.Count());
    }

    [Fact]
    public async Task QueueScheduled_LastRunEndedWithinTheInterval_Waits()
    {
        // Arrange
        settings.AutoSyncIntervalMinutes = 15;
        AddCleanRun(finished: DateTime.UtcNow.AddMinutes(-5));

        // Act / Assert
        Assert.Null(await NewRunService().QueueScheduled());
    }

    [Fact]
    public async Task QueueScheduled_NothingChangedSinceTheCleanRun_DoesNothing()
    {
        // Arrange: the clean run "started" tomorrow, so nothing in the database is newer than it.
        settings.AutoSyncIntervalMinutes = 15;
        AddCleanRun(started: DateTime.UtcNow.AddDays(1));

        // Act / Assert
        Assert.Null(await NewRunService().QueueScheduled());
        Assert.Single(context.HirehubSyncRun);
    }

    [Theory]
    [InlineData(HirehubSyncStatusConstants.Failed)]
    [InlineData(HirehubSyncStatusConstants.Aborted)]
    public async Task QueueScheduled_AfterAFailedRun_WaitsLongerThanTheInterval(HirehubSyncStatusConstants outcome)
    {
        // Arrange: a 15 minute interval, a clean run long ago, then a failure that ended 20 minutes ago.
        settings.AutoSyncIntervalMinutes = 15;
        AddCleanRun(finished: DateTime.UtcNow.AddDays(-1));
        var failed = AddRun(outcome, DateTime.UtcNow.AddMinutes(-21), DateTime.UtcNow.AddMinutes(-20));
        var service = NewRunService();

        // Act / Assert: too soon after the failure...
        Assert.Null(await service.QueueScheduled());

        // ...but fine once half an hour has passed.
        var row = context.HirehubSyncRun.First(x => x.Id == failed.Id);
        row.FinishedTimestamp = DateTime.UtcNow.AddMinutes(-31);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        Assert.NotNull(await service.QueueScheduled());
    }

    [Fact]
    public async Task Worker_QueueScheduled_QueuesOnce_AndNoMoreOftenThanTheCheckInterval()
    {
        // Arrange
        settings.AutoSyncIntervalMinutes = 15;
        AddCleanRun();
        var services = new ServiceCollection();
        services.AddSingleton<IHirehubSyncRunService>(NewRunService());
        using var provider = services.BuildServiceProvider();
        var worker = new HirehubSyncWorker(provider.GetRequiredService<IServiceScopeFactory>(), NullLoggerFactory.Instance);

        // Act
        var queued = await worker.QueueScheduled();
        var queuedAgain = await worker.QueueScheduled();

        // Assert
        Assert.True(queued);
        Assert.False(queuedAgain);
        Assert.Equal(1, context.HirehubSyncRun.Count(x => x.Status == HirehubSyncStatusConstants.Queued));
    }

    [Fact]
    public async Task Worker_RunNext_ClaimsAndRunsOneQueuedSync()
    {
        // Arrange
        var service = NewRunService();
        await service.Queue(null, true);
        var services = new ServiceCollection();
        services.AddSingleton<IHirehubSyncRunService>(service);
        using var provider = services.BuildServiceProvider();
        var worker = new HirehubSyncWorker(provider.GetRequiredService<IServiceScopeFactory>(), NullLoggerFactory.Instance);

        // Act
        var ran = await worker.RunNext();
        var ranAgain = await worker.RunNext();

        // Assert
        Assert.True(ran);
        Assert.False(ranAgain);
        Assert.Equal(HirehubSyncStatusConstants.Completed, context.HirehubSyncRun.AsNoTracking().Single().Status);
    }
}
