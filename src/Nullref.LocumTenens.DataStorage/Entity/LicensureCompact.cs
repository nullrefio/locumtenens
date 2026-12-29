namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// An interstate licensure compact (NLC, IMLC, PSYPACT …): reference data for the License Planner,
/// seeded from curated CSVs, never scraped. Every row carries the page it was taken from and the
/// date that page was checked, because compact rules change and the site must never read as legal
/// advice.
/// </summary>
public class LicensureCompact : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Code = 20;
        public const int Name = 200;
        public const int Description = 2000;
        public const int Url = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>Short stable key such as <c>NLC</c>; the natural key the seeder is idempotent on.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Code)]
    [Indexed(isUnique: true)]
    public string Code { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; }

    [Required]
    [EnumConstraint(typeof(CompactKindConstants))]
    public CompactKindConstants Kind { get; set; }

    [MaxLength(MaxLengthValues.Description)]
    public string? Description { get; set; }

    /// <summary>The compact's own site — the real authority.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Url)]
    public string OfficialUrl { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Url)]
    public string SourceUrl { get; set; }

    [Required]
    public DateTime AsOfDate { get; set; }

    // Navigation properties
    public virtual List<LicensureCompactDiscipline> DisciplineList { get; set; } = [];
    public virtual List<LicensureCompactMember> MemberList { get; set; } = [];
}
