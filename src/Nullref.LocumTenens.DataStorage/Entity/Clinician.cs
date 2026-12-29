namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A medical professional who searches and applies for jobs — the other login-able account type
/// alongside <see cref="FacilityUser"/>.
/// </summary>
/// <remarks>
/// Named <c>Clinician</c> rather than the generic <c>Candidate</c> the sister platform schema
/// uses, because that is the word this industry uses and the word the whole site says. The
/// professional block (<see cref="Headline"/> down to <see cref="IsOpenToWork"/>) is what a
/// facility user actually reads on an applicant card, so it is the highest-value part of the
/// profile — a bare name and email makes every applicant look identical.
/// </remarks>
public class Clinician : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int FirstName = 100;
        public const int LastName = 100;
        public const int Email = 254;
        public const int PasswordHash = 500;
        public const int City = 100;
        public const int PostalCode = 20;
        public const int Phone = 20;
        public const int Headline = 200;
        public const int NpiNumber = 20;
        public const int NpiRegistrySpecialty = 120;
        public const int NpiRegistryState = 2;
        public const int DeaNumber = 20;
        public const int FcvsReference = 30;
        public const int MedicaidNumber = 30;
        public const int VisaType = 30;
        public const int LinkedInUrl = 300;

        /// <summary>Matches <c>Facility.MaxLengthValues.Slug</c> — see <c>SeoSlug</c>.</summary>
        public const int Slug = 250;

        /// <summary>
        /// API-level cap on <see cref="ResumeSummary"/>. The column is unbounded PostgreSQL
        /// <c>text</c>, so raising or lowering this never truncates a stored profile.
        /// </summary>
        public const int ResumeSummary = 10000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.FirstName)]
    public string FirstName { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.LastName)]
    public string LastName { get; set; }

    /// <summary>
    /// The URL segment for this clinician's public profile page, <c>/lt/{slug}</c> — a
    /// LinkedIn-style read-only page built from the profile and the parsed resume. Generated
    /// once at registration from the clinician's name (see <c>ClinicianService.UniqueClinicianSlug</c>,
    /// which mirrors <c>FacilityUserService.UniqueFacilitySlug</c>) and never recomputed on a name
    /// change — an already-shared link must keep working.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.Slug)]
    [Indexed]
    public string Slug { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Email)]
    [Indexed(isUnique: true)]
    public string Email { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.PasswordHash)]
    public string PasswordHash { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    public Guid? StateId { get; set; }

    [MaxLength(MaxLengthValues.PostalCode)]
    public string? PostalCode { get; set; }

    [MaxLength(MaxLengthValues.Phone)]
    public string? PhoneHome { get; set; }

    [MaxLength(MaxLengthValues.Phone)]
    public string? PhoneMobile { get; set; }

    /// <summary>One-line professional title: "Board-certified anesthesiologist, 12 years locum".</summary>
    [MaxLength(MaxLengthValues.Headline)]
    public string? Headline { get; set; }

    /// <summary>The credential the clinician practices under. Drives which jobs are recommended.</summary>
    [Indexed]
    public Guid? DisciplineId { get; set; }

    /// <summary>Primary specialty, drawn from the same lookup table a job's comes from.</summary>
    [Indexed]
    public Guid? SpecialtyId { get; set; }

    public int? YearsExperience { get; set; }

    [MaxLength(MaxLengthValues.NpiNumber)]
    public string? NpiNumber { get; set; }

    /// <summary>
    /// What the NPI registry said about <see cref="NpiNumber"/> + <see cref="LastName"/> the last time
    /// it was checked. Reset to <see cref="NpiCheckStatusConstants.NotChecked"/> whenever either
    /// changes; a registry outage never writes here (see <c>NpiCheckService</c>).
    /// </summary>
    [Required]
    [EnumConstraint(typeof(NpiCheckStatusConstants))]
    public NpiCheckStatusConstants NpiCheckStatus { get; set; } = NpiCheckStatusConstants.NotChecked;

    /// <summary>UTC time of the last answered check; null while <see cref="NpiCheckStatus"/> is NotChecked.</summary>
    public DateTime? NpiCheckedAt { get; set; }

    /// <summary>Registry-reported specialty slug for a matched NPI. Display only; never overwrites <see cref="SpecialtyId"/>.</summary>
    [MaxLength(MaxLengthValues.NpiRegistrySpecialty)]
    public string? NpiRegistrySpecialty { get; set; }

    /// <summary>Registry-reported practice state for a matched NPI (two letters). Display only.</summary>
    [MaxLength(MaxLengthValues.NpiRegistryState)]
    public string? NpiRegistryState { get; set; }

    /// <summary>
    /// DEA registration number. Filled in from a parsed resume only when it is empty — the
    /// clinician's own edit always wins over a later upload.
    /// </summary>
    [MaxLength(MaxLengthValues.DeaNumber)]
    public string? DeaNumber { get; set; }

    /// <summary>Federation Credentials Verification Service reference.</summary>
    [MaxLength(MaxLengthValues.FcvsReference)]
    public string? FcvsReference { get; set; }

    [MaxLength(MaxLengthValues.MedicaidNumber)]
    public string? MedicaidNumber { get; set; }

    /// <summary>The visa type named on the resume, for example "H-1B" or "J-1".</summary>
    [MaxLength(MaxLengthValues.VisaType)]
    public string? VisaType { get; set; }

    /// <summary>The resume mentions permanent residency.</summary>
    [Required]
    public bool HasGreenCard { get; set; }

    /// <summary>
    /// Board certified. Pairs with <c>Job.IsBoardCertificationRequired</c>, which is the reason it
    /// is worth extracting at all — a board-certification filter over a free-text CV summary is
    /// not a filter.
    /// </summary>
    [Required]
    [Indexed]
    public bool IsBoardCertified { get; set; }

    /// <summary>Board <i>eligible</i> rather than certified. Deliberately a separate flag: the two
    /// are not interchangeable to a credentialing team, and collapsing them loses the distinction
    /// the CV made.</summary>
    [Required]
    public bool IsBoardEligible { get; set; }

    /// <summary>
    /// Free-text CV summary. Unbounded, like <c>JobApplication.Text</c> — the API caps the inbound
    /// length so a later cap change never truncates a profile already stored.
    /// </summary>
    [MaxLengthUnbounded]
    public string? ResumeSummary { get; set; }

    [MaxLength(MaxLengthValues.LinkedInUrl)]
    public string? LinkedInUrl { get; set; }

    /// <summary>
    /// The states this clinician already holds an active license in, as a jsonb array of
    /// two-letter abbreviations. A facility's first question about an applicant is almost always
    /// "are they licensed here?", and credentialing time is the single biggest reason a locums
    /// placement falls through.
    /// </summary>
    public IReadOnlyList<string>? LicensedStateAbbrs { get; set; }

    /// <summary>The earliest date the clinician can start an assignment.</summary>
    public DateTime? AvailableFrom { get; set; }

    [Required]
    public bool IsOpenToWork { get; set; } = true;

    [Required]
    public bool IsActive { get; set; } = true;

    public DateTime? LastLoginTimestamp { get; set; }

    // Navigation properties
    public virtual State? State { get; set; }
    public virtual Discipline? Discipline { get; set; }
    public virtual Specialty? Specialty { get; set; }
    public virtual Party? Party { get; set; }
    public virtual List<SavedJob> SavedJobList { get; set; } = [];
    public virtual List<SavedSearch> SavedSearchList { get; set; } = [];
    public virtual List<JobApplication> JobApplicationList { get; set; } = [];
}
