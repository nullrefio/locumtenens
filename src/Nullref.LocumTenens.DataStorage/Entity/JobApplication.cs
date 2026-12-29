namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A <see cref="Clinician"/>'s application to a <see cref="Job"/>. One row per (clinician, job)
/// pair — the unique index in <c>JobApplicationConfiguration</c> means a clinician can apply to a
/// given job at most once.
/// </summary>
public class JobApplication : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        /// <summary>
        /// The API-level cap on an application's <see cref="Text"/>. The column itself is
        /// unbounded (PostgreSQL <c>text</c>) so historical applications are never truncated if
        /// this changes.
        /// </summary>
        public const int Text = 10000;

        public const int FacilityNote = 4000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    // A clinician applies to a given job at most once; an inbox of a job's applications is
    // one seek on JobId.
    public Guid ClinicianId { get; set; }

    [Required]
    [Indexed]
    public Guid JobId { get; set; }

    /// <summary>The clinician's message to the facility. Also opens a real conversation thread.</summary>
    [Required]
    [MaxLengthUnbounded]
    public string Text { get; set; }

    /// <summary>
    /// Where the application sits in the facility's pipeline. Indexed because the inbox's default
    /// view is "everything not yet dealt with" for one facility.
    /// </summary>
    [Required]
    [Indexed]
    [EnumConstraint(typeof(JobApplicationStatusConstants))]
    public JobApplicationStatusConstants Status { get; set; } = JobApplicationStatusConstants.New;

    /// <summary>
    /// Which channel the application arrived through, so hiring analytics can attribute a
    /// placement to one. Defaults to <see cref="ApplicationSourceConstants.Website"/> — see
    /// <see cref="ApplicationSourceConstants"/> for why nothing else is a safe assumption for a row nobody
    /// stamped.
    /// </summary>
    [Required]
    [EnumConstraint(typeof(ApplicationSourceConstants))]
    public ApplicationSourceConstants Source { get; set; } = ApplicationSourceConstants.Website;

    /// <summary>
    /// When <see cref="Status"/> last moved. Null while the application is still
    /// <see cref="JobApplicationStatusConstants.New"/> — the submission time is <c>CreatedTimestamp</c>.
    /// </summary>
    public DateTime? StatusChangedTimestamp { get; set; }

    /// <summary>
    /// When a facility user first opened the application. Set once, by
    /// <c>JobApplicationService.GetApplication</c>, which is also what promotes a still-New row to
    /// <see cref="JobApplicationStatusConstants.Reviewed"/>. The inbox's unread styling and the dashboard's
    /// "new this week" counter both key off this.
    /// </summary>
    public DateTime? ViewedTimestamp { get; set; }

    /// <summary>
    /// The clinician pulled their application. Orthogonal to <see cref="Status"/> on purpose —
    /// see <see cref="JobApplicationStatusConstants"/>. A withdrawn row is frozen: the facility cannot move
    /// its stage, and re-applying is a conflict rather than a new row.
    /// </summary>
    [Required]
    [Indexed]
    public bool IsWithdrawn { get; set; }

    public DateTime? WithdrawnTimestamp { get; set; }

    /// <summary>
    /// The facility set this application aside. Also orthogonal to <see cref="Status"/>, so an
    /// archived application keeps the stage it had reached — which is the part worth knowing six
    /// months later — rather than collapsing into a "Rejected" bucket that loses it.
    /// </summary>
    [Required]
    [Indexed]
    public bool IsArchived { get; set; }

    public DateTime? ArchivedTimestamp { get; set; }

    /// <summary>
    /// The facility's private working note. Never returned on any clinician-facing model — see
    /// <c>Features/JobApplication/Utilities/Extensions.cs</c>, where the clinician mapper omits it.
    /// </summary>
    [MaxLength(MaxLengthValues.FacilityNote)]
    public string? FacilityNote { get; set; }

    // Navigation properties
    public virtual Clinician Clinician { get; set; }
    public virtual Job Job { get; set; }
    public virtual List<Interview> InterviewList { get; set; } = [];
    public virtual List<Offer> OfferList { get; set; } = [];
}
