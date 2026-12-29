using Microsoft.Extensions.Logging;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Services;

/// <summary>
/// Delivers a single-use token to the address that has to redeem it — a password reset, or the
/// invitation to a facility seat.
/// </summary>
/// <remarks>
/// A separate seam from <see cref="INotificationService"/> on purpose: these are the two messages in
/// the system that must reach a person who <i>cannot currently sign in</i>, so neither can be
/// delivered by a push to a device that a signed-in session registered. Both carry the raw token,
/// which exists nowhere else — <c>PasswordResetToken</c> stores only its digest — so an
/// implementation that drops it has lost it.
/// </remarks>
public interface IPasswordResetDelivery
{
    Task SendResetToken(string email, string displayName, string token, DateTime expiresAtUtc);

    /// <summary>
    /// The facility seat invitation. Same table, same token, same redemption path as a reset; only
    /// the wording differs, which is exactly why it is a second method rather than a second seam.
    /// </summary>
    Task SendInvitation(string email, string displayName, string facilityName, string token, DateTime expiresAtUtc);
}

/// <summary>
/// The default implementation: writes the link to the log instead of sending an email, because this
/// solution has no mail provider configured.
/// </summary>
/// <remarks>
/// <b>This is not safe to run anywhere real as it stands.</b> A reset token in a log file is a reset
/// token anyone with log access can redeem, which is why both entries are logged at <c>Warning</c>
/// and say so in the message rather than leaving a reader to notice. Replace this class with a real
/// mail sender: implement the interface, carry <c>[ScopedLifetime]</c>, and remove the attribute
/// from this one in the same commit, or attribute-based DI discovery registers both and the last one
/// found wins silently.
/// </remarks>
[ScopedLifetime]
public class LoggingPasswordResetDelivery : LoggerContainer, IPasswordResetDelivery
{
    public LoggingPasswordResetDelivery(ILoggerFactory loggerFactory)
        : base(loggerFactory)
    {
    }

    public Task SendResetToken(string email, string displayName, string token, DateTime expiresAtUtc)
    {
        _logger.LogWarning(
            "NO MAIL PROVIDER CONFIGURED - the password reset token for {Email} ({DisplayName}) is "
                + "being written to the log instead of emailed, which means anyone with log access "
                + "can redeem it. Token: {Token} (expires {ExpiresAtUtc:u}). Replace "
                + "IPasswordResetDelivery before this runs anywhere real.",
            email,
            displayName,
            token,
            expiresAtUtc);

        return Task.CompletedTask;
    }

    public Task SendInvitation(string email, string displayName, string facilityName, string token, DateTime expiresAtUtc)
    {
        _logger.LogWarning(
            "NO MAIL PROVIDER CONFIGURED - the invitation token for {Email} ({DisplayName}) at "
                + "{FacilityName} is being written to the log instead of emailed, which means anyone "
                + "with log access can claim that seat. Token: {Token} (expires {ExpiresAtUtc:u}). "
                + "Replace IPasswordResetDelivery before this runs anywhere real.",
            email,
            displayName,
            facilityName,
            token,
            expiresAtUtc);

        return Task.CompletedTask;
    }
}
