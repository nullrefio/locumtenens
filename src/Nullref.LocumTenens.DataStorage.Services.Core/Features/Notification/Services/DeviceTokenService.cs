using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Services;

public interface IDeviceTokenService
{
    [CommandMethod]
    Task<DeviceTokenModel> RegisterDevice(RegisterDeviceTokenModel model);
    [QueryMethod]
    Task<ListItemsModel<DeviceTokenModel>> GetDevices();
    [CommandMethod]
    Task UnregisterDevice(string token);
}

/// <summary>
/// Push registration for both login-able account types, in one service and one controller.
/// </summary>
/// <remarks>
/// One service rather than a clinician-side and a facility-side copy, for the same reason the
/// message surface is shared: the bearer token carries only a user key, and which of the two tables
/// it belongs to is a detail this layer resolves once rather than something every caller has to
/// know. The caller is <c>_userContextService.UserId</c> and never an argument.
/// </remarks>
[ScopedLifetime]
public class DeviceTokenService : ServiceBase, IDeviceTokenService
{
    /// <summary>
    /// An account with more than this many live installs is almost certainly a client bug
    /// re-registering with a fresh token every launch, not somebody with twelve browsers.
    /// </summary>
    private const int MaxActiveDevicesPerAccount = 12;

    public DeviceTokenService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    /// <summary>
    /// Registers or refreshes one install. Idempotent by design — clients call it on every launch,
    /// and a token that has not changed simply has its last-seen stamp moved.
    /// </summary>
    /// <remarks>
    /// The row is matched on the token rather than on (account, token), because the transport can
    /// hand the same registration token to a different account on the same browser: sign out, sign
    /// in as someone else, and the token is unchanged. Re-pointing the existing row is what stops
    /// the previous account from carrying on receiving that browser's pushes, and it is also what
    /// keeps the unique index on <c>DeviceToken.Token</c> satisfied.
    /// </remarks>
    public async Task<DeviceTokenModel> RegisterDevice(RegisterDeviceTokenModel model)
    {
        model.Validate();

        var account = await GetCallerAccount();

        var entity = await _context.DeviceToken.FirstOrDefaultAsync(x => x.Token == model.Token);

        if (entity is null)
        {
            entity = new DbEntity.DeviceToken { Token = model.Token };
            _context.DeviceToken.Add(entity);
        }

        entity.ClinicianId = account.ClinicianId;
        entity.FacilityUserId = account.FacilityUserId;
        entity.Platform = model.Platform;
        entity.DeviceName = model.DeviceName;
        entity.LastSeenTimestamp = _dateService.CurrentDate;
        entity.IsActive = true;

        await _context.SaveChangesAsync();
        await PruneStaleDevices(account, keepDeviceTokenId: entity.Id);

        return entity.ToModel();
    }

    /// <summary>The caller's own installs, most recently seen first. Deactivated ones included.</summary>
    public async Task<ListItemsModel<DeviceTokenModel>> GetDevices()
    {
        var account = await GetCallerAccount();

        var items = await AccountDevices(account)
            .AsNoTracking()
            .OrderByDescending(x => x.LastSeenTimestamp)
            .ToListAsync();

        return items
            .Select(x => x.ToModel())
            .ToListModel(new SearchCriteriaModel());
    }

    /// <summary>
    /// Turns one install off. A caller may only unregister a token registered to their own account —
    /// otherwise knowing a token would be enough to silence somebody else's browser.
    /// </summary>
    public async Task UnregisterDevice(string token)
    {
        var account = await GetCallerAccount();

        if (string.IsNullOrWhiteSpace(token))
            throw new EntityNotFoundException(nameof(_context.DeviceToken));

        var trimmed = token.Trim();

        var entity = await _context.DeviceToken
            .FirstOrDefaultAsync(x => x.Token == trimmed)
            .ThrowIfNotFoundAsync(nameof(_context.DeviceToken));

        if (entity.ClinicianId != account.ClinicianId || entity.FacilityUserId != account.FacilityUserId)
            throw new ForbiddenException();

        // Deactivated rather than deleted: the transport may hand the same token back on the next
        // launch, and an update is cheaper than a delete plus an insert that has to dodge the
        // unique index.
        entity.IsActive = false;
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// Trims the oldest live installs back to <see cref="MaxActiveDevicesPerAccount"/>.
    /// </summary>
    /// <remarks>
    /// The install that just registered is excluded from the candidates rather than merely being
    /// first in the sort. <c>LastSeenTimestamp</c> has millisecond-or-worse resolution, so several
    /// registrations inside one tick sort arbitrarily against each other — ordering alone would
    /// occasionally deactivate the very device that just asked to be registered.
    /// </remarks>
    private async Task PruneStaleDevices(AccountRef account, Guid keepDeviceTokenId)
    {
        var stale = await AccountDevices(account)
            .Where(x => x.IsActive && x.Id != keepDeviceTokenId)
            .OrderByDescending(x => x.LastSeenTimestamp)
            .Skip(MaxActiveDevicesPerAccount - 1)
            .ToListAsync();

        if (stale.Count == 0) return;

        foreach (var entity in stale)
            entity.IsActive = false;

        await _context.SaveChangesAsync();
    }

    private IQueryable<DbEntity.DeviceToken> AccountDevices(AccountRef account)
        => account.ClinicianId is { } clinicianId
            ? _context.DeviceToken.Where(x => x.ClinicianId == clinicianId)
            : _context.DeviceToken.Where(x => x.FacilityUserId == account.FacilityUserId);

    /// <summary>
    /// Turns the key on the bearer token into whichever account it belongs to. A key matching
    /// neither table is a token for an account that has since gone, which is a 401 in substance even
    /// though the signature still verifies.
    /// </summary>
    private async Task<AccountRef> GetCallerAccount()
    {
        var callerUserId = _userContextService.UserId;

        if (await _context.Clinician.AsNoTracking().AnyAsync(x => x.Id == callerUserId))
            return new AccountRef(callerUserId, null);

        if (await _context.FacilityUser.AsNoTracking().AnyAsync(x => x.Id == callerUserId))
            return new AccountRef(null, callerUserId);

        throw new UnauthorizedException();
    }

    /// <summary>
    /// The exclusive arc <c>DeviceToken</c> stores, in the shape the queries above want: exactly one
    /// of the two is set, and the pair is compared as a unit so a row cannot be claimed by matching
    /// only the half that happens to be null.
    /// </summary>
    private sealed record AccountRef(Guid? ClinicianId, Guid? FacilityUserId);
}
