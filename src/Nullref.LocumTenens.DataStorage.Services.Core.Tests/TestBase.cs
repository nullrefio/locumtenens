using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests;

/// <summary>
/// Base class for every Services.Core test: a fresh in-memory <see cref="DataContext"/> per test,
/// with the real taxonomy from <see cref="MockDataSeeder.SeedMinimal"/> plus one facility, one
/// facility user, one clinician and ten jobs for that facility — enough for every test to start
/// from without paying for the full demo-scale catalog.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the real taxonomy.</b> Nearly every query in this layer joins three or four taxonomy
/// tables and then sorts or facets the result, so <see cref="MockDataSeeder.SeedMinimal"/> seeds
/// the real 34 disciplines, 257 specialties and 59 states rather than a hand-built subset. It does
/// not seed any facilities, clinicians, jobs or activity — those are cheap enough to build inline
/// below, and unlike the taxonomy they are exactly what varies from one test to the next.
/// </para>
/// <para>
/// <b>Why only one of everything.</b> A test that needs a second facility, another clinician, more
/// jobs, an application, a saved job or a conversation should build it itself with the helpers
/// below (<see cref="AddFacility"/>, <see cref="AddFacilityUser"/>, <see cref="AddClinician"/>,
/// <see cref="AddJob"/>, <see cref="AddApplication"/>, <see cref="AddSavedJob"/>) rather than
/// relying on a large random dataset seeded up front for every test whether it needs it or not.
/// </para>
/// <para>
/// <b>Signing in.</b> The services never take a caller id as an argument; they read
/// <c>IUserContextService.UserId</c>, which <c>UserContextMiddleware</c> populates from the bearer
/// token in a real request. <see cref="SignInAs"/> is the test-side equivalent, and
/// <see cref="SignOut"/> leaves the context anonymous.
/// </para>
/// </remarks>
public abstract class TestBase : IDisposable
{
    protected readonly ITestOutputHelper _outputHelper;
    protected readonly DataContext context;
    protected readonly IServiceConfiguration serviceConfiguration;

    /// <summary>
    /// The caller context the services under test share. Set it with <see cref="SignInAs"/>.
    /// </summary>
    protected readonly UserContextModel userContext = new();

    /// <summary>
    /// The services' clock. The real <see cref="DateService"/>; a test that needs a fixed "now"
    /// replaces <see cref="DateService.Function"/>.
    /// </summary>
    protected readonly DateService dateService = new();

    protected readonly IDisciplineResolver disciplineResolver;
    protected readonly ISpecialtyResolver specialtyResolver;
    protected readonly IStateResolver stateResolver;
    protected readonly IRegionResolver regionResolver;
    protected readonly IJobTypeResolver jobTypeResolver;

    /// <summary>The one facility the fixture starts with.</summary>
    protected readonly DbEntity.Facility Facility;

    /// <summary>The one facility user the fixture starts with, belonging to <see cref="Facility"/>.</summary>
    protected readonly DbEntity.FacilityUser FacilityUser;

    /// <summary>The one clinician the fixture starts with.</summary>
    protected readonly DbEntity.Clinician Clinician;

    /// <summary>The ten jobs the fixture starts with, all belonging to <see cref="Facility"/>.</summary>
    protected readonly List<DbEntity.Job> Jobs;

    private int _sequence;
    private bool _disposed;

