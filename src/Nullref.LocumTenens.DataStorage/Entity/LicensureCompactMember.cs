namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One state's membership of one <see cref="LicensureCompact"/>, with how far it has got
/// (<see cref="Status"/>) and any practice limits. Unique on (compact, state).
/// </summary>
public class LicensureCompactMember : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Notes = 1000;
        public const int Url = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid LicensureCompactId { get; set; }

    [Required]
    [Indexed]
    public Guid StateId { get; set; }

    /// <summary>Only <see cref="CompactMemberStatusConstants.Issuing"/> is ever offered as a route.</summary>
    [Required]
    [EnumConstraint(typeof(CompactMemberStatusConstants))]
    public CompactMemberStatusConstants Status { get; set; }

    public DateTime? EffectiveDate { get; set; }

    /// <summary>Limits worth showing, e.g. "telehealth only" or "temporary practice limited to N days".</summary>
    [MaxLength(MaxLengthValues.Notes)]
    public string? Notes { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Url)]
    public string SourceUrl { get; set; }

    [Required]
    public DateTime AsOfDate { get; set; }

    // Navigation properties
    public virtual LicensureCompact LicensureCompact { get; set; }
    public virtual State State { get; set; }
}
