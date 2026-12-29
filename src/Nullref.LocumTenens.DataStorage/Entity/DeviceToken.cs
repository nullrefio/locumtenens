namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One installation of a client that can receive push notifications, owned by whichever
/// login-able account registered it.
/// </summary>
/// <remarks>
/// <para>
/// The pair of nullable foreign keys is an exclusive arc, exactly as <see cref="Party"/> uses: a
/// live row has exactly one of them set. It is deliberately <i>not</i> modeled through
/// <see cref="Party"/> even though that is the other "either account type" table — a party is a
/// messaging <i>identity</i> that outlives the account it belonged to, whereas a device token is a
/// credential that must die with the account.
/// </para>
/// <para>
/// <see cref="Token"/> is the registration token the transport issues (FCM/APNs/Web Push), not
/// something this system mints. Those rotate: the same browser or device can present a new token
/// at any time, and a token can be reassigned to a different install. The unique index on
/// <see cref="Token"/> plus the upsert in <c>DeviceTokenService.RegisterDevice</c> is what keeps
/// one token pointing at one account.
/// </para>
/// </remarks>
public class DeviceToken : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        /// <summary>
        /// FCM registration tokens run to roughly 200 characters today and APNs tokens to 64, but
        /// both are documented as variable-length and have grown before, so this is sized well
        /// past either rather than to today's observed maximum.
        /// </summary>
        public const int Token = 500;

        public const int DeviceName = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Indexed(name: "DeviceTokenClinicianId", columnIndex: 0)]
    // "Every live install for this account" — what the dispatcher resolves before sending.
    [Indexed(name: "DeviceTokenClinicianIdIsActive", columnIndex: 0)]
    public Guid? ClinicianId { get; set; }

    [Indexed(name: "DeviceTokenFacilityUserId", columnIndex: 0)]
    [Indexed(name: "DeviceTokenFacilityUserIdIsActive", columnIndex: 0)]
    public Guid? FacilityUserId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Token)]
    [Indexed(isUnique: true)]
    [Indexed(isUnique: true)]
    public string Token { get; set; }

    [Required]
    [EnumConstraint(typeof(DevicePlatformConstants))]
    public DevicePlatformConstants Platform { get; set; }

    /// <summary>Free text from the client, e.g. "Chrome on Windows" — for a "your devices" list only.</summary>
    [MaxLength(MaxLengthValues.DeviceName)]
    public string? DeviceName { get; set; }

    /// <summary>
    /// Refreshed every time the client re-registers, which it does on each launch. A dispatcher can
    /// use this to prune installs that have not been seen in months rather than sending to them
    /// forever.
    /// </summary>
    [Required]
    public DateTime LastSeenTimestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Cleared rather than deleted when the transport reports the token is gone, so a later
    /// re-registration of the same token is an update rather than a unique-index violation.
    /// </summary>
    [Required]
    [Indexed(name: "DeviceTokenClinicianIdIsActive", columnIndex: 1)]
    [Indexed(name: "DeviceTokenFacilityUserIdIsActive", columnIndex: 1)]
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual Clinician? Clinician { get; set; }
    public virtual FacilityUser? FacilityUser { get; set; }
}
