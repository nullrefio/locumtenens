using Microsoft.Extensions.Logging;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;

public interface IPasswordService
{
    [CommandMethod]
    Task RequestReset(ForgotPasswordModel model);
    [CommandMethod]
    Task Reset(ResetPasswordModel model);
}

/// <summary>
/// Resetting a forgotten password, and — through the same token — accepting a facility seat
/// invitation. Both login-able account types go through here.
/// </summary>
/// <remarks>
/// <para>
/// One service rather than a method on each of <c>ClinicianService</c> and
/// <c>FacilityUserService</c>: the two tables differ only in which foreign key the token carries,
/// and token handling is exactly the kind of code that must not exist in two slightly-diverging
/// copies. Neither method takes an account kind, because the address is the only thing the caller
/// knows: <see cref="RequestReset"/> looks in both tables and
/// <see cref="Reset"/> reads the account off the token it was handed.
/// </para>
/// <para>
/// Nothing here reveals whether an account exists. <see cref="RequestReset"/> answers a known and
/// an unknown address identically, and <see cref="Reset"/> gives the same failure for a
/// token that is unknown, expired, already spent, or issued to a different address — each
/// distinguishable failure is an oracle somebody can query.
/// </para>
/// <para>
/// Changing a password while signed in is not here. It stays on <c>ClinicianService</c> and
/// <c>FacilityUserService</c> where it already is, because it needs the current password rather
/// than a token and has nothing in common with this beyond the word "password".
/// </para>
/// </remarks>
[ScopedLifetime]
public class PasswordService : ServiceBase, IPasswordService
{
    /// <summary>
    /// Short on purpose. A reset link is a bearer credential sitting in an inbox; an hour is long
    /// enough to walk to a computer and short enough that an old email is not a way in. An
    /// invitation is minted by <c>FacilityUserService</c> with a much longer life, for reasons that
    /// are explained there.
    /// </summary>
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(1);

    /// <summary>
    /// Asking twice in quick succession leaves the outstanding token standing instead of minting
    /// another, so hammering the endpoint cannot fill the table or bury the real link under a dozen
    /// newer ones in the recipient's inbox.
    /// </summary>
    private static readonly TimeSpan ReissueWindow = TimeSpan.FromMinutes(1);

    private readonly IPasswordResetDelivery _delivery;

    public PasswordService(IServiceConfiguration serviceConfiguration, IPasswordResetDelivery delivery)
        : base(serviceConfiguration)
    {
        _delivery = delivery.ThrowIfArgumentNull();
    }

    /// <summary>
    /// Starts a reset. Completes the same way whether or not the address is on file.
    /// </summary>
    /// <remarks>
    /// An address can hold a clinician account and a facility seat at once — the two tables have
    /// separate unique indexes and neither registration consults the other — so this mints a token
    /// for every active account that answers to it. Picking one and silently ignoring the other
    /// would leave somebody permanently unable to reset the account the coin did not land on.
    /// </remarks>
    public async Task RequestReset(ForgotPasswordModel model)
    {
        model.Validate();

        var email = Normalize(model.Email);
        var accounts = await FindAccountsByEmail(email);
        var now = _dateService.CurrentDate;
        var pending = new List<(AccountRef Account, string RawToken, DateTime ExpiresAt)>();

        foreach (var account in accounts)
        {
            // An inactive account is either a deactivated seat or an invitation nobody has taken up.
            // Neither may mint a reset token: redeeming one is what turns an invited seat on, so a
            // deactivated seat that could ask for a link could let itself back in.
            if (!account.IsActive) continue;

            var outstanding = await OutstandingTokens(account)
                .OrderByDescending(x => x.CreatedTimestamp)
                .FirstOrDefaultAsync();

            if (outstanding is not null && now - outstanding.CreatedTimestamp < ReissueWindow)
            {
                _logger.LogInformation(
                    "Password reset for {AccountKind} {AccountId} re-requested inside the reissue "
                        + "window; the outstanding token stands.",
                    account.Kind,
                    account.Id);
                continue;
            }

            foreach (var token in await OutstandingTokens(account).ToListAsync())
                token.ConsumedTimestamp = now;

            var rawToken = SecureToken.Generate();
            var expiresAt = now.Add(TokenLifetime);

            _context.PasswordResetToken.Add(new DbEntity.PasswordResetToken
            {
                ClinicianId = account.Kind == AccountKind.Clinician ? account.Id : null,
                FacilityUserId = account.Kind == AccountKind.FacilityUser ? account.Id : null,
                TokenHash = SecureToken.Hash(rawToken),
                ExpiresAt = expiresAt,
                IsInvitation = false,
            });

            pending.Add((account, rawToken, expiresAt));
        }

        if (pending.Count == 0)
        {
            _logger.LogInformation(
                "Password reset requested for an address with no account able to receive one. "
                    + "Responding as though it succeeded.");
            return;
        }

        await _context.SaveChangesAsync();

        // Delivery is last and its failure is not the caller's problem: the rows are committed, so a
        // transient mail outage means "ask again", not "the reset is now in an unknown state".
        foreach (var (account, rawToken, expiresAt) in pending)
            await _delivery.SendResetToken(account.Email, account.DisplayName, rawToken, expiresAt);
    }

