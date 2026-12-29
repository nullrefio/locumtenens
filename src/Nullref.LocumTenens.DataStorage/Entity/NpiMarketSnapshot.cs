namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// The last market brief fetched from the NpiData API for one registry specialty and one state
/// (or the whole country when <see cref="State"/> is empty).
/// </summary>
/// <remarks>
/// Derived data: the refresh job is the only writer and a row can be deleted at any time. A page
/// never calls the registry; it reads this row. The upstream brief takes about 17 seconds for a
/// state, so doing that inside a request is not an option. <see cref="Payload"/> is the brief
/// serialized as JSON, kept opaque so a registry schema change cannot break the table.
/// </remarks>
public class NpiMarketSnapshot : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int RegistrySlug = 120;
        public const int State = 2;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.RegistrySlug)]
    public string RegistrySlug { get; set; }

    /// <summary>Two-letter state, or an empty string for the national brief (kept non-null so the unique key has no null).</summary>
    [Required(AllowEmptyStrings = true)]
    [MaxLength(MaxLengthValues.State)]
    public string State { get; set; } = string.Empty;

    /// <summary>The brief as returned by the registry, serialized as JSON.</summary>
    [Required]
    [MaxLengthUnbounded]
    public string Payload { get; set; }

    /// <summary>UTC time the registry answered.</summary>
    [Required]
    public DateTime RefreshedAt { get; set; }
}
