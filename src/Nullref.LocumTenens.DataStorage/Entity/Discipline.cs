namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// The credential a clinician practices under — Physician, NP, PA, CRNA, CAA, DNP, PsyD, LCSW and
/// the rest. This is the "Title" filter on LocumTenens's job search, and the second segment of
/// a job detail URL (<c>/allergy-jobs/<b>dnp</b>/arkansas/job-4K9QXTA2</c>).
/// </summary>
/// <remarks>
/// <para>
/// A discipline is <b>not</b> a parent of a specialty, which is the one place this schema departs
/// from the sister platform one it is modeled on. There, <c>Category</c> owned
/// <c>Specialty</c> and a job's category was implied by its specialty. Here the two are
/// independent axes, because they genuinely are: Family Practice is filled by physicians, nurse
/// practitioners and physician assistants alike, and a search for "NP jobs in Family Practice"
/// has to be expressible. <c>Job</c> therefore carries its own <c>DisciplineId</c> alongside
/// <c>SpecialtyId</c>.
/// </para>
/// <para>
/// <see cref="Specialty.DisciplineId"/> still exists, but only as the specialty's <i>primary</i>
/// discipline — what to show when a specialty is browsed on its own, and what to default a new
/// posting to. It never constrains which discipline a job in that specialty may have.
/// </para>
/// </remarks>
public class Discipline : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Code = 20;
        public const int Name = 100;
        public const int LongName = 150;
        public const int Slug = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The credential abbreviation exactly as LocumTenens lists it — "NP", "CRNA", "Path Asst".</summary>
    [Required]
    [MaxLength(MaxLengthValues.Code)]
    [Indexed(isUnique: true)]
    public string Code { get; set; }

    /// <summary>The short label used in filters and result-row chips. Usually the same as <see cref="Code"/>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; }

    /// <summary>
    /// The spelled-out credential — "Certified Registered Nurse Anesthetist". Used in page
    /// headings, meta descriptions and the SEO copy, where an unexplained acronym reads badly and
    /// matches nothing anyone types into a search engine.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.LongName)]
    public string LongName { get; set; }

    /// <summary>URL segment: <c>nurse-practitioner</c>, <c>crna</c>, <c>physician</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Slug)]
    [Indexed(isUnique: true)]
    public string Slug { get; set; }

    [Required]
    [Indexed(name: "DisciplineIsFeaturedSortOrder", columnIndex: 1)]
    public int SortOrder { get; set; }

    /// <summary>
    /// Whether this discipline gets its own SEO landing page and a slot in the site navigation.
    /// Every discipline is filterable; only the ones that carry real posting volume are worth a
    /// page of their own.
    /// </summary>
    [Required]
    [Indexed(name: "DisciplineIsFeatured", columnIndex: 0)]
    // Navigations to Specialty, Job and Clinician are configured from those sides.
    [Indexed(name: "DisciplineIsFeaturedSortOrder", columnIndex: 0)]
    public bool IsFeatured { get; set; }

    // Navigation properties
    public virtual List<Specialty> SpecialtyList { get; set; } = [];
    public virtual List<Job> JobList { get; set; } = [];
    public virtual List<Clinician> ClinicianList { get; set; } = [];
}