    /// <summary>
    /// Spends a token: sets the new password, and — when the token was an invitation — turns the
    /// seat on and stamps when it was accepted.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Activation happens only for an invitation, which is what <c>PasswordResetToken.IsInvitation</c>
    /// is for. A plain reset never activates anything: a deactivated seat holding a link from before
    /// it was switched off must not be able to resurrect itself, and <c>DeleteFacilityUser</c>
    /// consumes those links for the same reason.
    /// </para>
    /// <para>
    /// Redeeming consumes this token and every other live one the account holds, so a reset started
    /// by an attacker and a reset started by the owner cannot both stay open.
    /// </para>
    /// </remarks>
    public async Task Reset(ResetPasswordModel model)
    {
        model.Validate();

        var tokenHash = SecureToken.Hash(model.Token);
        var now = _dateService.CurrentDate;

        var entity = await _context.PasswordResetToken
            .FirstOrDefaultAsync(x => x.TokenHash == tokenHash);

        if (entity is null || entity.ConsumedTimestamp is not null || entity.ExpiresAt <= now)
            throw new UnauthorizedException();

        var account = await FindAccountByToken(entity);
        var email = Normalize(model.Email);

        // The address on the form has to be the address the token was issued to. Without this a
        // token is a bare capability, and a leaked one resets whichever account it belongs to with
        // no further knowledge required.
        if (account is null
            || !string.Equals(account.Email.Trim(), email, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedException();
        }

        if (!account.IsActive && !entity.IsInvitation)
            throw new UnauthorizedException();

        account.SetPasswordHash(PasswordHasher.Hash(model.NewPassword));

        if (entity.IsInvitation)
            account.Accept(now);

        entity.ConsumedTimestamp = now;

        foreach (var sibling in await OutstandingTokens(account).ToListAsync())
            sibling.ConsumedTimestamp = now;

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "{AccountKind} {AccountId} redeemed a {TokenKind} token.",
            account.Kind,
            account.Id,
            entity.IsInvitation ? "seat invitation" : "password reset");
    }

    private IQueryable<DbEntity.PasswordResetToken> OutstandingTokens(AccountRef account)
    {
        var accountId = account.Id;

        return account.Kind == AccountKind.Clinician
            ? _context.PasswordResetToken.Where(x => x.ClinicianId == accountId && x.ConsumedTimestamp == null)
            : _context.PasswordResetToken.Where(x => x.FacilityUserId == accountId && x.ConsumedTimestamp == null);
    }

    /// <summary>
    /// Every account answering to <paramref name="email"/>, tracked so the caller can write to it.
    /// </summary>
    private async Task<List<AccountRef>> FindAccountsByEmail(string email)
    {
        var accounts = new List<AccountRef>();

        var clinician = await _context.Clinician.FirstOrDefaultAsync(x => x.Email == email);
        if (clinician is not null) accounts.Add(Accessor(clinician));

        var facilityUser = await _context.FacilityUser.FirstOrDefaultAsync(x => x.Email == email);
        if (facilityUser is not null) accounts.Add(Accessor(facilityUser));

        return accounts;
    }

    /// <summary>
    /// The account a token was issued to. <c>PasswordResetToken</c> is an exclusive arc, so exactly
    /// one of the two keys is set on a live row; a row with neither is a token whose account has been
    /// deleted out from under it, and the caller turns that into the same generic failure everything
    /// else here produces.
    /// </summary>
    private async Task<AccountRef?> FindAccountByToken(DbEntity.PasswordResetToken entity)
    {
        if (entity.ClinicianId is { } clinicianId)
        {
            var clinician = await _context.Clinician.FirstOrDefaultAsync(x => x.Id == clinicianId);
            return clinician is null ? null : Accessor(clinician);
        }

        if (entity.FacilityUserId is { } facilityUserId)
        {
            var facilityUser = await _context.FacilityUser.FirstOrDefaultAsync(x => x.Id == facilityUserId);
            return facilityUser is null ? null : Accessor(facilityUser);
        }

        return null;
    }

    private static AccountRef Accessor(DbEntity.Clinician entity)
        => new(
            AccountKind.Clinician,
            entity.Id,
            entity.Email,
            $"{entity.FirstName} {entity.LastName}".Trim(),
            entity.IsActive,
            hash => entity.PasswordHash = hash,
            // A clinician account is never invited — nothing mints an invitation token against this
            // table — so this exists to keep the two branches one shape rather than to be called.
            _ => entity.IsActive = true);

    private static AccountRef Accessor(DbEntity.FacilityUser entity)
        => new(
            AccountKind.FacilityUser,
            entity.Id,
            entity.Email,
            $"{entity.FirstName} {entity.LastName}".Trim(),
            entity.IsActive,
            hash => entity.PasswordHash = hash,
            acceptedAt =>
            {
                entity.IsActive = true;
                entity.AcceptedTimestamp ??= acceptedAt;
            });

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();

    private enum AccountKind
    {
        Clinician,
        FacilityUser,
    }

    /// <summary>
    /// A read-only view over whichever tracked account entity is in play, plus the two mutations this
    /// service performs on it. Carrying the writes as delegates is what lets every method above be
    /// written once instead of twice — the two entities share no base type or interface that exposes
    /// <c>PasswordHash</c>, and giving them one for this would put an authentication concern into the
    /// entity model.
    /// </summary>
    private sealed record AccountRef(
        AccountKind Kind,
        Guid Id,
        string Email,
        string DisplayName,
        bool IsActive,
        Action<string> SetPasswordHash,
        Action<DateTime> Accept);
}
