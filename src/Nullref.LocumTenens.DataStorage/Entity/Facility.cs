namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A healthcare organization that posts jobs. It is not a login — a <see cref="FacilityUser"/> is.
/// </summary>
public class Facility : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 250;
        public const int Slug = 250;
        public const int City = 100;
        public const int Setting = 250;
        public const int WebsiteUrl = 300;
        public const int Phone = 20;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    [Indexed]
    public string Name { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Slug)]
    [Indexed(isUnique: true)]
    public string Slug { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    public Guid? StateId { get; set; }

    /// <summary>"Level II Trauma Center", "Federally Qualified Health Center", …</summary>
    [MaxLength(MaxLengthValues.Setting)]
    public string? Setting { get; set; }

    [MaxLength(MaxLengthValues.WebsiteUrl)]
    public string? WebsiteUrl { get; set; }

    [MaxLength(MaxLengthValues.Phone)]
    public string? Phone { get; set; }

    /// <summary>Staffed beds, or null for an outpatient organization. Shown on the facility panel.</summary>
    public int? BedCount { get; set; }

    [MaxLengthUnbounded]
    public string? About { get; set; }

    [Required]
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual State? State { get; set; }
    public virtual List<Job> JobList { get; set; } = [];
    public virtual List<FacilityUser> FacilityUserList { get; set; } = [];
}