    protected TestBase(ITestOutputHelper outputHelper)
    {
        _outputHelper = outputHelper;

        var options = new DbContextOptionsBuilder<DataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .EnableSensitiveDataLogging()
            .ConfigureWarnings(warnings =>
                warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        context = new DataContext(new ContextStartup("test-user"), options);
        context.Database.EnsureCreated();

        MockDataSeeder.SeedMinimal(context);

        disciplineResolver = new DisciplineResolver(context);
        specialtyResolver = new SpecialtyResolver(context);
        stateResolver = new StateResolver(context);
        regionResolver = new RegionResolver(context);
        jobTypeResolver = new JobTypeResolver(context);

        serviceConfiguration = new ServiceConfiguration(
            context,
            NullLoggerFactory.Instance,
            userContext,
            new NoCacheProvider(),
            dateService,
            disciplineResolver,
            specialtyResolver,
            stateResolver,
            regionResolver,
            jobTypeResolver);

        Facility = AddFacility();
        FacilityUser = AddFacilityUser(Facility.Id);
        Clinician = AddClinician();
        Jobs = Enumerable.Range(0, 10).Select(_ => AddJob(Facility.Id)).ToList();

        // Building the fixture tracks every row it creates. Leaving them tracked would let a test
        // read a stale in-memory graph instead of what the query actually returns, which is the
        // single most misleading way for an EF test to pass.
        context.ChangeTracker.Clear();
    }

    /// <summary>
    /// Creates the service under test, passing <see cref="serviceConfiguration"/> as the first
    /// constructor argument (which every <c>ServiceBase</c>-derived service takes) followed by any
    /// further dependencies that service's constructor needs.
    /// </summary>
    protected T GetService<T>(params object[] ctorArgs) where T : ServiceBase
        => (T)Activator.CreateInstance(typeof(T), new object[] { serviceConfiguration }.Concat(ctorArgs).ToArray())!;

    /// <summary>
    /// Token minting, for the two services that issue one on register/login.
    /// </summary>
    /// <remarks>
    /// The real <see cref="TokenService"/> rather than a mock. A mock would prove the call
    /// happened; the real one proves the token it returns actually parses and carries the role
    /// claim the API's <c>[Authorize(Roles = ...)]</c> filters read.
    /// </remarks>
    protected ITokenService tokenService { get; } = new TokenService(new JwtSettings
    {
        Issuer = "locumtenens-tests",
        Audience = "locumtenens-tests",
        // Test-only key, never a deployed one. HMAC-SHA256 needs at least 256 bits of key
        // material or the handler throws before it signs anything.
        SigningKey = "locumtenens-unit-test-signing-key-not-a-secret-0123456789",
        ExpirationDays = 1,
    });

    /// <summary>
    /// Says who the services under test should think is calling — the unit-test equivalent of a
    /// request arriving with that account's bearer token.
    /// </summary>
    protected void SignInAs(Guid userId) => userContext.UserId = userId;

    /// <summary>Leaves the context anonymous, as an unauthenticated request would.</summary>
    protected void SignOut() => userContext.UserId = Guid.Empty;

    // ------------------------------------------------------------------------------- fixture growth

    /// <summary>
    /// Adds one more facility beyond the fixture's default <see cref="Facility"/> — the setup for
    /// every "does this belong to some *other* facility" ownership test.
    /// </summary>
    protected DbEntity.Facility AddFacility(string? name = null)
    {
        var n = ++_sequence;
        name ??= $"Test Facility {n}";
        var state = context.State.OrderBy(x => x.Name).First(x => x.IsJobLocation);

        var facility = new DbEntity.Facility
        {
            Name = name,
            Slug = SeoSlug.From(name) + "-" + n,
            City = "Testville",
            StateId = state.Id,
            Setting = "Community Hospital",
            IsActive = true,
        };

        context.Facility.Add(facility);
        context.SaveChanges();
        return facility;
    }

    /// <summary>Adds a facility user (with a messaging <see cref="DbEntity.Party"/>) to the given facility.</summary>
    protected DbEntity.FacilityUser AddFacilityUser(Guid facilityId, string? email = null)
    {
        var n = ++_sequence;
        email ??= $"facility-user-{n}@test.com";

        var user = new DbEntity.FacilityUser
        {
            FirstName = "Test",
            LastName = $"FacilityUser{n}",
            Email = email,
            PasswordHash = PasswordHasher.Hash("test"),
            FacilityId = facilityId,
            JobTitle = "Recruiter",
            IsActive = true,
        };

        context.FacilityUser.Add(user);
        context.Party.Add(new DbEntity.Party { FacilityUserId = user.Id });
        context.SaveChanges();
        return user;
    }

    /// <summary>Adds a clinician beyond the fixture's default <see cref="Clinician"/>.</summary>
    protected DbEntity.Clinician AddClinician(string? email = null)
    {
        var n = ++_sequence;
        email ??= $"clinician-{n}@test.com";
        var specialty = context.Specialty.OrderBy(x => x.Name).First();
        var state = context.State.OrderBy(x => x.Name).First(x => x.IsJobLocation);

        var clinician = new DbEntity.Clinician
        {
            FirstName = "Test",
            LastName = $"Clinician{n}",
            Slug = SeoSlug.From($"Test Clinician{n}") + "-" + n,
            Email = email,
            PasswordHash = PasswordHasher.Hash("test"),
            City = "Testville",
            StateId = state.Id,
            DisciplineId = specialty.DisciplineId,
            SpecialtyId = specialty.Id,
            YearsExperience = 5,
            IsOpenToWork = true,
            IsActive = true,
        };

        context.Clinician.Add(clinician);
        context.SaveChanges();
        return clinician;
    }

    /// <summary>Adds an active, undeleted job to the given facility, with sensible defaults for every required field.</summary>
    protected DbEntity.Job AddJob(
        Guid facilityId,
        string? title = null,
        Guid? specialtyId = null,
        Guid? disciplineId = null,
        bool isActive = true,
        bool isDeleted = false,
        bool isFeatured = false,
        bool isTelehealth = false)
    {
        var n = ++_sequence;
        var specialty = specialtyId is { } sid
            ? context.Specialty.First(x => x.Id == sid)
            : context.Specialty.OrderBy(x => x.Name).First();
        var state = context.State.OrderBy(x => x.Name).First(x => x.IsJobLocation);
        var jobType = context.JobType.OrderBy(x => x.SortOrder).First();

        var job = new DbEntity.Job
        {
            ReferenceId = JobReferenceIdGenerator.Generate(),
            Title = title ?? $"Test Job {n}",
            Summary = $"Test job {n} summary",
            DisciplineId = disciplineId ?? specialty.DisciplineId,
            SpecialtyId = specialty.Id,
            JobTypeId = jobType.Id,
            StateId = state.Id,
            City = "Testville",
            FacilityId = facilityId,
            Setting = "Community Hospital",
            StartDate = DateTime.UtcNow.AddDays(30),
            DurationWeeks = 13,
            CompUnit = CompUnitConstants.Hour,
            CompValue = 150,
            IsTelehealth = isTelehealth,
            IsBoardCertificationRequired = true,
            PostedDate = DateTime.UtcNow,
            IsFeatured = isFeatured,
            IsHot = false,
            IsActive = isActive,
            // Published, so the public reads see it — a Draft (the enum's zero value) is visible
            // only to its own facility.
            Status = JobStatusConstants.Published,
            IsDeleted = isDeleted,
        };

        context.Job.Add(job);
        context.SaveChanges();
        return job;
    }

    /// <summary>Adds a clinician's application to a job, with sensible defaults for every required field.</summary>
    protected DbEntity.JobApplication AddApplication(
        Guid clinicianId,
        Guid jobId,
        JobApplicationStatusConstants status = JobApplicationStatusConstants.New,
        bool isWithdrawn = false,
        bool isArchived = false,
        string? text = null)
    {
        var application = new DbEntity.JobApplication
        {
            ClinicianId = clinicianId,
            JobId = jobId,
            Text = text ?? "I would like to apply for this position.",
            Status = status,
            ViewedTimestamp = status != JobApplicationStatusConstants.New ? DateTime.UtcNow : null,
            StatusChangedTimestamp = status != JobApplicationStatusConstants.New ? DateTime.UtcNow : null,
            IsWithdrawn = isWithdrawn,
            WithdrawnTimestamp = isWithdrawn ? DateTime.UtcNow : null,
            IsArchived = isArchived,
            ArchivedTimestamp = isArchived ? DateTime.UtcNow : null,
        };

        context.JobApplication.Add(application);
        context.SaveChanges();
        return application;
    }

    /// <summary>Adds a saved-job row for a clinician.</summary>
    protected DbEntity.SavedJob AddSavedJob(Guid clinicianId, Guid jobId)
    {
        var savedJob = new DbEntity.SavedJob { ClinicianId = clinicianId, JobId = jobId };
        context.SavedJob.Add(savedJob);
        context.SaveChanges();
        return savedJob;
    }

    /// <summary>Adds a stored document for a clinician — a resume by default, and current by default.</summary>
    protected DbEntity.ClinicianDocument AddClinicianDocument(
        Guid clinicianId,
        byte[]? content = null,
        string fileName = "resume.pdf",
        string contentType = "application/pdf",
        DocumentTypeConstants documentType = DocumentTypeConstants.Resume,
        bool isCurrent = true)
    {
        var document = new DbEntity.ClinicianDocument
        {
            ClinicianId = clinicianId,
            DocumentType = documentType,
            FileName = fileName,
            FileExtension = Path.GetExtension(fileName),
            ContentType = contentType,
            Content = content ?? [1, 2, 3, 4],
            ByteCount = (content ?? [1, 2, 3, 4]).LongLength,
            ContentHash = "test-hash",
            IsCurrent = isCurrent,
        };

        context.ClinicianDocument.Add(document);
        context.SaveChanges();
        return document;
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed) return;
        if (disposing)
        {
            context.Database.EnsureDeleted();
            context.Dispose();
        }
        _disposed = true;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
}
