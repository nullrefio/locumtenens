namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A federal (GSA) per diem rate for one place and season, loaded from GSA's published annual
/// rates file. Reference data for the pay calculator: it shows what the government allows for
/// lodging and meals in a place, labelled as a reference, and is never added to a posting's pay.
/// </summary>
/// <remarks>
/// A row with a null <see cref="StateId"/> is the standard CONUS rate, which applies to every
/// location the file does not list. Rates are per night (lodging) and per day (meals and incidental
/// expenses), as GSA publishes them. Rows are per fiscal year and season, so a place with a summer
/// peak has more than one.
/// </remarks>
public class GsaPerDiemRate : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Destination = 200;
        public const int County = 300;
        public const int Url = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The federal fiscal year the rate is for (FY2027 runs Oct 1 2026 to Sep 30 2027).</summary>
    [Required]
    [Indexed(name: "GsaPerDiemRateFiscalYearStateId", columnIndex: 0)]
    public int FiscalYear { get; set; }

    /// <summary>Null on the standard CONUS row.</summary>
    [Indexed(name: "GsaPerDiemRateFiscalYearStateId", columnIndex: 1)]
    public Guid? StateId { get; set; }

    /// <summary>The place GSA names ("Birmingham", "Jackson / Pinedale"); "Standard CONUS" on the standard row.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Destination)]
    public string Destination { get; set; }

    /// <summary>The counties or locations the rate covers, as GSA writes them. Null on the standard row.</summary>
    [MaxLength(MaxLengthValues.County)]
    public string? County { get; set; }

    [Required]
    public DateTime SeasonBegin { get; set; }

    [Required]
    public DateTime SeasonEnd { get; set; }

    /// <summary>Maximum lodging per night, in whole dollars.</summary>
    [Required]
    public int LodgingNightly { get; set; }

    /// <summary>Meals and incidental expenses per day, in whole dollars.</summary>
    [Required]
    public int MealsDaily { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Url)]
    public string SourceUrl { get; set; }

    [Required]
    public DateTime AsOfDate { get; set; }

    // Navigation properties
    public virtual State? State { get; set; }
}
