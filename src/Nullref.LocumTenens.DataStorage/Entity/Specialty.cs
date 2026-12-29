namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A clinical specialty, seeded from the 257 entries in LocumTenens's own specialty dropdown.
/// </summary>
/// <remarks>
/// <see cref="Slug"/> is the load-bearing column: it is what <c>/allergy-jobs</c> and
/// <c>/pediatric-emergency-medicine-jobs/texas</c> resolve against, so it is unique and generated
/// by <c>Nullref.LocumTenens.Infrastructure.SeoSlug.From</c> — the same helper the website and the
/// seeder use, because all three have to produce the same string or the landing pages 404.
/// </remarks>
public class Specialty : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 150;
        public const int Slug = 150;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>
    /// The specialty's primary discipline — what to show when the specialty is browsed on its own
    /// and what a new posting defaults to. It does <b>not</b> constrain <c>Job.DisciplineId</c>;
    /// see <see cref="Discipline"/> for why the two axes are independent.
    /// </summary>
    [Required]
    [Indexed]
    public Guid DisciplineId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    [Indexed]
    public string Name { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Slug)]
    [Indexed(isUnique: true)]
    public string Slug { get; set; }

    /// <summary>
    /// Relative posting volume, used by the seeder to shape the catalog and by the site to order
    /// the "popular specialties" panels. A real board is not a flat matrix — Family Practice and
    /// Emergency Medicine carry an order of magnitude more postings than Aerospace Medicine, and a
    /// demo that ignores that looks synthetic the moment anyone sorts by anything.
    /// </summary>
    [Required]
    [Indexed(name: "SpecialtyIsFeaturedDemandWeight", columnIndex: 1)]
    public int DemandWeight { get; set; } = 1;

    /// <summary>
    /// Whether this specialty gets its own entry in the curated SEO navigation. All 257 are
    /// filterable and all 257 have a working <c>/{slug}-jobs</c> page; this flags the subset worth
    /// linking to from the footer, the home page and the sitemap.
    /// </summary>
    [Required]
    [Indexed(name: "SpecialtyIsFeatured", columnIndex: 0)]
    // The curated-navigation lookup: "the featured specialties, in demand order".
    [Indexed(name: "SpecialtyIsFeaturedDemandWeight", columnIndex: 0)]
    public bool IsFeatured { get; set; }

    // Navigation properties
    public virtual Discipline Discipline { get; set; }
    public virtual List<Job> JobList { get; set; } = [];
    public virtual List<Clinician> ClinicianList { get; set; } = [];
}
