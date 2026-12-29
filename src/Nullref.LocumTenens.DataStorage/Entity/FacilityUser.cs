namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One of the two login-able account types — the person at a <see cref="Facility"/> who posts jobs
/// and works the application pipeline. The other is <see cref="Clinician"/>.
/// </summary>
public class FacilityUser : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int FirstName = 100;
        public const int LastName = 100;
        public const int Email = 254;
        public const int PasswordHash = 500;
        public const int JobTitle = 150;
        public const int City = 100;
        public const int PostalCode = 20;
        public const int Phone = 20;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.FirstName)]
    public string FirstName { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.LastName)]
    public string LastName { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Email)]
    [Indexed(isUnique: true)]
    public string Email { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.PasswordHash)]
    public string PasswordHash { get; set; }

    [Required]
    [Indexed(name: "FacilityUserFacilityId", columnIndex: 0)]
    // The seat list, and the check that a facility is never left without an admin.
    [Indexed(name: "FacilityUserFacilityIdRoleIsActive", columnIndex: 0)]
    public Guid FacilityId { get; set; }

    /// <summary>
    /// What this seat may do. Indexed because the seat list and every role check reads it, and
    /// because "does this facility still have an admin" is a query rather than a scan — see
    /// <see cref="FacilityUserRoleConstants"/> for why it is not in the bearer token.
    /// </summary>
    [Required]
    [Indexed(name: "FacilityUserRole", columnIndex: 0)]
    [Indexed(name: "FacilityUserFacilityIdRoleIsActive", columnIndex: 1)]
    [EnumConstraint(typeof(FacilityUserRoleConstants))]
    public FacilityUserRoleConstants Role { get; set; } = FacilityUserRoleConstants.Recruiter;

    /// <summary>"Director of Provider Recruitment", "Medical Staff Coordinator", …</summary>
    [MaxLength(MaxLengthValues.JobTitle)]
    public string? JobTitle { get; set; }

    /// <summary>
    /// Whether this seat may open the site-wide Admin section (today: the HireHub connection).
    /// Distinct from <see cref="Role"/>, which only governs what the seat may do inside <i>its own</i>
    /// facility - a facility Admin must not be able to change the company's HireHub token. Never set by
    /// registration, an invitation or the profile update; there is no screen that grants it yet, so
    /// it is set in the database (see the Migrations AGENTS.md) or by the mock data seeder.
    /// </summary>
    [Required]
    public bool IsSiteAdmin { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    public Guid? StateId { get; set; }

    [MaxLength(MaxLengthValues.PostalCode)]
    public string? PostalCode { get; set; }

    [MaxLength(MaxLengthValues.Phone)]
    public string? PhoneOffice { get; set; }

    [MaxLength(MaxLengthValues.Phone)]
    public string? PhoneMobile { get; set; }

    /// <summary>
    /// False for an invited seat that has not set a password yet, and for a deactivated one.
    /// Deactivating is how a seat is removed: the jobs, templates, interviews and offers the person
    /// created stay attributed to them, which a hard delete would either destroy or block —
    /// <c>Job.CreatedByFacilityUserId</c> and its siblings are <c>SetNull</c>, and the row would
    /// have to go somewhere.
    /// </summary>
    [Required]
    [Indexed(name: "FacilityUserFacilityIdRoleIsActive", columnIndex: 2)]
    public bool IsActive { get; set; } = true;

    /// <summary>Set when an admin invited this seat. Null on the facility's founding account.</summary>
    public DateTime? InvitedTimestamp { get; set; }

    /// <summary>Set the first time the invited person redeems their invitation and sets a password.</summary>
    public DateTime? AcceptedTimestamp { get; set; }

    public DateTime? LastLoginTimestamp { get; set; }

    // Navigation properties
    public virtual Facility Facility { get; set; }
    public virtual State? State { get; set; }
    public virtual Party? Party { get; set; }
}
