namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A location a job can be posted in: the 50 states, the District of Columbia, the five inhabited
/// territories and the three Armed Forces postal designations — the sixty entries in
/// LocumTenens's own location dropdown, seeded verbatim into a table rather than hard-coded.
/// </summary>
public class State : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 100;
        public const int Abbr = 2;
        public const int Slug = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    [Indexed]
    public string Name { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Abbr)]
    [Indexed(isUnique: true)]
    public string Abbr { get; set; }

    /// <summary>URL segment: <c>arkansas</c>, <c>new-york</c>, <c>district-of-columbia</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Slug)]
    [Indexed(isUnique: true)]
    public string Slug { get; set; }

    [Required]
    [Indexed]
    public Guid RegionId { get; set; }

    /// <summary>
    /// Whether jobs are posted here. False for the Armed Forces designations, which exist in the
    /// dropdown for license-history purposes but carry no postings — a
    /// <c>/family-practice-jobs/armed-forces-pacific</c> page that is permanently empty is exactly
    /// the kind of dead SEO page this rebuild is meant to remove.
    /// </summary>
    [Required]
    [Indexed]
    public bool IsJobLocation { get; set; } = true;

    // Navigation properties
    public virtual Region Region { get; set; }
    public virtual List<Job> JobList { get; set; } = [];
    public virtual List<Facility> FacilityList { get; set; } = [];
    public virtual List<Clinician> ClinicianList { get; set; } = [];
    public virtual List<FacilityUser> FacilityUserList { get; set; } = [];
}
