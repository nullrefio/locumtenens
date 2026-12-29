using Microsoft.Extensions.Logging;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Services;

public interface IFacilityUserService
{
    [CommandMethod]
    Task<TokenResultModel> Register(RegisterFacilityUserModel model);
    [CommandMethod]
    Task<TokenResultModel> Login(LoginModel model);
    [QueryMethod]
    Task<FacilityUserModel> GetProfile();
    [CommandMethod]
    Task<FacilityUserModel> UpdateProfile(UpdateFacilityUserModel model);
    [CommandMethod]
    Task ChangePassword(ChangePasswordModel model);
    [QueryMethod]
    Task<ListItemsModel<FacilityContactModel>> GetFacilityContacts(Guid facilityId);

    [CommandMethod]
    Task<FacilityUserModel> Invite(InviteFacilityUserModel model);
    [QueryMethod]
    Task<ListItemsModel<FacilityUserModel>> GetSeats();
    [CommandMethod]
    Task<FacilityUserModel> UpdateRole(Guid facilityUserId, UpdateFacilityUserRoleModel model);
    [CommandMethod]
    Task Delete(Guid facilityUserId);
}

/// <summary>
/// The facility user's own account, and the seats at their facility. Mirrors
/// <c>ClinicianService</c>'s shape exactly for the account half — same self-only rule, same email
/// normalization, same single failure message on login — so there is one authentication story in
/// this codebase rather than two subtly different ones.
/// </summary>
/// <remarks>
/// <para>
/// Two authorization rules run here and they answer different questions. The profile surface
/// (<see cref="GetProfile"/>, <see cref="UpdateProfile"/>, <see cref="ChangePassword"/>) is
/// <b>self-only</b>: it takes no id at all, because the caller is
/// <c>_userContextService.UserId</c>. The seat surface
/// (<see cref="GetSeats"/>, <see cref="Invite"/>,
/// <see cref="UpdateRole"/>, <see cref="Delete"/>) is
/// <b>facility-scoped</b>: every seat may read the list, and only an active
/// <c>Admin</c> may change it.
/// </para>
/// <para>
/// Admin-only is enforced here rather than by an attribute because the bearer token has no such
/// claim — <c>TokenService</c> issues <c>clinician</c> or <c>facility</c> and nothing finer, so a
/// <c>Recruiter</c> reaches the controller and is refused by <see cref="GetCallerAdmin"/>. That is
/// the right place for it: the rule is about the row being written, not the route being called, and
/// a role baked into a token issued an hour ago is a role that survives being revoked.
/// </para>
/// </remarks>
[ScopedLifetime]
public class FacilityUserService : ServiceBase, IFacilityUserService
{
    /// <summary>
    /// How long an invitation stands. Far longer than the hour <c>PasswordService</c> gives a reset
    /// link, and for the opposite reason: a reset is asked for by somebody already sitting at a
    /// computer, while an invitation arrives unannounced in the inbox of a person who may be on
    /// service for the rest of the week. It is still an expiring, single-use grant.
    /// </summary>
    private static readonly TimeSpan InviteTokenLifetime = TimeSpan.FromDays(7);

    private readonly INotificationService _notificationService;
    private readonly ITokenService _tokenService;
    private readonly IPasswordResetDelivery _delivery;

    public FacilityUserService(
        IServiceConfiguration serviceConfiguration,
        INotificationService notificationService,
        ITokenService tokenService,
        IPasswordResetDelivery delivery)
        : base(serviceConfiguration)
    {
        _notificationService = notificationService.ThrowIfArgumentNull();
        _tokenService = tokenService.ThrowIfArgumentNull();
        _delivery = delivery.ThrowIfArgumentNull();
    }

