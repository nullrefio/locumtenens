namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One county's name, population, centroid, metro area, median gross rent and median household income. Public
/// data (Census ACS 5-year 2020-2024 and the 2025 population estimates) from the build script's aggregate file.
/// </summary>
/// <remarks>
/// A figure the Census does not publish for a county is null — never zero. Connecticut is listed by its nine
/// planning regions, as the Census (and now HRSA's file) does.
/// </remarks>
public class CountyProfile : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int CountyFips = 5;
        public const int Name = 100;
        public const int CbsaCode = 5;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.CountyFips)]
    public string CountyFips { get; set; }

    /// <summary>For example "Harris County".</summary>
    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; }

    [Required]
    [Indexed]
    public Guid StateId { get; set; }

    public int? Population { get; set; }

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    /// <summary>The metro or micro area code, or null for a county outside any.</summary>
    [MaxLength(MaxLengthValues.CbsaCode)]
    public string? CbsaCode { get; set; }

    public int? MedianGrossRent { get; set; }

    public int? MedianHouseholdIncome { get; set; }

    // Navigation properties
    public virtual State State { get; set; } = null!;
}
