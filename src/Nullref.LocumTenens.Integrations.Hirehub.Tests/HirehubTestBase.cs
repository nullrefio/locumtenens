namespace Nullref.LocumTenens.Integrations.Hirehub.Tests;

/// <summary>
/// A fresh in-memory <see cref="DataContext"/> seeded by the real <see cref="MockDataSeeder"/>
/// (<c>smallTest</c>: every lookup, one facility, one clinician with no documents or license rows, six jobs, no applications) and a
/// faked HireHub client whose batch writes succeed unless a test says otherwise (the
/// Integration API has no single-item write).
/// </summary>
public abstract class HirehubTestBase : IDisposable
{
    protected readonly DataContext context;
    protected readonly HirehubSettings settings = new()
    {
        Enabled = true,
        ApiToken = "hh_test",
        BaseUrl = "https://hirehub.test",
        SiteBaseUrl = "https://www.locumtenens.test",
        Currency = "USD",
        SyncBatchSize = 2,
        SyncRequestsPerMinute = 0,
    };

    protected readonly Mock<IHireHubIntegrationClient> client = new();
    protected readonly Mock<IUserClient> userClient = new();
    protected readonly Mock<IJobClient> jobClient = new();
    protected readonly Mock<ICandidateClient> candidateClient = new();
    protected readonly Mock<IApplicationClient> applicationClient = new();

    /// <summary>Every user sent through <c>Users.UpsertBatchAsync</c>, flattened across requests.</summary>
    protected readonly List<BatchIntegrationUserItemModel> pushedUsers = [];

    /// <summary>External ids sent through <c>Users.DeactivateBatchAsync</c>.</summary>
    protected readonly List<string> deactivatedUsers = [];

    /// <summary>Every job sent through <c>Jobs.UpsertBatchAsync</c>, flattened across requests.</summary>
    protected readonly List<BatchIntegrationJobItemModel> pushedJobs = [];

    /// <summary>How many items each <c>Jobs.UpsertBatchAsync</c> request carried, in order.</summary>
    protected readonly List<int> jobBatchSizes = [];

    /// <summary>How many items each <c>Users.UpsertBatchAsync</c> request carried, in order.</summary>
    protected readonly List<int> userBatchSizes = [];

    protected readonly List<BatchIntegrationCandidateItemModel> pushedCandidates = [];

    /// <summary>How many items each <c>Candidates.UpsertBatchAsync</c> request carried, in order.</summary>
    protected readonly List<int> candidateBatchSizes = [];

    /// <summary>The (external id, file name) of every resume sent through <c>Candidates.UploadResumesAsync</c>.</summary>
    protected readonly List<(string ExternalId, string FileName)> uploadedResumes = [];

    /// <summary>The files of every <c>Candidates.UploadResumesAsync</c> request, flattened.</summary>
    protected readonly List<FileParameter> uploadedFiles = [];

    /// <summary>How many resumes each <c>Candidates.UploadResumesAsync</c> request carried, in order.</summary>
    protected readonly List<int> resumeBatchSizes = [];

    protected readonly List<BatchIntegrationApplicationItemModel> pushedApplications = [];

    /// <summary>How many items each <c>Applications.UpsertBatchAsync</c> request carried, in order.</summary>
    protected readonly List<int> applicationBatchSizes = [];

    /// <summary>Every item sent through <c>Applications.WithdrawBatchAsync</c>.</summary>
    protected readonly List<IntegrationApplicationWithdrawItemModel> withdrawnApplications = [];