    /// <summary>
    /// Creates the organization and its first user in one transaction, and gives the user their
    /// messaging identity immediately — a clinician addresses a facility user by party id, so a
    /// party created lazily on first send would never exist in time to receive the first message.
    /// </summary>
    /// <remarks>
    /// The founding seat is an <see cref="FacilityUserRoleConstants.Admin"/>, decided here and never
    /// read from the request. Somebody has to be able to invite the second person, and this is the
    /// only seat that can be created without an admin already existing to authorize it.
    /// </remarks>
    public async Task<TokenResultModel> Register(RegisterFacilityUserModel model)
    {
        model.Validate();

        var email = Normalize(model.Email);

        await _context.FacilityUser
            .AsNoTracking()
            .AnyAsync(x => x.Email == email)
            .ThrowIfExistsAsync("An account with that email address already exists.");

        var facility = new DbEntity.Facility
        {
            Name = model.FacilityName,
            Slug = await UniqueFacilitySlug(model.FacilityName),
            City = model.FacilityCity,
            StateId = model.FacilityStateId,
            Setting = model.FacilitySetting,
            IsActive = true,
        };
        _context.Facility.Add(facility);

        var entity = new DbEntity.FacilityUser
        {
            FirstName = model.FirstName,
            LastName = model.LastName,
            Email = email,
            PasswordHash = PasswordHasher.Hash(model.Password),
            FacilityId = facility.Id,
            Role = FacilityUserRoleConstants.Admin,
            JobTitle = model.JobTitle,
            PhoneOffice = model.PhoneOffice,
            City = model.FacilityCity,
            StateId = model.FacilityStateId,
            IsActive = true,
        };
        _context.FacilityUser.Add(entity);
        _context.Party.Add(new DbEntity.Party { FacilityUserId = entity.Id });

        await _context.SaveChangesAsync();

        return IssueToken(entity);
    }

    public async Task<TokenResultModel> Login(LoginModel model)
    {
        model.Validate();

        var entity = await LoadByEmail(model.Email);

        // The IsActive test is what keeps an invited seat that has not redeemed its link out, as
        // well as one an admin has switched off: both are rows with a password hash that must not
        // open a session. It shares the single failure message for the usual reason.
        if (entity is null || !entity.IsActive || !PasswordHasher.Verify(model.Password, entity.PasswordHash))
            throw new UnauthorizedException();

        entity.LastLoginTimestamp = _dateService.CurrentDate;
        await _context.SaveChangesAsync();

        return IssueToken(entity);
    }

