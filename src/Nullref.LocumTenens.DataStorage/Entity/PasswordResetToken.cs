namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A single-use, time-limited grant to set a new password without knowing the old one. The same
/// exclusive-arc shape as <see cref="DeviceToken"/>: one of the two account foreign keys is set on
/// a live row.
/// </summary>
/// <remarks>
/// <b>The raw token is never stored.</b> <see cref="TokenHash"/> holds a SHA-256 digest of it, so a
/// database leak yields no usable reset links — the same reasoning that puts a PBKDF2 digest rather
/// than a password in <see cref="Clinician.PasswordHash"/>. A plain SHA-256 is the right choice
/// here where PBKDF2 is not: the token is 256 bits of cryptographic randomness, so there is no
/// low-entropy secret for a work factor to protect, and verification happens on a request path.
/// </remarks>
public class PasswordResetToken : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        /// <summary>Base64 of a SHA-256 digest is 44 characters; sized with room to change algorithm.</summary>
        public const int TokenHash = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Indexed(name: "PasswordResetTokenClinicianId", columnIndex: 0)]
    // "Does this account already have a live token?" — what stops a forgot-password form being
    // used to spray links.
    [Indexed(name: "PasswordResetTokenClinicianIdExpiresAt", columnIndex: 0)]
    public Guid? ClinicianId { get; set; }

    [Indexed(name: "PasswordResetTokenFacilityUserId", columnIndex: 0)]
    [Indexed(name: "PasswordResetTokenFacilityUserIdExpiresAt", columnIndex: 0)]
    public Guid? FacilityUserId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.TokenHash)]
    [Indexed(isUnique: true)]
    // Redemption is a single seek on the hash, and it has to be unique or two requests could
    // collide into one grant.
    [Indexed(isUnique: true)]
    public string TokenHash { get; set; }

    [Required]
    [Indexed(name: "PasswordResetTokenClinicianIdExpiresAt", columnIndex: 1)]
    [Indexed(name: "PasswordResetTokenFacilityUserIdExpiresAt", columnIndex: 1)]
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Set the moment the token is redeemed. Rows are kept rather than deleted so a second attempt
    /// with the same link is distinguishable from a link that never existed, and so the history is
    /// auditable.
    /// </summary>
    public DateTime? ConsumedTimestamp { get; set; }

    /// <summary>
    /// True when this token was minted by a facility seat invitation rather than a "forgot
    /// password" request. The redemption path is identical; the wording of what gets delivered is
    /// not, and neither is what an unredeemed one means — a stale invitation is a seat nobody ever
    /// took up, which is a thing an admin needs to see.
    /// </summary>
    [Required]
    public bool IsInvitation { get; set; }

    // Navigation properties
    public virtual Clinician? Clinician { get; set; }
    public virtual FacilityUser? FacilityUser { get; set; }
}
