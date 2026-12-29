namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A facility's reusable posting skeleton. Everything a <see cref="Job"/> needs that does not
/// change between two runs of the same assignment lives here; the dated and priced fields are
/// nullable because a template is written once and a posting is created from it many times, each
/// supplying its own start date and rate.
/// </summary>
/// <remarks>
/// <para>
/// Deliberately not a <see cref="Job"/> row in a "template" status. A job carries a reference id,
/// a publishing lifecycle, applications and a view count — none of which a template has any
/// business owning, and all of which every public read would then have to learn to filter out.
/// The same argument in reverse is why <see cref="JobStatusConstants.Draft"/> is not a substitute: a draft
/// is one posting nobody has published, a template is the shape of many.
/// </para>
/// <para>
/// A template is soft-deleted (<see cref="IsDeleted"/>) rather than removed, so a posting created
/// from one can still say where it came from.
/// </para>
/// </remarks>
public class JobTemplate : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 200;
        public const int Title = 300;
        public const int Summary = 400;
        public const int City = 100;
        public const int Setting = 250;
        public const int HoursPerWeek = 60;
        public const int Shift = 200;
        public const int Call = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "JobTemplateFacilityId", columnIndex: 0)]
    // The only read this table has: "my facility's live templates, by name".
    [Indexed(name: "JobTemplateFacilityIdIsDeletedName", columnIndex: 0)]
    public Guid FacilityId { get; set; }

    /// <summary>
    /// What the facility calls this template in their own list, e.g. "Nights — CRNA, 13 week".
    /// Never shown to a clinician; <see cref="Title"/> is the posting's public headline.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.Name)]
    [Indexed(name: "JobTemplateFacilityIdIsDeletedName", columnIndex: 2)]
    public string Name { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Title)]
    public string Title { get; set; }

    [MaxLength(MaxLengthValues.Summary)]
    public string? Summary { get; set; }

    [Required]
    public Guid DisciplineId { get; set; }

    [Required]
    public Guid SpecialtyId { get; set; }

    [Required]
    public Guid JobTypeId { get; set; }

    /// <summary>
    /// Null on a template a facility reuses across several of its sites — the posting supplies the
    /// state, and <c>CreateJobFromTemplateModel</c> requires one when the template has none.
    /// </summary>
    public Guid? StateId { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    /// <summary>
    /// A default ZIP for the postings made from this template. Not shown to clinicians — it exists
    /// only so <c>JobService</c> can geocode a new posting without the facility retyping it. See
    /// <see cref="Job.Zip"/>.
    /// </summary>
    [MaxLength(Job.MaxLengthValues.Zip)]
    public string? Zip { get; set; }

    [MaxLength(MaxLengthValues.Setting)]
    public string? Setting { get; set; }

    public int? DurationWeeks { get; set; }

    [MaxLength(MaxLengthValues.HoursPerWeek)]
    public string? HoursPerWeek { get; set; }

    [MaxLength(MaxLengthValues.Shift)]
    public string? Shift { get; set; }

    [MaxLength(MaxLengthValues.Call)]
    public string? Call { get; set; }

    [Required]
    [EnumConstraint(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; set; } = CompUnitConstants.Week;

    public decimal? CompValue { get; set; }

    public decimal? CompValueMax { get; set; }

    [Required]
    public bool IsTelehealth { get; set; }

    [Required]
    public bool IsBoardCertificationRequired { get; set; } = true;

    public IReadOnlyList<string>? Requirements { get; set; }

    public IReadOnlyList<string>? Description { get; set; }

    public IReadOnlyList<string>? Highlights { get; set; }

    /// <summary>
    /// The seat that wrote it. Optional and <c>SetNull</c> on delete, so deactivating a recruiter
    /// never takes their templates with them.
    /// </summary>
    [Indexed]
    public Guid? CreatedByFacilityUserId { get; set; }

    /// <summary>How many postings have been created from this template. Display only.</summary>
    [Required]
    public int UseCount { get; set; }

    public DateTime? LastUsedTimestamp { get; set; }

    [Required]
    [Indexed(name: "JobTemplateFacilityIdIsDeletedName", columnIndex: 1)]
    public bool IsDeleted { get; set; }

    // Navigation properties
    public virtual Facility Facility { get; set; }
    public virtual Discipline Discipline { get; set; }
    public virtual Specialty Specialty { get; set; }
    public virtual JobType JobType { get; set; }
    public virtual State? State { get; set; }
    public virtual FacilityUser? CreatedByFacilityUser { get; set; }
}
