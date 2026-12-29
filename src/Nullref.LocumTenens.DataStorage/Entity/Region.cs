namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A geographic grouping of states — the four U.S. Census regions plus Territories and Military,
/// which the LocumTenens location dropdown includes and the four Census regions have no home
/// for. Stored as a lookup table so a region can be added without a code change.
/// </summary>
public class Region : AuditableEntityBase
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
    public virtual List<State> StateList { get; set; } = [];
}
