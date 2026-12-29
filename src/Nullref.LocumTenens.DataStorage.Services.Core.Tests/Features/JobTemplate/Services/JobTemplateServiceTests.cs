using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.JobTemplate.Services;

/// <summary>
/// Reusable posting skeletons, and turning one into a real posting.
/// </summary>
/// <remarks>
/// A template is deliberately not a <c>Job</c> in a "template" status: creating a posting from one
/// goes through <see cref="JobService.Create"/> like any other, so it gets the same validation and
/// the same geocoding. These tests hold the template side of that — ownership, the seat rules, soft
/// deletion, and which of the request's values win over the template's.
/// </remarks>
public class JobTemplateServiceTests : TestBase
{
    private readonly FakeLocationLookupService _locations = new();
    private readonly JobTemplateService _sut;

    public JobTemplateServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<JobTemplateService>(GetService<JobService>(_locations));
    }

    // ------------------------------------------------------------------------------------ writes

    [Fact]
    public async Task Create_SavesTheTemplateOnTheCallersFacility()
    {
        SignInAs(FacilityUser.Id);

        var result = await _sut.Create(NewTemplate());

        Assert.Equal(Facility.Id, result.FacilityId);
        Assert.Equal("Nights CRNA", result.Name);
        Assert.Equal(0, result.UseCount);
    }

    [Fact]
    public async Task Create_RefusesARateRangeUpsideDown_OrWithNoBottom()
    {
        SignInAs(FacilityUser.Id);

        var upsideDown = NewTemplate();
        upsideDown.CompValue = 200;
        upsideDown.CompValueMax = 150;
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(upsideDown));

        var noBottom = NewTemplate();
        noBottom.CompValue = null;
        noBottom.CompValueMax = 150;
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(noBottom));
    }

    [Fact]
    public async Task Create_RefusesAViewerSeat_AndADeactivatedSeat()
    {
        SignInAs(AddSeat(FacilityUserRoleConstants.Viewer).Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(NewTemplate()));

        SignInAs(AddSeat(FacilityUserRoleConstants.Admin, isActive: false).Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(NewTemplate()));
    }

    [Fact]
    public async Task Update_RewritesTheTemplate()
    {
        SignInAs(FacilityUser.Id);
        var created = await _sut.Create(NewTemplate());

        var result = await _sut.Update(created.JobTemplateId, new UpdateJobTemplateModel
        {
            Name = "Days CRNA",
            Title = created.Title,
            DisciplineId = created.DisciplineId,
            SpecialtyId = created.SpecialtyId,
            JobTypeId = context.JobType.AsNoTracking().OrderBy(x => x.SortOrder).First().Id,
            CompUnit = CompUnitConstants.Hour,
            CompValue = 250,
        });

        Assert.Equal("Days CRNA", result.Name);
    }

    [Fact]
    public async Task Delete_IsSoft_AndHidesTheTemplateFromEveryRead()
    {
        SignInAs(FacilityUser.Id);
        var created = await _sut.Create(NewTemplate());

        await _sut.Delete(created.JobTemplateId);
        context.ChangeTracker.Clear();

        Assert.True(context.JobTemplate.AsNoTracking().Single(x => x.Id == created.JobTemplateId).IsDeleted);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetTemplate(created.JobTemplateId));
        var list = await _sut.Get(new JobTemplateListQueryModel { PageSize = 100 });
        Assert.DoesNotContain(list.Items, x => x.JobTemplateId == created.JobTemplateId);
    }

    // ------------------------------------------------------------------------------------- reads

    [Fact]
    public async Task Get_ListsOnlyTheCallersFacilitysTemplates()
    {
        SignInAs(FacilityUser.Id);
        var own = await _sut.Create(NewTemplate());

        var foreignFacility = AddFacility();
        SignInAs(AddFacilityUser(foreignFacility.Id).Id);
        var foreign = await _sut.Create(NewTemplate());

        SignInAs(FacilityUser.Id);
        var result = await _sut.Get(new JobTemplateListQueryModel { PageSize = 100 });

        Assert.Contains(result.Items, x => x.JobTemplateId == own.JobTemplateId);
        Assert.DoesNotContain(result.Items, x => x.JobTemplateId == foreign.JobTemplateId);
    }

    /// <summary>Unknown is a 404, somebody else's is a 403.</summary>
    [Fact]
    public async Task GetTemplate_AnotherFacilitysTemplate_IsForbidden_AnUnknownOne_IsNotFound()
    {
        var foreignFacility = AddFacility();
        SignInAs(AddFacilityUser(foreignFacility.Id).Id);
        var foreign = await _sut.Create(NewTemplate());

        SignInAs(FacilityUser.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetTemplate(foreign.JobTemplateId));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetTemplate(Guid.NewGuid()));
    }

    /// <summary>Reads are open to a Viewer seat.</summary>
    [Fact]
    public async Task GetTemplate_IsOpenToAViewer()
    {
        SignInAs(FacilityUser.Id);
        var created = await _sut.Create(NewTemplate());

        SignInAs(AddSeat(FacilityUserRoleConstants.Viewer).Id);
        var result = await _sut.GetTemplate(created.JobTemplateId);

        Assert.Equal(created.JobTemplateId, result.JobTemplateId);
    }

    // -------------------------------------------------------------------------- job from template

    [Fact]
    public async Task CreateJobFromTemplate_CopiesTheTemplate_AndCountsTheUse()
    {
        SignInAs(FacilityUser.Id);
        var template = await _sut.Create(NewTemplate());

        var job = await _sut.CreateJobFromTemplate(template.JobTemplateId, new CreateJobFromTemplateModel { StartDate = InAMonth() });
        context.ChangeTracker.Clear();

        Assert.Equal("CRNA — Nights", job.Title);
        Assert.Equal(template.SpecialtyId, job.SpecialtyId);
        Assert.Equal(template.DisciplineId, job.DisciplineId);
        Assert.Equal(180m, job.CompValue);
        Assert.Equal(Facility.Id, job.FacilityId);
        Assert.Contains("ACLS", job.Requirements);

        var stored = context.JobTemplate.AsNoTracking().Single(x => x.Id == template.JobTemplateId);
        Assert.Equal(1, stored.UseCount);
        Assert.NotNull(stored.LastUsedTimestamp);
    }

    /// <summary>
    /// Creating a job from a template is usually the start of writing one, so it lands as a draft
    /// unless the request says otherwise.
    /// </summary>
    [Fact]
    public async Task CreateJobFromTemplate_LandsAsADraft_UnlessPublishedImmediately()
    {
        SignInAs(FacilityUser.Id);
        var template = await _sut.Create(NewTemplate());

        var draft = await _sut.CreateJobFromTemplate(template.JobTemplateId, new CreateJobFromTemplateModel { StartDate = InAMonth() });
        var live = await _sut.CreateJobFromTemplate(template.JobTemplateId, new CreateJobFromTemplateModel
        {
            StartDate = InAMonth(),
            PublishImmediately = true,
        });

        Assert.Equal(JobStatusConstants.Draft, draft.Status);
        Assert.Equal(JobStatusConstants.Published, live.Status);
    }

    [Fact]
    public async Task CreateJobFromTemplate_TheRequestsValuesWinOverTheTemplates()
    {
        SignInAs(FacilityUser.Id);
        var template = await _sut.Create(NewTemplate());
        var otherState = context.State.AsNoTracking().Where(x => x.IsJobLocation).OrderByDescending(x => x.Name).First();

        var job = await _sut.CreateJobFromTemplate(template.JobTemplateId, new CreateJobFromTemplateModel
        {
            StartDate = InAMonth(),
            Title = "CRNA — Weekend Nights",
            StateId = otherState.Id,
            CompValue = 210,
        });

        Assert.Equal("CRNA — Weekend Nights", job.Title);
        Assert.Equal(otherState.Id, job.StateId);
        Assert.Equal(210m, job.CompValue);
    }

    /// <summary>
    /// A template may leave state and rate open; then the request has to supply them, and saying
    /// so is a validation error rather than a null reaching the posting.
    /// </summary>
    [Fact]
    public async Task CreateJobFromTemplate_WhenTheTemplateLeavesStateAndRateOpen_TheRequestMustSupplyThem()
    {
        SignInAs(FacilityUser.Id);
        var open = NewTemplate();
        open.StateId = null;
        open.CompValue = null;
        open.CompValueMax = null;
        var template = await _sut.Create(open);

        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.CreateJobFromTemplate(
            template.JobTemplateId,
            new CreateJobFromTemplateModel { StartDate = InAMonth() }));

        var job = await _sut.CreateJobFromTemplate(template.JobTemplateId, new CreateJobFromTemplateModel
        {
            StartDate = InAMonth(),
            StateId = context.State.AsNoTracking().First(x => x.IsJobLocation).Id,
            CompValue = 150,
        });
        Assert.Equal(150m, job.CompValue);
    }

    /// <summary>The band is checked against the rate that will actually reach the posting.</summary>
    [Fact]
    public async Task CreateJobFromTemplate_RefusesAMaximumBelowTheTemplatesRate()
    {
        SignInAs(FacilityUser.Id);
        var template = await _sut.Create(NewTemplate());

        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.CreateJobFromTemplate(
            template.JobTemplateId,
            new CreateJobFromTemplateModel { StartDate = InAMonth(), CompValueMax = 100 }));
    }

    [Fact]
    public async Task CreateJobFromTemplate_RefusesAViewer_AndAnotherFacilitysTemplate()
    {
        SignInAs(FacilityUser.Id);
        var template = await _sut.Create(NewTemplate());
        var request = new CreateJobFromTemplateModel { StartDate = InAMonth() };

        SignInAs(AddSeat(FacilityUserRoleConstants.Viewer).Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.CreateJobFromTemplate(template.JobTemplateId, request));

        SignInAs(AddFacilityUser(AddFacility().Id).Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.CreateJobFromTemplate(template.JobTemplateId, request));
    }

    /// <summary>The posting goes through the same geocoding as a hand-written one.</summary>
    [Fact]
    public async Task CreateJobFromTemplate_GeocodesThePostingFromItsZip()
    {
        _locations.Known["30301"] = (33.75, -84.39);
        SignInAs(FacilityUser.Id);
        var template = await _sut.Create(NewTemplate());

        await _sut.CreateJobFromTemplate(template.JobTemplateId, new CreateJobFromTemplateModel { StartDate = InAMonth() });

        Assert.Contains("30301", _locations.Requested);
    }

    // ------------------------------------------------------------------------------------ helpers

    private static LocalDate InAMonth() => LocalDate.FromDateTime(DateTime.UtcNow.AddDays(30));

    private CreateJobTemplateModel NewTemplate()
    {
        var specialty = context.Specialty.AsNoTracking().OrderBy(x => x.Name).First();
        return new CreateJobTemplateModel
        {
            Name = "Nights CRNA",
            Title = "CRNA — Nights",
            Summary = "Overnight anesthesia coverage",
            DisciplineId = specialty.DisciplineId,
            SpecialtyId = specialty.Id,
            JobTypeId = context.JobType.AsNoTracking().OrderBy(x => x.SortOrder).First().Id,
            StateId = context.State.AsNoTracking().Where(x => x.IsJobLocation).OrderBy(x => x.Name).First().Id,
            City = "Atlanta",
            Zip = "30301",
            DurationWeeks = 13,
            CompUnit = CompUnitConstants.Hour,
            CompValue = 180,
            CompValueMax = 220,
            Requirements = ["ACLS", "Active license"],
            Description = ["Level II trauma center."],
        };
    }

    private DbEntity.FacilityUser AddSeat(FacilityUserRoleConstants role, bool isActive = true)
    {
        var seat = AddFacilityUser(Facility.Id);
        seat.Role = role;
        seat.IsActive = isActive;
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return seat;
    }
}
