namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// The HireHub integration's credentials as a site admin entered them on the Admin screen. A
/// singleton: there is at most one row, because the company has one HireHub integration client.
/// </summary>
/// <remarks>
/// The token is stored <b>encrypted</b> (<c>ISecretProtector</c>, AES-256-GCM keyed from the JWT
/// signing key) and is never returned by the API — the screen only ever sees
/// <see cref="TokenHint"/>. A token stored here overrides <c>Hirehub:ApiToken</c> from
/// configuration; deleting it falls back to the configured one, if any. The row has no foreign
/// keys on purpose: <see cref="SavedByFacilityUserId"/> is a plain id so removing a seat never
/// has to touch the integration's credentials.
/// </remarks>
public class HirehubConnection : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int EncryptedApiToken = 1000;
        public const int TokenHint = 8;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The API token (<c>hh_...</c>), encrypted. Null when only the enabled switch has been saved.</summary>
    [MaxLength(MaxLengthValues.EncryptedApiToken)]
    public string? EncryptedApiToken { get; set; }

    /// <summary>The last four characters of the token, for the screen to show "saved, ending …1a2b".</summary>
    [MaxLength(MaxLengthValues.TokenHint)]
    public string? TokenHint { get; set; }

    /// <summary>The kill switch. While false the sync does nothing even though a token is saved.</summary>
    [Required]
    public bool IsEnabled { get; set; } = true;

    public DateTime? TokenSavedTimestamp { get; set; }

    public Guid? SavedByFacilityUserId { get; set; }
}
