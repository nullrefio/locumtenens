using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.Auth.Services;

/// <summary>
/// Forgotten-password reset, and the seat invitation that rides on the same token table.
/// </summary>
/// <remarks>
/// The rules under test: the response never says whether an address has an account; only the
/// digest of a token is stored; a token is single-use, expires, and is bound to the address it was
/// issued to; an inactive account cannot mint one; and redeeming an invitation is what switches an
/// invited seat on.
/// </remarks>
public class PasswordServiceTests : TestBase
{
    private const string NewPassword = "brand-new-passw0rd";

    private readonly FakePasswordResetDelivery _delivery = new();
    private readonly PasswordService _sut;

    public PasswordServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<PasswordService>(_delivery);
    }

    // ---------------------------------------------------------------------------------- request

    [Fact]
    public async Task RequestReset_SendsATokenToTheAccount_AndStoresOnlyItsDigest()
    {
        await _sut.RequestReset(new ForgotPasswordModel { Email = Clinician.Email });

        var (email, token) = Assert.Single(_delivery.ResetTokens);
        Assert.Equal(Clinician.Email, email);

        var stored = Assert.Single(context.PasswordResetToken.AsNoTracking());
        Assert.Equal(Clinician.Id, stored.ClinicianId);
        Assert.NotEqual(token, stored.TokenHash);
        Assert.Equal(SecureToken.Hash(token), stored.TokenHash);
        Assert.False(stored.IsInvitation);
    }

    /// <summary>Whether an address has an account is not something this endpoint answers.</summary>
    [Fact]
    public async Task RequestReset_ForAnUnknownAddress_SucceedsSilently()
    {
        await _sut.RequestReset(new ForgotPasswordModel { Email = "nobody@example.test" });

        Assert.Empty(_delivery.ResetTokens);
        Assert.Empty(context.PasswordResetToken.AsNoTracking());
    }

    [Fact]
    public async Task RequestReset_MatchesTheAddressCaseAndSpaceInsensitively()
    {
        await _sut.RequestReset(new ForgotPasswordModel { Email = "  " + Clinician.Email.ToUpperInvariant() + " " });

        Assert.Single(_delivery.ResetTokens);
    }

    /// <summary>
    /// A deactivated seat that could ask for a link could let itself back in, because redeeming a
    /// token is what turns a seat on.
    /// </summary>
    [Fact]
    public async Task RequestReset_ForAnInactiveAccount_IssuesNothing()
    {
        var seat = AddFacilityUser(Facility.Id);
        seat.IsActive = false;
        context.SaveChanges();

        await _sut.RequestReset(new ForgotPasswordModel { Email = seat.Email });

        Assert.Empty(_delivery.ResetTokens);
    }

    /// <summary>A double-click inside the reissue window does not mint a second token.</summary>
    [Fact]
    public async Task RequestReset_TwiceInQuickSuccession_KeepsTheFirstToken()
    {
        await _sut.RequestReset(new ForgotPasswordModel { Email = Clinician.Email });
        await _sut.RequestReset(new ForgotPasswordModel { Email = Clinician.Email });

        Assert.Single(_delivery.ResetTokens);
        Assert.Single(context.PasswordResetToken.AsNoTracking());
    }

    /// <summary>Outside the reissue window a new link replaces the old one; only the newest works.</summary>
    [Fact]
    public async Task RequestReset_AfterTheReissueWindow_RetiresTheOldToken()
    {
        await _sut.RequestReset(new ForgotPasswordModel { Email = Clinician.Email });
        var first = _delivery.ResetTokens.Single().Token;
        AgeEveryToken(TimeSpan.FromMinutes(5));

        await _sut.RequestReset(new ForgotPasswordModel { Email = Clinician.Email });
        var second = _delivery.ResetTokens.Last().Token;

        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Reset(ResetWith(first)));
        await _sut.Reset(ResetWith(second));
    }

    // ------------------------------------------------------------------------------------ reset

    [Fact]
    public async Task Reset_SetsTheNewPassword_AndConsumesTheToken()
    {
        await _sut.RequestReset(new ForgotPasswordModel { Email = Clinician.Email });
        var token = _delivery.ResetTokens.Single().Token;

        await _sut.Reset(ResetWith(token));
        context.ChangeTracker.Clear();

        var clinician = context.Clinician.AsNoTracking().Single(x => x.Id == Clinician.Id);
        Assert.True(PasswordHasher.Verify(NewPassword, clinician.PasswordHash));
        Assert.False(PasswordHasher.Verify("test", clinician.PasswordHash));
        Assert.NotNull(context.PasswordResetToken.AsNoTracking().Single().ConsumedTimestamp);
    }

    [Fact]
    public async Task Reset_ATokenCannotBeUsedTwice()
    {
        await _sut.RequestReset(new ForgotPasswordModel { Email = Clinician.Email });
        var token = _delivery.ResetTokens.Single().Token;
        await _sut.Reset(ResetWith(token));

        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Reset(ResetWith(token)));
    }

    [Fact]
    public async Task Reset_RefusesAnExpiredToken()
    {
        await _sut.RequestReset(new ForgotPasswordModel { Email = Clinician.Email });
        var token = _delivery.ResetTokens.Single().Token;
        var row = context.PasswordResetToken.AsTracking().Single();
        row.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        context.SaveChanges();
        context.ChangeTracker.Clear();

        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Reset(ResetWith(token)));
    }

    /// <summary>Without the address check a leaked token is a bare capability.</summary>
    [Fact]
    public async Task Reset_RefusesATokenPresentedWithSomebodyElsesAddress()
    {
        var other = AddClinician();
        await _sut.RequestReset(new ForgotPasswordModel { Email = Clinician.Email });
        var token = _delivery.ResetTokens.Single().Token;

        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Reset(ResetWith(token, other.Email)));
    }

    [Fact]
    public async Task Reset_RefusesAnUnknownToken()
    {
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Reset(ResetWith(SecureToken.Generate())));
    }

    [Fact]
    public async Task Reset_RefusesAPasswordThatBreaksThePolicy()
    {
        await _sut.RequestReset(new ForgotPasswordModel { Email = Clinician.Email });
        var token = _delivery.ResetTokens.Single().Token;

        var weak = ResetWith(token);
        weak.NewPassword = "short";

        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Reset(weak));
    }

    /// <summary>A seat deactivated after the link was sent cannot use it to get back in.</summary>
    [Fact]
    public async Task Reset_RefusesAResetTokenOnceTheAccountIsDeactivated()
    {
        await _sut.RequestReset(new ForgotPasswordModel { Email = FacilityUser.Email });
        var token = _delivery.ResetTokens.Single().Token;
        var seat = context.FacilityUser.AsTracking().Single(x => x.Id == FacilityUser.Id);
        seat.IsActive = false;
        context.SaveChanges();
        context.ChangeTracker.Clear();

        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Reset(ResetWith(token, FacilityUser.Email)));
    }

    // ------------------------------------------------------------------------------- invitations

    /// <summary>Redeeming an invitation is what switches an invited seat on.</summary>
    [Fact]
    public async Task Reset_WithAnInvitation_ActivatesTheSeat_AndLetsItSignIn()
    {
        var (invited, token) = await InviteSeat("new.recruiter@example.test");

        await _sut.Reset(ResetWith(token, invited.Email));
        context.ChangeTracker.Clear();

        var seat = context.FacilityUser.AsNoTracking().Single(x => x.Id == invited.FacilityUserId);
        Assert.True(seat.IsActive);
        Assert.NotNull(seat.AcceptedTimestamp);

        var login = await FacilityUsers().Login(new LoginModel { Email = invited.Email, Password = NewPassword });
        Assert.Equal(invited.FacilityUserId, login.UserId);
    }

    /// <summary>
    /// An invited seat is inactive until it accepts, so it cannot use "forgot password" to get a
    /// second, non-invitation way in.
    /// </summary>
    [Fact]
    public async Task RequestReset_ForAnInvitedSeatThatHasNotAccepted_IssuesNothing()
    {
        var (invited, _) = await InviteSeat("pending@example.test");

        await _sut.RequestReset(new ForgotPasswordModel { Email = invited.Email });

        Assert.Empty(_delivery.ResetTokens);
    }

    /// <summary>
    /// Revoking an invitation nobody has accepted yet has to kill the link. Otherwise the person
    /// the admin just removed can still follow the email, set a password, and be switched on —
    /// redeeming an invitation deliberately bypasses the inactive-account check.
    /// </summary>
    [Fact]
    public async Task Reset_ARevokedInvitation_CanNoLongerBeRedeemed()
    {
        var (invited, token) = await InviteSeat("revoked@example.test");
        SignInAs(Admin().Id);
        await FacilityUsers().Delete(invited.FacilityUserId);
        context.ChangeTracker.Clear();

        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.Reset(ResetWith(token, invited.Email)));
        Assert.False(context.FacilityUser.AsNoTracking().Single(x => x.Id == invited.FacilityUserId).IsActive);
    }

    // ------------------------------------------------------------------------------------ helpers

    private static ResetPasswordModel ResetWith(string token, string? email = null) => new()
    {
        Token = token,
        Email = email ?? "",
        NewPassword = NewPassword,
    };

    private ResetPasswordModel ResetWith(string token) => ResetWith(token, Clinician.Email);

    private FacilityUserService FacilityUsers()
        => GetService<FacilityUserService>(new FakeNotificationService(), tokenService, _delivery);

    private DbEntity.FacilityUser? _admin;

    /// <summary>
    /// An active Admin seat on the fixture facility. The fixture's own facility user is a
    /// Recruiter (the entity's default role), and only an Admin may invite or remove seats.
    /// </summary>
    private DbEntity.FacilityUser Admin()
    {
        if (_admin is not null) return _admin;
        _admin = AddFacilityUser(Facility.Id);
        _admin.Role = FacilityUserRoleConstants.Admin;
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return _admin;
    }

    /// <summary>An Admin invites a Recruiter; returns the seat and the raw token from the invitation email.</summary>
    private async Task<(FacilityUserModel Seat, string Token)> InviteSeat(string email)
    {
        SignInAs(Admin().Id);
        var seat = await FacilityUsers().Invite(new InviteFacilityUserModel
        {
            FirstName = "New",
            LastName = "Recruiter",
            Email = email,
            Role = FacilityUserRoleConstants.Recruiter,
        });
        SignOut();
        context.ChangeTracker.Clear();
        return (seat, _delivery.Invitations.Single(x => x.Email == email).Token);
    }

    /// <summary>Moves every token's creation time back, to step outside the reissue window.</summary>
    private void AgeEveryToken(TimeSpan by)
    {
        // CreatedTimestamp has a protected setter on the audit base; EF can still write it.
        foreach (var row in context.PasswordResetToken.AsTracking())
            context.Entry(row).Property(x => x.CreatedTimestamp).CurrentValue = row.CreatedTimestamp - by;
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }
}
