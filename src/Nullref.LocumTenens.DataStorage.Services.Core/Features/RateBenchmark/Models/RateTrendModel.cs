using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

/// <summary>One week of the trend: the last snapshot taken in that week.</summary>
[ReadOnly(true)]
public class RateTrendPointModel : AbstractValidatableModel, IModel
{
    /// <summary>The Monday of the week.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate WeekStart { get; internal set; }

    [Required]
    public int PostingCount { get; internal set; }

    [Required]
    public decimal P25 { get; internal set; }

    [Required]
    public decimal Median { get; internal set; }

    [Required]
    public decimal P75 { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{WeekStart}: {Median}";
}

/// <summary>
/// How a market's typical pay has moved over recent weeks. The cell is the same one the benchmark
/// read uses, so the trend and the headline figures describe the same postings.
/// </summary>
[ReadOnly(true)]
public class RateTrendModel : AbstractValidatableModel, IModel
{
    [Required]
    public bool HasData { get; internal set; }

    [Required]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; internal set; }

    [EnumDataType(typeof(RateBenchmarkLevelConstants))]
    public RateBenchmarkLevelConstants? Level { get; internal set; }

    [Required]
    public IReadOnlyList<RateTrendPointModel> Points { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{CompUnit}: {Points.Count} weeks";
}
