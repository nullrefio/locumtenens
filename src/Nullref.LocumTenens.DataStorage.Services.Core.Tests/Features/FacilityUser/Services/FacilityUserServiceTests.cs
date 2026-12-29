using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.FacilityUser.Services;

/// <summary>
/// The facility side of sign-up and sign-in.
/// </summary>
public class FacilityUserServiceTests : TestBase
{
    private readonly FakePasswordResetDelivery _delivery = new();
    private readonly FacilityUserService _sut;

    public FacilityUserServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<FacilityUserService>(new FakeNotificationService(), tokenService, _delivery);
    }

    /// <summary>
    /// Registering creates the facility as well as the user. There is no separate "create your
    /// organization" step, because a facility with no users and a user with no facility are both
    /// unusable states to leave an account in.
    /// </summary>
    [Fact]
    public async Task Register_CreatesTheFacility_TheUser_AndTheirMessagingParty()
    {
        var result = await _sut.Register(NewRegistration("newfacility@test.example"));
        context.ChangeTracker.Clear();

        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));

        var user = context.FacilityUser.AsNoTracking().Single(x => x.Email == "newfacility@test.example");
        var facility = context.Facility.AsNoTracking().Single(x => x.Id == user.FacilityId);

        Assert.Equal("Test Regional Medical Center", facility.Name);
        Assert.False(string.IsNullOrWhiteSpace(facility.Slug));
        Assert.True(context.Party.Any(x => x.FacilityUserId == user.Id));
    }

    /// <summary>
    /// Two facilities can share a name; they cannot share a URL.
    /// </summary>
    [Fact]
    public async Task Register_GivesASecondFacilityOfTheSameNameItsOwnSlug()
    {
        await _sut.Register(NewRegistration("first@test.example"));
        context.ChangeTracker.Clear();
        await _sut.Register(NewRegistration("second@test.example"));
        context.ChangeTracker.Clear();

        var slugs = context.Facility
            .AsNoTracking()
            .Where(x => x.Name == "Test Regional Medical Center")
            .Select(x => x.Slug)
            .ToList();

        Assert.Equal(2, slugs.Count);
        Assert.Equal(2, slugs.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public async Task Register_RejectsADuplicateEmail()
    {
        var existing = FacilityUser;

        await Assert.ThrowsAnyAsync<Exception>(
            () => _sut.Register(NewRegistration(existing.Email)));
    }

    [Fact]
    public async Task Login_SucceedsWithTheSeededDemoPassword()
    {
        var existing = FacilityUser;

        var result = await _sut.Login(new LoginModel { Email = existing.Email, Password = "test" });

        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
    }

    [Fact]
    public async Task Login_RejectsAWrongPassword()
    {
        var existing = FacilityUser;

        await Assert.ThrowsAsync<UnauthorizedException>(
            () => _sut.Login(new LoginModel { Email = existing.Email, Password = "wrong" }));
    }

    /// <summary>
    /// A clinician's address must not sign in here. The two account types share nothing but the
    /// shape of the request.
    /// </summary>
    [Fact]
    public async Task Login_RejectsAClinicianAddress()
    {
        var clinician = context.Clinician.AsNoTracking().First();

        await Assert.ThrowsAsync<UnauthorizedException>(
            () => _sut.Login(new LoginModel { Email = clinician.Email, Password = "test" }));
    }

    [Fact]
    public async Task GetProfile_ReturnsTheSignedInUser_WithTheirFacility()
    {
        var user = FacilityUser;
        SignInAs(user.Id);

        var result = await _sut.GetProfile();

        Assert.Equal(user.Id, result.FacilityUserId);
        Assert.Equal(user.FacilityId, result.FacilityId);
        Assert.False(string.IsNullOrWhiteSpace(result.Facility));
    }

    [Fact]
    public async Task GetFacilityContacts_ListsThatFacilitysUsers()
    {
        var user = FacilityUser;

        var result = await _sut.GetFacilityContacts(user.FacilityId);

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x => Assert.Equal(user.FacilityId, x.FacilityId));
    }

    [Fact]
    public async Task ChangePassword_RejectsAWrongCurrentPassword()
    {
        var user = FacilityUser;
        SignInAs(user.Id);

        await Assert.ThrowsAsync<UnauthorizedException>(
            () => _sut.ChangePassword(new ChangePasswordModel
            {
                CurrentPassword = "not-it",
                NewPassword = "Sup3rSecret!",
            }));
    }

    // --------------------------------------------------------------------------- seat management

    /// <summary>
    /// The first person to register a facility is its Admin. A facility created with no Admin
    /// could never invite anybody.
    /// </summary>
    [Fact]
    public async Task Register_MakesTheFirstSeatAnActiveAdmin()
    {
        await _sut.Register(NewRegistration("founder@test.example"));
        context.ChangeTracker.Clear();

        var user = context.FacilityUser.AsNoTracking().Single(x => x.Email == "founder@test.example");
        Assert.Equal(FacilityUserRoleConstants.Admin, user.Role);
        Assert.True(user.IsActive);
    }

    /// <summary>
    /// An invited seat is created switched off, with its messaging identity, and the only way in
    /// is the invitation link — which is sent, and stored only as a digest.
    /// </summary>
    [Fact]
    public async Task Invite_CreatesAnInactiveSeat_AndSendsTheInvitation()
    {
        var admin = AddAdmin();
        SignInAs(admin.Id);

        var result = await _sut.Invite(NewInvite("Invitee@Test.Example"));
        context.ChangeTracker.Clear();

        Assert.False(result.IsActive);
        Assert.NotNull(result.InvitedTimestamp);
        Assert.Equal("invitee@test.example", result.Email);
        Assert.Equal(FacilityUserRoleConstants.HiringManager, result.Role);
        Assert.Equal(Facility.Id, result.FacilityId);
        Assert.True(context.Party.Any(x => x.FacilityUserId == result.FacilityUserId));

        var (email, facilityName, token) = Assert.Single(_delivery.Invitations);
        Assert.Equal("invitee@test.example", email);
        Assert.Equal(Facility.Name, facilityName);
        var stored = context.PasswordResetToken.AsNoTracking().Single(x => x.FacilityUserId == result.FacilityUserId);
        Assert.True(stored.IsInvitation);
        Assert.Equal(SecureToken.Hash(token), stored.TokenHash);
    }

    /// <summary>Seat management is Admin-only; a Recruiter (the fixture's own seat) cannot invite.</summary>
    [Fact]
    public async Task Invite_RefusesANonAdmin_AndAnExistingAddress()
    {
        SignInAs(FacilityUser.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Invite(NewInvite("x@test.example")));

        SignInAs(AddAdmin().Id);
        await Assert.ThrowsAsync<EntityExistsException>(() => _sut.Invite(NewInvite(FacilityUser.Email)));
    }

    [Fact]
    public async Task GetSeats_ListsOnlyTheCallersFacility_ActiveSeatsFirst()
    {
        var admin = AddAdmin();
        SignInAs(admin.Id);
        var invited = await _sut.Invite(NewInvite("pending@test.example"));
        AddFacilityUser(AddFacility().Id);

        SignInAs(FacilityUser.Id);
        var result = await _sut.GetSeats();

        Assert.All(result.Items, x => Assert.Equal(Facility.Id, x.FacilityId));
        Assert.Equal(invited.FacilityUserId, result.Items.Last().FacilityUserId);
        Assert.Contains(result.Items, x => x.FacilityUserId == admin.Id);
    }

    [Fact]
    public async Task UpdateRole_ChangesTheSeat_ButOnlyWithinTheAdminsFacility()
    {
        var admin = AddAdmin();
        SignInAs(admin.Id);

        var result = await _sut.UpdateRole(FacilityUser.Id, new UpdateFacilityUserRoleModel { Role = FacilityUserRoleConstants.Viewer });
        Assert.Equal(FacilityUserRoleConstants.Viewer, result.Role);

        var foreign = AddFacilityUser(AddFacility().Id);
        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.UpdateRole(foreign.Id, new UpdateFacilityUserRoleModel { Role = FacilityUserRoleConstants.Viewer }));
    }

    /// <summary>A facility holding seats must keep an active Admin.</summary>
    [Fact]
    public async Task UpdateRole_RefusesToDemoteTheLastAdmin_WhileOtherSeatsRemain()
    {
        var admin = AddAdmin();
        SignInAs(admin.Id);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.UpdateRole(admin.Id, new UpdateFacilityUserRoleModel { Role = FacilityUserRoleConstants.Recruiter }));
    }

    [Fact]
    public async Task UpdateRole_ADemotionIsFine_WhenAnotherAdminRemains()
    {
        var admin = AddAdmin();
        var second = AddAdmin();
        SignInAs(admin.Id);

        var result = await _sut.UpdateRole(second.Id, new UpdateFacilityUserRoleModel { Role = FacilityUserRoleConstants.Recruiter });

        Assert.Equal(FacilityUserRoleConstants.Recruiter, result.Role);
    }

    /// <summary>
    /// The rule EnsureFacilityKeepsAnAdmin documents is "never leave a facility holding seats but
    /// no active Admin". A single-seat facility whose Admin demotes themselves still holds that
    /// seat afterwards, so it should be refused like any other last-Admin demotion.
    /// </summary>
    [Fact]
    public async Task UpdateRole_TheOnlySeatCannotDemoteItselfOutOfAdmin()
    {
        await _sut.Register(NewRegistration("solo@test.example"));
        var solo = context.FacilityUser.AsNoTracking().Single(x => x.Email == "solo@test.example");
        SignInAs(solo.Id);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.UpdateRole(solo.Id, new UpdateFacilityUserRoleModel { Role = FacilityUserRoleConstants.Viewer }));
    }

    /// <summary>
    /// Removing a seat switches it off rather than deleting it, and takes its live reset links and
    /// push registrations with it.
    /// </summary>
    [Fact]
    public async Task Delete_DeactivatesTheSeat_AndRetiresItsTokensAndDevices()
    {
        var admin = AddAdmin();
        context.PasswordResetToken.Add(new DbEntity.PasswordResetToken
        {
            FacilityUserId = FacilityUser.Id,
            TokenHash = SecureToken.Hash(SecureToken.Generate()),
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        });
        context.DeviceToken.Add(new DbEntity.DeviceToken
        {
            FacilityUserId = FacilityUser.Id,
            Token = "device-token-1",
            Platform = DevicePlatformConstants.Web,
            IsActive = true,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
        SignInAs(admin.Id);

        await _sut.Delete(FacilityUser.Id);
        context.ChangeTracker.Clear();

        Assert.False(context.FacilityUser.AsNoTracking().Single(x => x.Id == FacilityUser.Id).IsActive);
        Assert.All(context.PasswordResetToken.AsNoTracking().Where(x => x.FacilityUserId == FacilityUser.Id),
            x => Assert.NotNull(x.ConsumedTimestamp));
        Assert.All(context.DeviceToken.AsNoTracking().Where(x => x.FacilityUserId == FacilityUser.Id),
            x => Assert.False(x.IsActive));
    }

    /// <summary>Leaving is a different decision from removing somebody.</summary>
    [Fact]
    public async Task Delete_AnAdminCannotRemoveThemselves()
    {
        var admin = AddAdmin();
        AddAdmin();
        SignInAs(admin.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Delete(admin.Id));
    }

    [Fact]
    public async Task Delete_RefusesANonAdmin_AndAnotherFacilitysSeat()
    {
        var other = AddFacilityUser(Facility.Id);
        SignInAs(FacilityUser.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Delete(other.Id));

        SignInAs(AddAdmin().Id);
        var foreign = AddFacilityUser(AddFacility().Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Delete(foreign.Id));
    }

    /// <summary>A deactivated Admin has no seat-management rights left.</summary>
    [Fact]
    public async Task ADeactivatedAdmin_CannotManageSeats()
    {
        var admin = AddAdmin();
        admin.IsActive = false;
        context.FacilityUser.Update(admin);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        SignInAs(admin.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Invite(NewInvite("y@test.example")));
    }

    private DbEntity.FacilityUser AddAdmin()
    {
        var admin = AddFacilityUser(Facility.Id);
        admin.Role = FacilityUserRoleConstants.Admin;
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return admin;
    }

    private static InviteFacilityUserModel NewInvite(string email) => new()
    {
        FirstName = "Invited",
        LastName = "Person",
        Email = email,
        Role = FacilityUserRoleConstants.HiringManager,
    };

    private static RegisterFacilityUserModel NewRegistration(string email) => new()
    {
        FirstName = "Test",
        LastName = "Recruiter",
        Email = email,
        Password = "Sup3rSecret!",
        FacilityName = "Test Regional Medical Center",
        FacilityCity = "Testville",
    };
}
