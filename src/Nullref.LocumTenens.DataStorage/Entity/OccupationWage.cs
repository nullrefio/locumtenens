namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// BLS Occupational Employment and Wage Statistics (May 2025) for one occupation in one state, or
/// nationally when <see cref="StateId"/> is null. Staff wages as employers report them to BLS: they
/// exclude the self-employed and are not what locum tenens assignments pay.
/// </summary>
/// <remarks>
/// A wage BLS does not print is null, never zero. BLS prints <c>#</c> where a wage is at or above its
/// top code ($239,200 a year, $115 an hour), and many physician medians are top-coded; that is kept
/// in <see cref="MedianNote"/> so a page can say why a cell is empty.
/// </remarks>
public class OccupationWage : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int SocCode = 10;
        public const int Title = 200;
        public const int MedianNote = 30;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>Null is the national row.</summary>
    public Guid? StateId { get; set; }

    /// <summary>The Standard Occupational Classification code, for example <c>29-1171</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.SocCode)]
    public string SocCode { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Title)]
    public string Title { get; set; }

    /// <summary>Estimated employment; null when BLS withholds it.</summary>
    public int? Employment { get; set; }

    public decimal? HourlyP25 { get; set; }
    public decimal? HourlyMedian { get; set; }
    public decimal? HourlyP75 { get; set; }
    public decimal? AnnualP25 { get; set; }
    public decimal? AnnualMedian { get; set; }
    public decimal? AnnualP75 { get; set; }

    /// <summary><c>top-coded</c> or <c>not available</c> when the median is blank; otherwise null.</summary>
    [MaxLength(MaxLengthValues.MedianNote)]
    public string? MedianNote { get; set; }

    /// <summary>The survey year (the May reference period).</summary>
    [Required]
    public int Year { get; set; }

    // Navigation properties
    public virtual State? State { get; set; }
}
