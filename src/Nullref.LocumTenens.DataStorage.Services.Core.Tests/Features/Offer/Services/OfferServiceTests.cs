using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.Offer.Services;

/// <summary>
/// Offers on an application, both sides of them.
/// </summary>
/// <remarks>
/// The rules under test: a draft is invisible to the clinician; expiry is computed at read time
/// rather than swept; and accepting hires the applicant, rescinds every competing live offer on the
/// same application, and fills the posting once its open positions are taken.
/// </remarks>
public class OfferServiceTests : TestBase
{
    private readonly FakeNotificationService _notifications = new();
    private readonly OfferService _sut;

    public OfferServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<OfferService>(_notifications);
    }

    // ------------------------------------------------------------------------------------ create

    [Fact]
    public async Task Create_WritesADraft_AndTellsNobody()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id, JobApplicationStatusConstants.Interviewing);

        var result = await _sut.Create(application.Id, NewOffer());
        context.ChangeTracker.Clear();

        Assert.Equal(OfferStatusConstants.Draft, result.Status);
        Assert.Equal(4200m, result.CompValue);
        Assert.Empty(_notifications.ToClinicians);
        // Drafting is not extending: the application stays where it was.
        Assert.Equal(
            JobApplicationStatusConstants.Interviewing,
            context.JobApplication.AsNoTracking().Single(x => x.Id == application.Id).Status);
    }

    [Fact]
    public async Task Create_RefusesAnExpiryOnOrAfterTheStartDate()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        var model = NewOffer();
        model.ExpiresOn = model.StartDate;

        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(application.Id, model));
    }

    [Fact]
    public async Task Create_RefusesAnExpiryInThePast()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        var model = NewOffer();
        model.ExpiresOn = LocalDateTime.FromDateTime(DateTime.UtcNow.AddDays(-1));

        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Create(application.Id, model));
    }

    [Fact]
    public async Task Create_RefusesAWithdrawnApplication()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id, isWithdrawn: true);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(application.Id, NewOffer()));
    }

    [Fact]
    public async Task Create_RefusesAnotherFacilitysApplication()
    {
        var foreignFacility = AddFacility();
        var application = AddApplication(Clinician.Id, AddJob(foreignFacility.Id).Id);
        SignInAs(FacilityUser.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(application.Id, NewOffer()));
    }

    [Fact]
    public async Task Create_RefusesAViewerSeat_AndADeactivatedOne()
    {
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        SignInAs(AddSeat(FacilityUserRoleConstants.Viewer).Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(application.Id, NewOffer()));

        SignInAs(AddSeat(FacilityUserRoleConstants.HiringManager, isActive: false).Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Create(application.Id, NewOffer()));
    }

    [Fact]
    public async Task Create_AHiringManagerMayWriteAnOffer()
    {
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        SignInAs(AddSeat(FacilityUserRoleConstants.HiringManager).Id);

        var result = await _sut.Create(application.Id, NewOffer());

        Assert.Equal(OfferStatusConstants.Draft, result.Status);
    }

    // ------------------------------------------------------------------------------------ extend

    [Theory]
    [InlineData(JobApplicationStatusConstants.New)]
    [InlineData(JobApplicationStatusConstants.Reviewed)]
    [InlineData(JobApplicationStatusConstants.Interviewing)]
    public async Task Extend_SendsTheOffer_AndMovesTheApplicationToOffer(JobApplicationStatusConstants from)
    {
        var offer = await DraftOffer(from);
        SignInAs(FacilityUser.Id);

        var result = await _sut.Extend(offer.OfferId);
        context.ChangeTracker.Clear();

        Assert.Equal(OfferStatusConstants.Extended, result.Status);
        Assert.NotNull(result.ExtendedTimestamp);
        Assert.Equal(
            JobApplicationStatusConstants.Offer,
            context.JobApplication.AsNoTracking().Single(x => x.Id == offer.ApplicationId).Status);

        var notice = Assert.Single(_notifications.ToClinicians);
        Assert.Equal(Clinician.Id, notice.ClinicianId);
        Assert.Equal(NotificationCategoryConstants.OfferExtended, notice.Message.Category);
    }

    [Fact]
    public async Task Extend_NeverMovesAHiredApplicationBackwards()
    {
        var offer = await DraftOffer(JobApplicationStatusConstants.Hired);
        SignInAs(FacilityUser.Id);

        await _sut.Extend(offer.OfferId);
        context.ChangeTracker.Clear();

        Assert.Equal(
            JobApplicationStatusConstants.Hired,
            context.JobApplication.AsNoTracking().Single(x => x.Id == offer.ApplicationId).Status);
    }

    [Fact]
    public async Task Extend_RefusesAnOfferThatIsNotADraft()
    {
        var offer = await DraftOffer();
        SignInAs(FacilityUser.Id);
        await _sut.Extend(offer.OfferId);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Extend(offer.OfferId));
    }

    /// <summary>
    /// A draft whose expiry passed while it sat unsent would be extended and expired in the same
    /// breath.
    /// </summary>
    [Fact]
    public async Task Extend_RefusesADraftWhoseExpiryHasPassed()
    {
        var offer = await DraftOffer();
        SetOffer(offer.OfferId, x => x.ExpiresOn = DateTime.UtcNow.AddDays(-1));
        SignInAs(FacilityUser.Id);

        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Extend(offer.OfferId));
    }

    // ----------------------------------------------------------------------------------- rescind

    [Fact]
    public async Task Rescind_AnExtendedOffer_TellsTheClinician()
    {
        var offer = await ExtendedOffer();
        SignInAs(FacilityUser.Id);

        var result = await _sut.Rescind(offer.OfferId);

        Assert.Equal(OfferStatusConstants.Rescinded, result.Status);
        Assert.Single(_notifications.ToClinicians);
    }

    /// <summary>A rescinded draft was never the clinician's to know about.</summary>
    [Fact]
    public async Task Rescind_ADraft_TellsNobody_AndKeepsTheRow()
    {
        var offer = await DraftOffer();
        SignInAs(FacilityUser.Id);

        await _sut.Rescind(offer.OfferId);
        context.ChangeTracker.Clear();

        Assert.Empty(_notifications.ToClinicians);
        Assert.Equal(OfferStatusConstants.Rescinded, context.Offer.AsNoTracking().Single(x => x.Id == offer.OfferId).Status);
    }

    [Fact]
    public async Task Rescind_RefusesAnAnsweredOffer()
    {
        var offer = await ExtendedOffer();
        SignInAs(Clinician.Id);
        await _sut.Accept(offer.OfferId, new OfferResponseModel());
        SignInAs(FacilityUser.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Rescind(offer.OfferId));
    }

    // -------------------------------------------------------------------------- clinician: reads

    /// <summary>
    /// Drafts are excluded entirely rather than merely refused, so an offer still being worded does
    /// not appear in somebody's portal.
    /// </summary>
    [Fact]
    public async Task GetForClinician_NeverShowsADraft()
    {
        var draft = await DraftOffer();
        var extended = await ExtendedOffer();
        SignInAs(Clinician.Id);

        var result = await _sut.GetForClinician();

        Assert.Contains(result.Items, x => x.OfferId == extended.OfferId);
        Assert.DoesNotContain(result.Items, x => x.OfferId == draft.OfferId);
    }

    /// <summary>A draft is a 404 to the clinician, not a 403: they may not learn it exists.</summary>
    [Fact]
    public async Task Accept_ADraft_IsNotFound()
    {
        var draft = await DraftOffer();
        SignInAs(Clinician.Id);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Accept(draft.OfferId, new OfferResponseModel()));
    }

    /// <summary>Expiry is computed at read time — nothing sweeps the row.</summary>
    [Fact]
    public async Task AnExtendedOfferPastItsExpiry_ReadsAsExpired_ButIsStoredAsExtended()
    {
        var offer = await ExtendedOffer();
        SetOffer(offer.OfferId, x => x.ExpiresOn = DateTime.UtcNow.AddMinutes(-5));

        SignInAs(Clinician.Id);
        var clinicianView = Assert.Single((await _sut.GetForClinician()).Items);
        SignInAs(FacilityUser.Id);
        var facilityView = Assert.Single((await _sut.GetForApplication(offer.ApplicationId)).Items);

        Assert.Equal(OfferStatusConstants.Expired, clinicianView.Status);
        Assert.Equal(OfferStatusConstants.Expired, facilityView.Status);
        Assert.Equal(OfferStatusConstants.Extended, facilityView.RecordedStatus);
    }

    [Fact]
    public async Task Accept_RefusesAnExpiredOffer()
    {
        var offer = await ExtendedOffer();
        SetOffer(offer.OfferId, x => x.ExpiresOn = DateTime.UtcNow.AddMinutes(-5));
        SignInAs(Clinician.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Accept(offer.OfferId, new OfferResponseModel()));
    }

    // ------------------------------------------------------------------------- clinician: accept

    [Fact]
    public async Task Accept_HiresTheApplicant_AndTellsTheFacility()
    {
        var offer = await ExtendedOffer();
        SignInAs(Clinician.Id);

        var result = await _sut.Accept(offer.OfferId, new OfferResponseModel { ClinicianResponseNote = "Delighted" });
        context.ChangeTracker.Clear();

        Assert.Equal(OfferStatusConstants.Accepted, result.Status);
        Assert.Equal(
            JobApplicationStatusConstants.Hired,
            context.JobApplication.AsNoTracking().Single(x => x.Id == offer.ApplicationId).Status);
        Assert.Equal("Delighted", context.Offer.AsNoTracking().Single(x => x.Id == offer.OfferId).ClinicianResponseNote);

        var notice = Assert.Single(_notifications.ToFacilityUsers);
        Assert.Equal(FacilityUser.Id, notice.FacilityUserId);
        Assert.Equal(NotificationCategoryConstants.OfferResponse, notice.Message.Category);
    }

    /// <summary>An application can only be accepted once.</summary>
    [Fact]
    public async Task Accept_RescindsEveryOtherLiveOfferOnTheSameApplication_ButNotOtherApplications()
    {
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        var first = await ExtendedOffer(application);
        var competing = await ExtendedOffer(application);
        var draft = await DraftOffer(application: application);

        var otherApplication = AddApplication(Clinician.Id, Jobs[1].Id);
        var elsewhere = await ExtendedOffer(otherApplication);

        SignInAs(Clinician.Id);
        await _sut.Accept(first.OfferId, new OfferResponseModel());
        context.ChangeTracker.Clear();

        OfferStatusConstants StatusOf(Guid id) => context.Offer.AsNoTracking().Single(x => x.Id == id).Status;
        Assert.Equal(OfferStatusConstants.Accepted, StatusOf(first.OfferId));
        Assert.Equal(OfferStatusConstants.Rescinded, StatusOf(competing.OfferId));
        Assert.Equal(OfferStatusConstants.Draft, StatusOf(draft.OfferId));
        Assert.Equal(OfferStatusConstants.Extended, StatusOf(elsewhere.OfferId));
    }

    [Fact]
    public async Task Accept_FillsASinglePositionPosting_AndStampsFilledDateOnce()
    {
        var offer = await ExtendedOffer();
        SignInAs(Clinician.Id);

        await _sut.Accept(offer.OfferId, new OfferResponseModel());
        context.ChangeTracker.Clear();

        var job = context.Job.AsNoTracking().Single(x => x.Id == Jobs[0].Id);
        Assert.Equal(JobStatusConstants.Filled, job.Status);
        Assert.NotNull(job.FilledDate);
    }

    [Fact]
    public async Task Accept_LeavesAPostingOpenUntilEveryPositionIsTaken()
    {
        SetJob(Jobs[0].Id, x => x.OpenPositions = 2);
        var firstOffer = await ExtendedOffer();
        var second = AddClinician();
        var secondOffer = await ExtendedOffer(AddApplication(second.Id, Jobs[0].Id));

        SignInAs(Clinician.Id);
        await _sut.Accept(firstOffer.OfferId, new OfferResponseModel());
        context.ChangeTracker.Clear();

        var afterOne = context.Job.AsNoTracking().Single(x => x.Id == Jobs[0].Id);
        Assert.Equal(JobStatusConstants.Published, afterOne.Status);
        Assert.Null(afterOne.FilledDate);

        SignInAs(second.Id);
        await _sut.Accept(secondOffer.OfferId, new OfferResponseModel());
        context.ChangeTracker.Clear();

        Assert.Equal(JobStatusConstants.Filled, context.Job.AsNoTracking().Single(x => x.Id == Jobs[0].Id).Status);
    }

    /// <summary>A closed posting is left exactly as the facility left it; FilledDate is still stamped.</summary>
    [Fact]
    public async Task Accept_DoesNotReopenOrMoveAClosedPosting()
    {
        var offer = await ExtendedOffer();
        SetJob(Jobs[0].Id, x => x.Status = JobStatusConstants.Closed);
        SignInAs(Clinician.Id);

        await _sut.Accept(offer.OfferId, new OfferResponseModel());
        context.ChangeTracker.Clear();

        var job = context.Job.AsNoTracking().Single(x => x.Id == Jobs[0].Id);
        Assert.Equal(JobStatusConstants.Closed, job.Status);
        Assert.NotNull(job.FilledDate);
    }

    [Fact]
    public async Task Accept_RefusesSomebodyElsesOffer()
    {
        var offer = await ExtendedOffer();
        SignInAs(AddClinician().Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Accept(offer.OfferId, new OfferResponseModel()));
    }

    [Fact]
    public async Task Accept_RefusesOnceTheApplicationIsWithdrawn()
    {
        var offer = await ExtendedOffer();
        SetApplication(offer.ApplicationId, x => x.IsWithdrawn = true);
        SignInAs(Clinician.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Accept(offer.OfferId, new OfferResponseModel()));
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Decline(offer.OfferId, new OfferResponseModel()));
    }

    // ------------------------------------------------------------------------ clinician: decline

    /// <summary>Declining an offer is not a withdrawal; the application stays where it is.</summary>
    [Fact]
    public async Task Decline_LeavesTheApplicationWhereItIs()
    {
        var offer = await ExtendedOffer();
        SignInAs(Clinician.Id);

        var result = await _sut.Decline(offer.OfferId, new OfferResponseModel { ClinicianResponseNote = "Rate too low" });
        context.ChangeTracker.Clear();

        Assert.Equal(OfferStatusConstants.Declined, result.Status);
        var application = context.JobApplication.AsNoTracking().Single(x => x.Id == offer.ApplicationId);
        Assert.Equal(JobApplicationStatusConstants.Offer, application.Status);
        Assert.False(application.IsWithdrawn);
        Assert.Single(_notifications.ToFacilityUsers);
    }

    [Fact]
    public async Task Decline_RefusesAnOfferAlreadyAnswered()
    {
        var offer = await ExtendedOffer();
        SignInAs(Clinician.Id);
        await _sut.Decline(offer.OfferId, new OfferResponseModel());

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Accept(offer.OfferId, new OfferResponseModel()));
    }

    // ------------------------------------------------------------------------- facility: reads

    [Fact]
    public async Task GetForApplication_IncludesDrafts_NewestFirst()
    {
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        var older = await DraftOffer(application: application);
        var newer = await DraftOffer(application: application);
        SignInAs(FacilityUser.Id);

        var result = await _sut.GetForApplication(application.Id);

        Assert.Equal(new[] { newer.OfferId, older.OfferId }, result.Items.Select(x => x.OfferId));
    }

    [Fact]
    public async Task GetForApplication_RefusesAnotherFacilitysApplication()
    {
        var foreignFacility = AddFacility();
        var application = AddApplication(Clinician.Id, AddJob(foreignFacility.Id).Id);
        SignInAs(FacilityUser.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetForApplication(application.Id));
    }

    // ------------------------------------------------------------------------------------ helpers

    private static CreateOfferModel NewOffer() => new()
    {
        CompValue = 4200m,
        CompUnit = CompUnitConstants.Week,
        StartDate = LocalDateTime.FromDateTime(DateTime.UtcNow.Date.AddDays(45)),
        DurationWeeks = 13,
        ExpiresOn = LocalDateTime.FromDateTime(DateTime.UtcNow.Date.AddDays(14)),
        Terms = "Malpractice and travel covered.",
    };

    /// <summary>
    /// A draft offer by <see cref="TestBase.FacilityUser"/> — on <paramref name="application"/>, or
    /// on a new application of <see cref="TestBase.Clinician"/>'s to the first job. Leaves the
    /// caller signed out and the tracker clear.
    /// </summary>
    private async Task<OfferModel> DraftOffer(
        JobApplicationStatusConstants status = JobApplicationStatusConstants.Interviewing,
        DbEntity.JobApplication? application = null)
    {
        application ??= AddApplication(Clinician.Id, Jobs[0].Id, status);
        SignInAs(FacilityUser.Id);
        var offer = await _sut.Create(application.Id, NewOffer());
        // Distinct CreatedTimestamps, so "newest first" has something to order by.
        await Task.Delay(5);
        context.ChangeTracker.Clear();
        SignOut();
        return offer;
    }

    /// <summary>A draft, extended. The extension's notification is cleared.</summary>
    private async Task<OfferModel> ExtendedOffer(DbEntity.JobApplication? application = null)
    {
        var offer = await DraftOffer(application: application);
        SignInAs(FacilityUser.Id);
        var extended = await _sut.Extend(offer.OfferId);
        _notifications.ToClinicians.Clear();
        context.ChangeTracker.Clear();
        SignOut();
        return extended;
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

    private void SetOffer(Guid id, Action<DbEntity.Offer> change) => Mutate(context.Offer, id, change);
    private void SetJob(Guid id, Action<DbEntity.Job> change) => Mutate(context.Job, id, change);
    private void SetApplication(Guid id, Action<DbEntity.JobApplication> change) => Mutate(context.JobApplication, id, change);

    private void Mutate<T>(DbSet<T> set, Guid id, Action<T> change) where T : class
    {
        var row = set.AsTracking().Single(x => EF.Property<Guid>(x, "Id") == id);
        change(row);
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }
}