    protected HirehubTestBase()
    {
        var options = new DbContextOptionsBuilder<DataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings =>
                warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        context = new DataContext(new ContextStartup("test-user"), options);
        context.Database.EnsureCreated();
        // smallTest seeds the first two specialties (demand weight 1 each) at 3 jobs per weight unit: six jobs.
        MockDataSeeder.Seed(context, false, 3, smallTest: true);

        // The seeder draws each job's publishing status at random (about one in eight is a draft,
        // paused, filled or closed). Make the board deterministic: six live, published postings.
        foreach (var job in context.Job.ToList())
        {
            job.Status = JobStatusConstants.Published;
            job.IsActive = true;
            job.IsDeleted = false;
        }

        context.SaveChanges();
        context.ChangeTracker.Clear();

        client.Setup(x => x.Users).Returns(userClient.Object);
        client.Setup(x => x.Jobs).Returns(jobClient.Object);
        client.Setup(x => x.Candidates).Returns(candidateClient.Object);
        client.Setup(x => x.Applications).Returns(applicationClient.Object);

        userClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationUsersModel>()))
            .Callback((string _, BatchUpsertIntegrationUsersModel body) =>
            {
                userBatchSizes.Add(body.Items.Count);
                pushedUsers.AddRange(body.Items);
            })
            .ReturnsAsync((string _, BatchUpsertIntegrationUsersModel body) => UserAnswer(body, _ => IntegrationBatchItemStatusConstants.Created));

        userClient
            .Setup(x => x.DeactivateBatchAsync(It.IsAny<string>(), It.IsAny<IntegrationUserActionBatchModel>()))
            .Callback((string _, IntegrationUserActionBatchModel body) => deactivatedUsers.AddRange(body.Items.Select(x => x.ExternalId)))
            .ReturnsAsync((string _, IntegrationUserActionBatchModel body) =>
                UserAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Updated));

        jobClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationJobsModel>()))
            .Callback((string _, BatchUpsertIntegrationJobsModel body) =>
            {
                jobBatchSizes.Add(body.Items.Count);
                pushedJobs.AddRange(body.Items);
            })
            .ReturnsAsync((string _, BatchUpsertIntegrationJobsModel body) => BatchAnswer(body, _ => IntegrationBatchItemStatusConstants.Created));

        candidateClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationCandidatesModel>()))
            .Callback((string _, BatchUpsertIntegrationCandidatesModel body) =>
            {
                candidateBatchSizes.Add(body.Items.Count);
                pushedCandidates.AddRange(body.Items);
            })
            .ReturnsAsync((string _, BatchUpsertIntegrationCandidatesModel body) => CandidateAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Created));

        // The resume helper (UploadResumesManyAsync) goes through the cancellable overload; fake both.
        candidateClient
            .Setup(x => x.UploadResumesAsync(It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), It.IsAny<IEnumerable<FileParameter>>()))
            .Returns((string _, IEnumerable<string> ids, IEnumerable<FileParameter> files) => UploadResumes(ids, files));
        candidateClient
            .Setup(x => x.UploadResumesAsync(It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), It.IsAny<IEnumerable<FileParameter>>(), It.IsAny<CancellationToken>()))
            .Returns((string _, IEnumerable<string> ids, IEnumerable<FileParameter> files, CancellationToken _) => UploadResumes(ids, files));

        applicationClient
            .Setup(x => x.UpsertBatchAsync(It.IsAny<string>(), It.IsAny<BatchUpsertIntegrationApplicationsModel>()))
            .Callback((string _, BatchUpsertIntegrationApplicationsModel body) =>
            {
                applicationBatchSizes.Add(body.Items.Count);
                pushedApplications.AddRange(body.Items);
            })
            .ReturnsAsync((string _, BatchUpsertIntegrationApplicationsModel body) =>
                ApplicationAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Created, IntegrationApplicationStatusConstants.InReview));

        applicationClient
            .Setup(x => x.WithdrawBatchAsync(It.IsAny<string>(), It.IsAny<IntegrationApplicationWithdrawBatchModel>()))
            .Callback((string _, IntegrationApplicationWithdrawBatchModel body) => withdrawnApplications.AddRange(body.Items))
            .ReturnsAsync((string _, IntegrationApplicationWithdrawBatchModel body) =>
                ApplicationAnswer(body.Items.Select(x => x.ExternalId), _ => IntegrationBatchItemStatusConstants.Updated, IntegrationApplicationStatusConstants.Withdrawn));
    }

    private Task<IntegrationCandidateBatchResultModel> UploadResumes(IEnumerable<string> ids, IEnumerable<FileParameter> files)
    {
        var externalIds = ids.ToList();
        var sent = files.ToList();
        resumeBatchSizes.Add(externalIds.Count);
        uploadedFiles.AddRange(sent);
        uploadedResumes.AddRange(externalIds.Zip(sent, (id, file) => (id, file.FileName)));
        return Task.FromResult(CandidateAnswer(externalIds, _ => IntegrationBatchItemStatusConstants.Updated));
    }

    protected HirehubUserService NewUserService() => new(NullLoggerFactory.Instance, context, settings, client.Object);

    protected HirehubJobService NewJobService() => new(NullLoggerFactory.Instance, context, settings, client.Object);

    protected HirehubClinicianService NewClinicianService() => new(NullLoggerFactory.Instance, context, settings, client.Object);

    protected HirehubApplicationService NewApplicationService()
        => new(NullLoggerFactory.Instance, context, settings, client.Object, NewJobService(), NewClinicianService());

    /// <summary>A seeded job with every lookup loaded, published unless <paramref name="status"/> says otherwise.</summary>
    protected DbEntity.Job LoadJob(int index = 0, JobStatusConstants status = JobStatusConstants.Published)
    {
        var id = context.Job.AsNoTracking().OrderBy(x => x.ReferenceId).Select(x => x.Id).ToList()[index];
        var tracked = context.Job.First(x => x.Id == id);
        tracked.Status = status;
        tracked.IsActive = true;
        tracked.IsDeleted = false;
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return context.Job.AsNoTracking().WithHirehubIncludes().First(x => x.Id == id);
    }

    protected DbEntity.Clinician LoadClinician()
        => context.Clinician.AsNoTracking().WithHirehubIncludes().First();

    protected DbEntity.JobApplication AddApplication(
        Guid? jobId = null,
        Guid? clinicianId = null,
        JobApplicationStatusConstants status = JobApplicationStatusConstants.New,
        bool isWithdrawn = false)
    {
        var application = new DbEntity.JobApplication
        {
            ClinicianId = clinicianId ?? context.Clinician.AsNoTracking().First().Id,
            JobId = jobId ?? LoadJob().Id,
            Text = "I would love this assignment.",
            Status = status,
            Source = ApplicationSourceConstants.Mobile,
            IsWithdrawn = isWithdrawn,
            WithdrawnTimestamp = isWithdrawn ? DateTime.UtcNow : null,
        };
        context.JobApplication.Add(application);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return application;
    }

    /// <summary>
    /// HireHub's answer to a job batch: one result per item, in order, with the status
    /// <paramref name="statusOf"/> picks (a failed one carries <paramref name="errorCode"/>).
    /// </summary>
    protected static IntegrationJobBatchResultModel BatchAnswer(
        BatchUpsertIntegrationJobsModel body,
        Func<BatchIntegrationJobItemModel, IntegrationBatchItemStatusConstants> statusOf,
        string errorCode = "validation_failed")
    {
        var items = body.Items.Select(item =>
        {
            var status = statusOf(item);
            var failed = status == IntegrationBatchItemStatusConstants.Failed;
            return new IntegrationJobBatchItemResultModel
            {
                ExternalId = item.ExternalId,
                Status = status,
                Job = failed ? null : new IntegrationJobModel { Id = Guid.NewGuid(), ExternalId = item.ExternalId },
                Error = failed ? Error(errorCode) : null,
            };
        }).ToList();

        return new IntegrationJobBatchResultModel
        {
            Items = new System.Collections.ObjectModel.Collection<IntegrationJobBatchItemResultModel>(items),
            Succeeded = items.Count(x => x.Status != IntegrationBatchItemStatusConstants.Failed),
            Failed = items.Count(x => x.Status == IntegrationBatchItemStatusConstants.Failed),
        };
    }

    protected static IntegrationUserBatchResultModel UserAnswer(
        BatchUpsertIntegrationUsersModel body,
        Func<BatchIntegrationUserItemModel, IntegrationBatchItemStatusConstants> statusOf,
        string errorCode = "validation_failed")
    {
        var byId = body.Items.ToDictionary(x => x.ExternalId);
        return UserAnswer(body.Items.Select(x => x.ExternalId), id => statusOf(byId[id]), errorCode);
    }

    /// <summary>HireHub's answer to a user batch (upsert or action): one result per external id, in order.</summary>
    protected static IntegrationUserBatchResultModel UserAnswer(
        IEnumerable<string> externalIds,
        Func<string, IntegrationBatchItemStatusConstants> statusOf,
        string errorCode = "validation_failed")
    {
        var items = externalIds.Select(id =>
        {
            var status = statusOf(id);
            var failed = status == IntegrationBatchItemStatusConstants.Failed;
            return new IntegrationUserBatchItemResultModel
            {
                ExternalId = id,
                Status = status,
                User = failed ? null : new IntegrationUserModel
                {
                    UserId = Guid.NewGuid(),
                    ExternalId = id,
                    Created = status == IntegrationBatchItemStatusConstants.Created,
                    Applied = status != IntegrationBatchItemStatusConstants.Ignored,
                    InviteSent = status == IntegrationBatchItemStatusConstants.Created,
                },
                Error = failed ? Error(errorCode) : null,
            };
        }).ToList();

        return new IntegrationUserBatchResultModel
        {
            Items = new System.Collections.ObjectModel.Collection<IntegrationUserBatchItemResultModel>(items),
            Succeeded = items.Count(x => x.Status != IntegrationBatchItemStatusConstants.Failed),
            Failed = items.Count(x => x.Status == IntegrationBatchItemStatusConstants.Failed),
        };
    }

    /// <summary>
    /// HireHub's answer to a candidate batch (upsert or resume upload): one result per external id, in order.
    /// <paramref name="hasResume"/> is what HireHub reports it holds for each.
    /// </summary>
    protected static IntegrationCandidateBatchResultModel CandidateAnswer(
        IEnumerable<string> externalIds,
        Func<string, IntegrationBatchItemStatusConstants> statusOf,
        bool hasResume = true,
        string errorCode = "validation_failed")
    {
        var items = externalIds.Select(id =>
        {
            var status = statusOf(id);
            var failed = status == IntegrationBatchItemStatusConstants.Failed;
            return new IntegrationCandidateBatchItemResultModel
            {
                ExternalId = id,
                Status = status,
                Candidate = failed ? null : new IntegrationCandidateModel
                {
                    CandidateId = Guid.NewGuid(),
                    ExternalId = id,
                    Created = status == IntegrationBatchItemStatusConstants.Created,
                    Applied = status != IntegrationBatchItemStatusConstants.Ignored,
                    HasResume = hasResume,
                },
                Error = failed ? Error(errorCode) : null,
            };
        }).ToList();

        return new IntegrationCandidateBatchResultModel
        {
            Items = new System.Collections.ObjectModel.Collection<IntegrationCandidateBatchItemResultModel>(items),
            Succeeded = items.Count(x => x.Status != IntegrationBatchItemStatusConstants.Failed),
            Failed = items.Count(x => x.Status == IntegrationBatchItemStatusConstants.Failed),
        };
    }

    /// <summary>
    /// HireHub's answer to an application batch (upsert or withdraw): one result per external id, in
    /// order, with the application in <paramref name="applicationStatus"/>.
    /// </summary>
    protected static IntegrationApplicationBatchResultModel ApplicationAnswer(
        IEnumerable<string> externalIds,
        Func<string, IntegrationBatchItemStatusConstants> statusOf,
        IntegrationApplicationStatusConstants applicationStatus = IntegrationApplicationStatusConstants.InReview,
        string errorCode = "validation_failed")
    {
        var items = externalIds.Select(id =>
        {
            var status = statusOf(id);
            var failed = status == IntegrationBatchItemStatusConstants.Failed;
            return new IntegrationApplicationBatchItemResultModel
            {
                ExternalId = id,
                Status = status,
                Application = failed ? null : new IntegrationApplicationModel
                {
                    Id = Guid.NewGuid(),
                    ExternalId = id,
                    Created = status == IntegrationBatchItemStatusConstants.Created,
                    Status = applicationStatus,
                },
                Error = failed ? Error(errorCode) : null,
            };
        }).ToList();

        return new IntegrationApplicationBatchResultModel
        {
            Items = new System.Collections.ObjectModel.Collection<IntegrationApplicationBatchItemResultModel>(items),
            Succeeded = items.Count(x => x.Status != IntegrationBatchItemStatusConstants.Failed),
            Failed = items.Count(x => x.Status == IntegrationBatchItemStatusConstants.Failed),
        };
    }

    private static IntegrationBatchErrorModel Error(string code) => new() { Code = code, Status = 422, Message = "nope" };

    protected static ApiException<IntegrationProblem> Problem(int status, string code, string detail = "nope")
        => new("problem", status, string.Empty, new Dictionary<string, IEnumerable<string>>(),
            new IntegrationProblem { Status = status, Code = code, Detail = detail }, null!);

    public void Dispose()
    {
        context.Dispose();
        GC.SuppressFinalize(this);
    }
}
