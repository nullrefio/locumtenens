using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

/// <summary>
/// The typical advertised pay for a market. When <see cref="HasData"/> is false there were too few
/// postings anywhere on the fallback path: the figures are all null — never zero — and the page says
/// "not enough data".
/// </summary>
/// <remarks>
/// The figures describe pay <b>advertised</b> on this site's open postings, not offers accepted or pay
/// received. <see cref="Level"/> and the <c>…Name</c> fields describe the cell that was actually read,
/// which may be wider than the one asked for.
/// </remarks>
[ReadOnly(true)]
public class RateBenchmarkModel : AbstractValidatableModel, IModel
{
    [Required]
    public bool HasData { get; internal set; }

    [Required]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; internal set; }

    /// <summary>Which cell was read; null when there was no data at any level.</summary>
    [EnumDataType(typeof(RateBenchmarkLevelConstants))]
    public RateBenchmarkLevelConstants? Level { get; internal set; }

    [MaxLength(DbEntity.Discipline.MaxLengthValues.Slug)]
    public string? DisciplineSlug { get; internal set; }

    [MaxLength(DbEntity.Discipline.MaxLengthValues.Name)]
    public string? DisciplineName { get; internal set; }

    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    public string? SpecialtySlug { get; internal set; }

    [MaxLength(DbEntity.Specialty.MaxLengthValues.Name)]
    public string? SpecialtyName { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    public string? StateSlug { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string? StateName { get; internal set; }

    /// <summary>How many open postings the figures summarise; null when there is no data.</summary>
    public int? PostingCount { get; internal set; }

    /// <summary>The 25th percentile: the bottom of the "typical range".</summary>
    public decimal? P25 { get; internal set; }

    public decimal? Median { get; internal set; }

    /// <summary>The 75th percentile: the top of the "typical range".</summary>
    public decimal? P75 { get; internal set; }

    /// <summary>The day the snapshot describes; null when no snapshot exists yet.</summary>
    [LocalDateRange]
    public LocalDate? AsOfDate { get; internal set; }

    /// <summary>The smallest number of postings a cell needs before it shows a number.</summary>
    [Required]
    public int MinimumPostings { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => HasData ? $"{CompUnit}: {P25}-{P75} (median {Median})" : $"{CompUnit}: not enough data";
}
