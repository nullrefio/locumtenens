using Microsoft.Extensions.Logging;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Services;

/// <summary>
/// The seam between "something happened that a person should be told about" and whatever actually
/// delivers it.
/// </summary>
/// <remarks>
/// Callers name an <i>account</i>, never a device. Which installs exist, which are still live and
/// which transport each one needs is this service's business — a caller that had to enumerate
/// device tokens would be re-implementing that policy at every call site, and would quietly stop
/// working the day a second transport is added.
/// </remarks>
public interface INotificationService
{
    Task NotifyClinician(Guid clinicianId, NotificationMessage message);

    Task NotifyFacilityUser(Guid facilityUserId, NotificationMessage message);
}

/// <summary>
/// The default implementation: resolves the recipient and their live device tokens for real, and
/// then <b>logs</b> what would have been sent.
/// </summary>
/// <remarks>
/// <para>
/// <b>Nothing in this solution turns a <see cref="NotificationMessage"/> into an FCM, APNs or Web
/// Push request, and there are no push credentials anywhere in it.</b> Everything on this side of
/// the seam is real — the recipient lookup, the token selection, the decision not to send when
/// there is nothing registered — and the one part that needs credentials this repo does not have is
/// a deliberate no-op that says so in the log.
/// </para>
/// <para>
/// Replacing it means writing a class that implements <see cref="INotificationService"/> and
/// carries <c>[ScopedLifetime]</c>; because DI is attribute discovery
/// (<c>InstallServicesAllAssemblies</c> — there is no installer list to edit), <b>this class must
/// lose its attribute in the same commit</b>, or the container sees two registrations for one
/// interface and whichever was discovered last silently wins.
/// </para>
/// <para>
/// It never throws. A notification is a side effect of an operation the caller has already
/// committed: failing a status change because a push could not be delivered would be the wrong
/// trade every time, which is why the <c>try</c> lives here rather than at every call site.
/// </para>
/// </remarks>
[ScopedLifetime]
public class LoggingNotificationService : ServiceBase, INotificationService
{
    public LoggingNotificationService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public Task NotifyClinician(Guid clinicianId, NotificationMessage message)
        => Dispatch(
            () => _context.Clinician.AsNoTracking().AnyAsync(x => x.Id == clinicianId),
            _context.DeviceToken.Where(x => x.ClinicianId == clinicianId),
            $"clinician {clinicianId}",
            message);

    public Task NotifyFacilityUser(Guid facilityUserId, NotificationMessage message)
        => Dispatch(
            () => _context.FacilityUser.AsNoTracking().AnyAsync(x => x.Id == facilityUserId),
            _context.DeviceToken.Where(x => x.FacilityUserId == facilityUserId),
            $"facility user {facilityUserId}",
            message);

    /// <summary>
    /// Resolves the recipient, reads their live installs and logs the message that would have gone
    /// to them. A recipient who does not exist and a recipient with nothing registered are both
    /// ordinary outcomes, not failures — a brand-new invited seat is the second of those by
    /// definition.
    /// </summary>
    private async Task Dispatch(
        Func<Task<bool>> recipientExists,
        IQueryable<DbEntity.DeviceToken> devices,
        string recipientDescription,
        NotificationMessage message)
    {
        try
        {
            if (!await recipientExists())
            {
                _logger.LogDebug(
                    "Notification {Category} for {Recipient} dropped: no such account.",
                    message.Category,
                    recipientDescription);
                return;
            }

            var tokens = await devices
                .AsNoTracking()
                .Where(x => x.IsActive)
                .Select(x => new { x.Platform, x.Token })
                .ToListAsync();

            if (tokens.Count == 0)
            {
                _logger.LogDebug(
                    "Notification {Category} for {Recipient} dropped: no registered devices.",
                    message.Category,
                    recipientDescription);
                return;
            }

            _logger.LogInformation(
                "Notification {Category} for {Recipient} would be sent to {DeviceCount} device(s) "
                    + "[{Platforms}]: {Title} - {Body}",
                message.Category,
                recipientDescription,
                tokens.Count,
                string.Join(", ", tokens.Select(x => x.Platform).Distinct()),
                message.Title,
                message.Body);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Notification {Category} for {Recipient} failed.",
                message.Category,
                recipientDescription);
        }
    }
}
