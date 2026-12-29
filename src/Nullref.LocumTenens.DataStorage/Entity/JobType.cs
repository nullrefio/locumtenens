namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// How long an engagement runs: Locum Tenens, Permanent, or Locum or Permanent — the three
/// options in LocumTenens's "Job Duration" filter. A lookup table so a new type can be added
/// without a code change.
/// </summary>
public class JobType : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 100;
        public const int Slug = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    [Indexed(isUnique: true)]
    public string Name { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Slug)]
    [Indexed(isUnique: true)]
    public string Slug { get; set; }

    [Required]
    public int SortOrder { get; set; }

    // Navigation properties
    public virtual List<Job> JobList { get; set; } = [];
}
