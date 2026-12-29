namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// HRSA's projected supply of and demand for one health profession in one year, for one state
/// (or the whole country when <see cref="StateId"/> is null). Only the professions the site maps
/// (<c>MarketProfessionMap</c>) are loaded. Public data from the build script's aggregate file.
/// </summary>
/// <remarks>
/// Supply and demand are full-time equivalents, rounded by HRSA, not head counts. HRSA publishes no
/// supply for some professions and small states: <see cref="Supply"/> and <see cref="Adequacy"/> are
/// then null, which means "not published", never zero.
/// </remarks>
public class WorkforceProjection : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Profession = 120;
        public const int Rurality = 20;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>Null is the national row.</summary>
    public Guid? StateId { get; set; }

    /// <summary>HRSA's profession name, for example "Anesthesiology Physicians".</summary>
    [Required]
    [MaxLength(MaxLengthValues.Profession)]
    public string Profession { get; set; }

    /// <summary><c>Total</c>, <c>Metro</c> or <c>NonMetro</c>. Only <c>Total</c> is loaded today.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Rurality)]
    public string Rurality { get; set; }

    [Required]
    public int Year { get; set; }

    public decimal? Supply { get; set; }

    public decimal? Demand { get; set; }

    /// <summary>Supply divided by demand, as a fraction (0.83 is 83%).</summary>
    public decimal? Adequacy { get; set; }

    // Navigation properties
    public virtual State? State { get; set; }
}