    public async Task<FacilityUserModel> GetProfile()
    {
        return await _context.FacilityUser
            .AsNoTracking()
            .WithProfileIncludes()
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId)
            .ThrowIfNotFoundAsync(nameof(_context.FacilityUser))
            .ReturnAsync(x => x.ToModel());
    }

    public async Task<FacilityUserModel> UpdateProfile(UpdateFacilityUserModel model)
    {
        model.Validate();

        var entity = await _context.FacilityUser
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId)
            .ThrowIfNotFoundAsync(nameof(_context.FacilityUser));

        entity.FirstName = model.FirstName;
        entity.LastName = model.LastName;
        entity.JobTitle = model.JobTitle;
        entity.City = model.City;
        entity.StateId = model.StateId;
        entity.PostalCode = model.PostalCode;
        entity.PhoneOffice = model.PhoneOffice;
        entity.PhoneMobile = model.PhoneMobile;

        // Role is deliberately absent from the update model: a seat that could edit its own role
        // would make Viewer a suggestion rather than a rule.
        await _context.SaveChangesAsync();

        return await GetProfile();
    }

    public async Task ChangePassword(ChangePasswordModel model)
    {
        model.Validate();

        var entity = await _context.FacilityUser
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId)
            .ThrowIfNotFoundAsync(nameof(_context.FacilityUser));

        if (!PasswordHasher.Verify(model.CurrentPassword, entity.PasswordHash))
            throw new UnauthorizedException();

        entity.PasswordHash = PasswordHasher.Hash(model.NewPassword);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// The people at a facility a clinician may start a conversation with. Anonymous callers get
    /// nothing useful out of this beyond names and party ids — no email, no direct line — because
    /// the point is to address a message through the platform, not to hand out a contact list.
    /// </summary>
    public async Task<ListItemsModel<FacilityContactModel>> GetFacilityContacts(Guid facilityId)
    {
        return await _context.FacilityUser
            .AsNoTracking()
            .WithProfileIncludes()
            .Where(x => x.FacilityId == facilityId && x.IsActive)
            .OrderBy(x => x.CreatedTimestamp)
            .Mapper(new SearchCriteriaModel(), x => x.ToContactModel())
            .ToListModel(_context);
    }

    /// <summary>
    /// Adds a seat to the caller's own facility. The row is created <b>inactive</b> with a
    /// single-use <see cref="DbEntity.PasswordResetToken"/> carrying
    /// <c>IsInvitation = true</c>; redeeming that token through <c>PasswordService.Reset</c>
    /// is what sets the person's password, turns the seat on and stamps
    /// <c>AcceptedTimestamp</c> — and it is the only way this seat ever signs in.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The token is the <i>existing</i> reset token: same table, same <c>SecureToken</c> pair, same
    /// never-store-the-raw-value rule. A second token mechanism would be a second place to get
    /// expiry, single use and hashing wrong, and the flag on the row is enough to tell the two
    /// apart where the wording differs. Only the lifetime differs
    /// (<see cref="InviteTokenLifetime"/>).
    /// </para>
    /// <para>
    /// The link travels by <see cref="IPasswordResetDelivery"/>, the one seam built for a person who
    /// cannot sign in. The notification alongside it is a courtesy copy for somebody who already has
    /// a session open somewhere; a brand-new seat has nothing registered, so it usually resolves to
    /// nothing, which is an ordinary outcome rather than a failure.
    /// </para>
    /// <para>
    /// An address that already holds a seat is a 409 rather than a silent re-invitation. Emails are
    /// unique across the whole table, so quietly re-inviting would either be a no-op the admin reads
    /// as success or a way to probe which addresses hold an account.
    /// </para>
    /// </remarks>
    public async Task<FacilityUserModel> Invite(InviteFacilityUserModel model)
    {
        model.Validate();

        var admin = await GetCallerAdmin();
        var email = Normalize(model.Email);

        await _context.FacilityUser
            .AsNoTracking()
            .AnyAsync(x => x.Email == email)
            .ThrowIfExistsAsync("An account with that email address already exists.");

        var now = _dateService.CurrentDate;

        var entity = new DbEntity.FacilityUser
        {
            FirstName = model.FirstName,
            LastName = model.LastName,
            Email = email,
            // PasswordHash is required and nobody has chosen one yet, so the seat gets the digest of
            // 256 bits of randomness that is thrown away unread: there is no password to guess, and
            // no empty-string hash sitting in the table waiting to be matched.
            PasswordHash = PasswordHasher.Hash(SecureToken.Generate()),
            FacilityId = admin.FacilityId,
            Role = model.Role,
            JobTitle = model.JobTitle,
            PhoneOffice = model.PhoneOffice,
            IsActive = false,
            InvitedTimestamp = now,
        };

        _context.FacilityUser.Add(entity);

        // The messaging identity is created with the seat, exactly as registration does it, so the
        // person can be addressed the moment they accept rather than after their first send.
        _context.Party.Add(new DbEntity.Party { FacilityUserId = entity.Id });

        var rawToken = SecureToken.Generate();
        var expiresAt = now.Add(InviteTokenLifetime);

        _context.PasswordResetToken.Add(new DbEntity.PasswordResetToken
        {
            FacilityUserId = entity.Id,
            TokenHash = SecureToken.Hash(rawToken),
            ExpiresAt = expiresAt,
            IsInvitation = true,
        });

        await _context.SaveChangesAsync();

        // Delivery is last and its failure is not the caller's problem, the same order
        // PasswordService.RequestReset uses: the rows are committed, so a mail outage means "send
        // it again", not "the invitation is in an unknown state".
        await _delivery.SendInvitation(
            entity.Email,
            $"{entity.FirstName} {entity.LastName}".Trim(),
            admin.Facility.Name,
            rawToken,
            expiresAt);

        await _notificationService.NotifyFacilityUser(entity.Id, new NotificationMessage
        {
            Category = NotificationCategoryConstants.FacilitySeatInvite,
            Title = $"You have been invited to {admin.Facility.Name}",
            Body = $"{admin.FirstName} {admin.LastName} added you as a {model.Role}. "
                + "Check your email for the link that sets your password.",
            Data =
            {
                ["facilityUserId"] = entity.Id.ToString(),
                ["facilityId"] = entity.FacilityId.ToString(),
                ["role"] = entity.Role.ToString(),
            },
        });

        _logger.LogInformation(
            "Facility user {AdminId} invited {InvitedId} to facility {FacilityId} as {Role}.",
            admin.Id,
            entity.Id,
            entity.FacilityId,
            entity.Role);

        return await LoadFacilityUser(entity.Id);
    }

    /// <summary>
    /// Every seat at the caller's facility — every role, active and inactive — active first, then
    /// admins before the rest.
    /// </summary>
    /// <remarks>
    /// Open to every role, <see cref="FacilityUserRoleConstants.Viewer"/> included: knowing who your
    /// colleagues are is not a privilege, and this list is what a client needs to address a message
    /// or read who moved an application. It is deliberately a different read from
    /// <see cref="GetFacilityContacts"/>, which is the anonymous, active-only, who-can-I-message
    /// view of the same table.
    /// </remarks>
    public async Task<ListItemsModel<FacilityUserModel>> GetSeats()
    {
        var facilityId = (await GetCallerFacilityUser()).FacilityId;

        var items = await _context.FacilityUser
            .AsNoTracking()
            .WithProfileIncludes()
            .Where(x => x.FacilityId == facilityId)
            .OrderByDescending(x => x.IsActive)
            .ThenBy(x => x.Role)
            .ThenBy(x => x.LastName)
            .ThenBy(x => x.FirstName)
            .ToListAsync();

        return items
            .Select(x => x.ToModel())
            .ToListModel(new SearchCriteriaModel());
    }

    /// <summary>
    /// Changes one seat's role. <c>Admin</c> only, and only within the caller's own facility.
    /// </summary>
    /// <remarks>
    /// An admin may change their own role — handing the account over and stepping down to recruiter
    /// is a real thing people do, and there is already a rule that covers the danger. What
    /// <see cref="EnsureFacilityKeepsAnAdmin"/> refuses is the outcome: a facility left holding seats
    /// with nobody able to invite, promote or deactivate anyone, which takes a database edit to undo
    /// because every route that could appoint an admin needs one.
    /// </remarks>
    public async Task<FacilityUserModel> UpdateRole(Guid facilityUserId, UpdateFacilityUserRoleModel model)
    {
        model.Validate();

        var admin = await GetCallerAdmin();
        var entity = await LoadFacilitySeat(facilityUserId, admin.FacilityId);

        if (entity.IsActive
            && entity.Role == FacilityUserRoleConstants.Admin
            && model.Role != FacilityUserRoleConstants.Admin)
        {
            // The seat survives a role change, so "nobody else is left" is a refusal here, not a pass.
            await EnsureFacilityKeepsAnAdmin(entity.FacilityId, entity.Id, seatRemains: true);
        }

        entity.Role = model.Role;
        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Facility user {AdminId} set seat {FacilityUserId} to {Role}.",
            admin.Id,
            entity.Id,
            entity.Role);

        return await LoadFacilityUser(facilityUserId);
    }

    /// <summary>
    /// Removes a seat by switching it off. <c>Admin</c> only, and only within the caller's own
    /// facility.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>This is a deactivation, not a delete.</b> The jobs, templates, interviews and offers the
    /// person created stay attributed to them — a hard delete would either destroy that history or
    /// be blocked by it, and "who posted this" is a question a facility asks about rows years old.
    /// </para>
    /// <para>
    /// An admin cannot switch their own seat off. Leaving is a different decision from removing
    /// somebody, and an admin who could do it in one request is one request from an account nobody
    /// can administer. Because of that rule the caller is always a remaining active admin, so
    /// <see cref="EnsureFacilityKeepsAnAdmin"/> can never actually refuse here; it is called anyway
    /// so that the guarantee does not quietly depend on the self-check above it.
    /// </para>
    /// <para>
    /// It is idempotent: switching off an already-inactive seat is not an error, because a second
    /// click on a stale seat list is not one. It still retires any live tokens, though — a pending
    /// invitation belongs to a seat that is <i>not yet active</i>, so revoking it is exactly this
    /// call on an inactive seat, and the link has to die with it.
    /// </para>
    /// </remarks>
    public async Task Delete(Guid facilityUserId)
    {
        var admin = await GetCallerAdmin();
        var entity = await LoadFacilitySeat(facilityUserId, admin.FacilityId);

        if (entity.Id == admin.Id)
            throw new ForbiddenException();

        if (entity.IsActive && entity.Role == FacilityUserRoleConstants.Admin)
            await EnsureFacilityKeepsAnAdmin(entity.FacilityId, entity.Id);

        var wasActive = entity.IsActive;
        entity.IsActive = false;

        // Every live invitation or reset link this seat holds dies with it. Redeeming an invitation
        // turns the account on (see PasswordService.Reset), so leaving one outstanding would
        // leave a way back in that survives the deactivation.
        var now = _dateService.CurrentDate;
        var outstandingTokens = await _context.PasswordResetToken
            .Where(x => x.FacilityUserId == facilityUserId && x.ConsumedTimestamp == null)
            .ToListAsync();

        foreach (var token in outstandingTokens)
            token.ConsumedTimestamp = now;

        // The push registrations go too: a deactivated seat that kept receiving application and
        // offer notifications would still be reading the facility's pipeline from a phone.
        var devices = await _context.DeviceToken
            .Where(x => x.FacilityUserId == facilityUserId && x.IsActive)
            .ToListAsync();

        foreach (var device in devices)
            device.IsActive = false;

        await _context.SaveChangesAsync();

        if (!wasActive) return;

        _logger.LogInformation(
            "Facility user {AdminId} deactivated seat {FacilityUserId} at facility {FacilityId}.",
            admin.Id,
            entity.Id,
            entity.FacilityId);
    }

    /// <summary>
    /// The read with no caller check, for the methods that have already done their own. Registration
    /// and login use it too, because they run before the request has a caller at all.
    /// </summary>
    private async Task<FacilityUserModel> LoadFacilityUser(Guid facilityUserId)
        => await _context.FacilityUser
            .AsNoTracking()
            .WithProfileIncludes()
            .FirstOrDefaultAsync(x => x.Id == facilityUserId)
            .ThrowIfNotFoundAsync(nameof(_context.FacilityUser))
            .ReturnAsync(x => x.ToModel());

    /// <summary>
    /// One seat at <paramref name="facilityId"/>, tracked. An unknown id is a 404 and another
    /// facility's seat is a 403 — the same pair of answers the job and interview surfaces give a
    /// guessed id.
    /// </summary>
    private async Task<DbEntity.FacilityUser> LoadFacilitySeat(Guid facilityUserId, Guid facilityId)
    {
        var entity = await _context.FacilityUser
            .FirstOrDefaultAsync(x => x.Id == facilityUserId)
            .ThrowIfNotFoundAsync(nameof(_context.FacilityUser));

        if (entity.FacilityId != facilityId)
            throw new ForbiddenException();

        return entity;
    }

    /// <summary>
    /// Refuses a change that would leave a facility holding seats but no active
    /// <see cref="FacilityUserRoleConstants.Admin"/>.
    /// </summary>
    /// <remarks>
    /// A facility whose <i>last</i> seat is going is not that case and is allowed: there is nobody
    /// left to lock out. A role change is different — <paramref name="seatRemains"/> is
    /// <c>true</c> there, because the seat stays and would be left holding no Admin.
    /// <paramref name="excludedFacilityUserId"/> is the seat being changed — it is
    /// excluded rather than re-read because the change is not saved yet.
    /// </remarks>
    private async Task EnsureFacilityKeepsAnAdmin(Guid facilityId, Guid excludedFacilityUserId, bool seatRemains = false)
    {
        var remainingRoles = await _context.FacilityUser
            .AsNoTracking()
            .Where(x => x.FacilityId == facilityId && x.Id != excludedFacilityUserId && x.IsActive)
            .Select(x => x.Role)
            .ToListAsync();

        if (remainingRoles.Count == 0 && !seatRemains) return;

        if (!remainingRoles.Contains(FacilityUserRoleConstants.Admin))
            throw new ForbiddenException();
    }

    /// <summary>
    /// The caller's own seat, resolved from <c>_userContextService.UserId</c> rather than an
    /// argument — the facility a seat route acts on is never taken from the request, so a client
    /// cannot read or edit another facility's roster by naming it.
    /// </summary>
    private async Task<DbEntity.FacilityUser> GetCallerFacilityUser()
    {
        var callerUserId = _userContextService.UserId;

        var entity = await _context.FacilityUser
            .AsNoTracking()
            .Include(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == callerUserId);

        // A clinician's token on a facility route is already a 403 at the controller; this covers a
        // facility token whose seat has since gone.
        return entity ?? throw new ForbiddenException();
    }

    /// <summary>
    /// The caller, checked for the right to manage seats: an <b>active</b>
    /// <see cref="FacilityUserRoleConstants.Admin"/>. Everybody else — a deactivated admin
    /// included — gets a 403.
    /// </summary>
    private async Task<DbEntity.FacilityUser> GetCallerAdmin()
    {
        var entity = await GetCallerFacilityUser();

        if (!entity.IsActive || entity.Role != FacilityUserRoleConstants.Admin)
            throw new ForbiddenException();

        return entity;
    }

    private TokenResultModel IssueToken(DbEntity.FacilityUser entity)
    {
        var (accessToken, expiresAtUtc) = _tokenService.Create(entity.Id, entity.Email, TokenService.FacilityRole);
        return new TokenResultModel
        {
            AccessToken = accessToken,
            ExpiresAtUtc = expiresAtUtc.ToLocalDateTime(),
            Role = TokenService.FacilityRole,
            UserId = entity.Id,
        };
    }

    private async Task<string> UniqueFacilitySlug(string name)
    {
        var baseSlug = SeoSlug.From(name);
        if (string.IsNullOrEmpty(baseSlug)) baseSlug = "facility";

        var slug = baseSlug;
        var suffix = 2;
        while (await _context.Facility.AsNoTracking().AnyAsync(x => x.Slug == slug))
        {
            slug = $"{baseSlug}-{suffix++}";
        }

        return slug;
    }

    private Task<DbEntity.FacilityUser?> LoadByEmail(string email)
    {
        var normalized = Normalize(email);
        return _context.FacilityUser.FirstOrDefaultAsync(x => x.Email == normalized);
    }

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
