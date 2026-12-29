using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.Job.Services;

/// <summary>
/// Job search, the job detail lookup, and the facility-side writes.
/// </summary>
/// <remarks>
/// Search carries the whole public site: every SEO landing page is this one method with a filter
/// pre-applied. The tests below therefore lean on the filters rather than on result counts — the
/// fixture catalog is small and built per test, so an exact count would be asserting arithmetic
/// this class set up rather than the query's correctness.
/// </remarks>
public class JobServiceTests : TestBase
{
    private readonly JobService _sut;

    public JobServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<JobService>(new FakeLocationLookupService());
    }

    // ------------------------------------------------------------------------------------ search

    [Fact]
    public async Task Get_ReturnsFirstPage_OfActiveJobs()
    {
        var result = await _sut.Get(new JobListQueryModel());

        Assert.NotNull(result?.Items);
        Assert.NotEmpty(result.Items);
        Assert.Equal(1, result.PageNumber);
        Assert.Equal(context.Job.Count(x => x.IsActive && !x.IsDeleted), result.TotalItems);
    }

    [Fact]
    public async Task Get_ExcludesDeletedJobs()
    {
        var job = Jobs[0];
        var before = (await _sut.Get(new JobListQueryModel())).TotalItems;

        var tracked = context.Job.Find(job.Id)!;
        tracked.IsDeleted = true;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var after = await _sut.Get(new JobListQueryModel());

        Assert.Equal(before - 1, after.TotalItems);
        Assert.DoesNotContain(after.Items, x => x.JobId == job.Id);
    }

    [Fact]
    public async Task Get_FiltersBySpecialty()
    {
        var job = Jobs[0];
        var specialty = context.Specialty.AsNoTracking().First(x => x.Id == job.SpecialtyId);

        var result = await _sut.Get(new JobListQueryModel { SpecialtyFilter = [job.SpecialtyId], PageSize = 100 });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x => Assert.Equal(specialty.Name, x.Specialty));
    }

    /// <summary>
    /// Discipline is an independent axis here, not a roll-up of specialty — the schema's one real
    /// departure from the sister platform model. A Family Practice posting can be a Physician
    /// job or an NP job, and filtering on the credential has to return only the latter.
    /// </summary>
    [Fact]
    public async Task Get_FiltersByDiscipline_IndependentlyOfSpecialty()
    {
        var job = Jobs[0];

        var result = await _sut.Get(new JobListQueryModel { DisciplineFilter = [job.DisciplineId], PageSize = 200 });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x => Assert.Equal(job.DisciplineId, x.DisciplineId));
    }

    [Fact]
    public async Task Get_FiltersBySpecialtyAndDisciplineTogether()
    {
        var job = Jobs[0];

        var result = await _sut.Get(new JobListQueryModel
        {
            SpecialtyFilter = [job.SpecialtyId],
            DisciplineFilter = [job.DisciplineId],
            PageSize = 200,
        });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x =>
        {
            Assert.Equal(job.SpecialtyId, x.SpecialtyId);
            Assert.Equal(job.DisciplineId, x.DisciplineId);
        });
    }

    [Fact]
    public async Task Get_FiltersByState()
    {
        var job = Jobs[0];
        var state = context.State.AsNoTracking().First(x => x.Id == job.StateId);

        var result = await _sut.Get(new JobListQueryModel { StateFilter = [job.StateId], PageSize = 200 });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x => Assert.Equal(state.Abbr, x.StateAbbr));
    }

    [Fact]
    public async Task Get_FiltersByRegion_AcrossItsStates()
    {
        var region = context.Region.AsNoTracking().First(x => x.Id == context.State.First(s => s.Id == Jobs[0].StateId).RegionId);
        var stateIds = context.State.AsNoTracking().Where(x => x.RegionId == region.Id).Select(x => x.Id).ToHashSet();

        var result = await _sut.Get(new JobListQueryModel { RegionFilter = [region.Id], PageSize = 500 });

        Assert.All(result.Items, x => Assert.Contains(x.StateId, stateIds));
    }

    [Fact(Skip = "Collate does not work in tests")]
    public async Task Get_FiltersByCity_CaseInsensitively()
    {
        var city = Jobs[0].City!;

        var result = await _sut.Get(new JobListQueryModel { City = city.ToUpperInvariant(), PageSize = 200 });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x => Assert.Equal(city, x.City, ignoreCase: true));
    }

    [Fact]
    public async Task Get_FiltersByTelehealth()
    {
        AddJob(Facility.Id, isTelehealth: true);

        var result = await _sut.Get(new JobListQueryModel { IsTelehealth = true, PageSize = 500 });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x => Assert.True(x.IsTelehealth));
    }

    [Fact]
    public async Task Get_FiltersByFeatured()
    {
        AddJob(Facility.Id, isFeatured: true);

        var result = await _sut.Get(new JobListQueryModel { IsFeatured = true, PageSize = 500 });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x => Assert.True(x.Featured));
    }

    /// <summary>
    /// An hourly rate and an annual salary are not comparable on one scale, so a pay range without
    /// a unit is rejected rather than silently mixing the two. This is the check that stops a
    /// "$150+" filter from returning every permanent job in the catalog.
    /// </summary>
    [Fact]
    public async Task Get_RejectsAPayRangeWithNoUnit()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.Get(new JobListQueryModel { CompValueMin = 150 }));
    }

    [Fact]
    public async Task Get_RejectsAnInvertedPayRange()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.Get(new JobListQueryModel
            {
                CompUnitFilter = CompUnitConstants.Hour,
                CompValueMin = 400,
                CompValueMax = 100,
            }));
    }

    [Fact]
    public async Task Get_FiltersByPayRange_WithinTheGivenUnit()
    {
        var result = await _sut.Get(new JobListQueryModel
        {
            CompUnitFilter = CompUnitConstants.Hour,
            CompValueMin = 100,
            PageSize = 200,
        });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x =>
        {
            Assert.Equal(CompUnitConstants.Hour, x.CompUnit);
            Assert.True(x.CompValue >= 100 || x.CompValueMax >= 100);
        });
    }

    [Fact]
    public async Task Get_PagesWithoutOverlapping()
    {
        // The base fixture ships 10 jobs; add one more so a page of 10 is not the whole catalog.
        AddJob(Facility.Id);

        var first = await _sut.Get(new JobListQueryModel { PageNumber = 1, PageSize = 10 });
        var second = await _sut.Get(new JobListQueryModel { PageNumber = 2, PageSize = 10 });

        Assert.Equal(10, first.Items.Count);
        Assert.NotEmpty(second.Items);
        Assert.Empty(first.Items.Select(x => x.JobId).Intersect(second.Items.Select(x => x.JobId)));
    }

    // ------------------------------------------------------------------------------------ detail

    [Fact]
    public async Task GetByReferenceId_ResolvesTheJob()
    {
        var job = Jobs[0];

        var result = await _sut.GetByReferenceId(job.ReferenceId);

        Assert.Equal(job.Id, result.JobId);
        Assert.Equal(job.ReferenceId, result.ReferenceId);
    }

    [Fact]
    public async Task GetByReferenceId_ThrowsForAnUnknownReference()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetByReferenceId("9999999"));
    }

    [Fact]
    public async Task GetJob_ThrowsForAnUnknownId()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Get(Guid.NewGuid()));
    }

    /// <summary>
    /// Related jobs are the "keep looking" rail on the detail page. Showing the job you are
    /// already reading would waste the best slot on it.
    /// </summary>
    [Fact]
    public async Task GetRelated_ExcludesTheJobItself()
    {
        var job = Jobs[0];

        var result = await _sut.GetRelated(job.Id, 6);

        Assert.DoesNotContain(result.Items, x => x.JobId == job.Id);
        Assert.True(result.Items.Count <= 6);
    }

    [Fact]
    public async Task GetFeatured_RespectsTheTake()
    {
        for (var i = 0; i < 6; i++)
            AddJob(Facility.Id, isFeatured: true);

        var result = await _sut.GetFeatured(4);

        Assert.True(result.Items.Count <= 4);
    }

    // ------------------------------------------------------------------------------------ facets

    /// <summary>
    /// Facets drive the sidebar counts and the nav dropdowns. Every taxonomy row appears, with a
    /// zero where nothing is open — the website is what decides to hide the zeroes, because the
    /// directory pages want to show them.
    /// </summary>
    [Fact]
    public async Task GetFacets_CoversTheWholeTaxonomy_AndSumsToTheCatalog()
    {
        var facets = await _sut.GetFacets();

        Assert.Equal(context.Specialty.Count(), facets.Specialties.Count);
        Assert.Equal(context.Discipline.Count(), facets.Disciplines.Count);
        Assert.Equal(context.State.Count(), facets.States.Count);

        var activeJobs = context.Job.Count(x => x.IsActive && !x.IsDeleted);
        Assert.Equal(activeJobs, facets.TotalJobs);
        Assert.Equal(activeJobs, facets.Specialties.Sum(x => x.Count));
        Assert.Equal(activeJobs, facets.Disciplines.Sum(x => x.Count));
        Assert.Equal(activeJobs, facets.States.Sum(x => x.Count));
    }

    [Fact]
    public async Task GetFacets_OrdersByCountDescending()
    {
        var facets = await _sut.GetFacets();

        var counts = facets.Specialties.Select(x => x.Count).ToList();
        Assert.Equal(counts.OrderByDescending(x => x).ToList(), counts);
    }

    // ------------------------------------------------------------------------------------ writes

    [Fact]
    public async Task Create_PostsToTheCallersOwnFacility_AndMintsAReferenceId()
    {
        SignInAs(FacilityUser.Id);

        var result = await _sut.Create(NewJob());

        var saved = context.Job.AsNoTracking().Single(x => x.Id == result.JobId);
        Assert.Equal(FacilityUser.FacilityId, saved.FacilityId);
        Assert.False(string.IsNullOrWhiteSpace(saved.ReferenceId));
        Assert.True(saved.IsActive);
    }

    [Fact]
    public async Task Create_SetsTheCounty_FromTheZip()
    {
        SignInAs(FacilityUser.Id);
        var model = NewJob();
        model.Zip = "78701";

        var result = await _sut.Create(model);

        Assert.Equal("48453", context.Job.AsNoTracking().Single(x => x.Id == result.JobId).CountyFips);
    }

    [Fact]
    public async Task Create_LeavesTheCountyEmpty_WhenTheZipIsUnknown()
    {
        SignInAs(FacilityUser.Id);
        var model = NewJob();
        model.Zip = "00000";

        var result = await _sut.Create(model);

        Assert.Null(context.Job.AsNoTracking().Single(x => x.Id == result.JobId).CountyFips);
    }

    [Fact]
    public async Task Create_IsRefusedForAnAnonymousCaller()
    {
        SignOut();

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(NewJob()));
    }

    [Fact]
    public async Task Update_IsRefusedOnAnotherFacilitysJob()
    {
        SignInAs(FacilityUser.Id);
        var foreignFacility = AddFacility();
        var foreign = AddJob(foreignFacility.Id);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.Update(foreign.Id, new UpdateJobModel
            {
                Title = "Rewritten by the wrong facility",
                DisciplineId = foreign.DisciplineId,
                SpecialtyId = foreign.SpecialtyId,
                JobTypeId = foreign.JobTypeId,
                StateId = foreign.StateId,
                StartDate = LocalDate.FromDateTime(foreign.StartDate),
                DurationWeeks = foreign.DurationWeeks,
                CompUnit = foreign.CompUnit,
                CompValue = foreign.CompValue,
            }));
    }

    [Fact]
    public async Task Delete_IsRefusedOnAnotherFacilitysJob()
    {
        SignInAs(FacilityUser.Id);
        var foreignFacility = AddFacility();
        var foreign = AddJob(foreignFacility.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Delete(foreign.Id));

        Assert.False(context.Job.AsNoTracking().Single(x => x.Id == foreign.Id).IsDeleted);
    }

    /// <summary>
    /// Deleting a posting is a soft delete. Applications and message threads reference it, and a
    /// clinician who applied last week should still be able to read what they applied to.
    /// </summary>
    [Fact]
    public async Task Delete_SoftDeletesAndDropsTheJobOutOfSearch()
    {
        SignInAs(FacilityUser.Id);
        var job = Jobs[0];

        await _sut.Delete(job.Id);

        var row = context.Job.AsNoTracking().Single(x => x.Id == job.Id);
        Assert.True(row.IsDeleted);

        var search = await _sut.Get(new JobListQueryModel { PageSize = 1000 });
        Assert.DoesNotContain(search.Items, x => x.JobId == job.Id);
    }

    /// <summary>
    /// The facility list is scoped from the token, so a client that passes someone else's facility
    /// in the query string can only ever narrow its own results to nothing — never widen them.
    /// </summary>
    [Fact]
    public async Task GetMine_IgnoresAClientSuppliedFacilityFilter()
    {
        SignInAs(FacilityUser.Id);
        var foreignFacility = AddFacility();
        var foreign = AddJob(foreignFacility.Id);

        var result = await _sut.GetMine(new JobListQueryModel
        {
            FacilityFilter = [foreign.FacilityId],
            PageSize = 500,
        });

        Assert.DoesNotContain(result.Items, x => x.FacilityId != FacilityUser.FacilityId);
    }

    [Fact]
    public async Task GetMine_ReturnsOnlyTheCallersOwnPostings()
    {
        SignInAs(FacilityUser.Id);

        var result = await _sut.GetMine(new JobListQueryModel { PageSize = 500 });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x => Assert.Equal(FacilityUser.FacilityId, x.FacilityId));
    }

    private CreateJobModel NewJob()
    {
        var specialty = context.Specialty.AsNoTracking().OrderBy(x => x.Name).First();
        var state = context.State.AsNoTracking().OrderBy(x => x.Name).First(x => x.IsJobLocation);
        var jobType = context.JobType.AsNoTracking().OrderBy(x => x.SortOrder).First();

        return new CreateJobModel
        {
            Title = "Test posting",
            DisciplineId = specialty.DisciplineId,
            SpecialtyId = specialty.Id,
            JobTypeId = jobType.Id,
            StateId = state.Id,
            City = "Testville",
            StartDate = LocalDate.FromDateTime(DateTime.UtcNow.AddDays(30)),
            DurationWeeks = 13,
            CompUnit = CompUnitConstants.Hour,
            CompValue = 200,
            CompValueMax = 250,
        };
    }
}
