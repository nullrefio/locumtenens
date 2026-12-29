namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// BEA regional price parities for one state and year (the country is 100): what the same basket
/// costs there relative to the national average. A null <see cref="StateId"/> is the national row,
/// which is 100 by definition.
/// </summary>
public class PriceParity : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>Null is the national row.</summary>
    public Guid? StateId { get; set; }

    [Required]
    public int Year { get; set; }

    public decimal? AllItems { get; set; }
    public decimal? Goods { get; set; }
    public decimal? Housing { get; set; }
    public decimal? Utilities { get; set; }
    public decimal? OtherServices { get; set; }

    // Navigation properties
    public virtual State? State { get; set; }
}
