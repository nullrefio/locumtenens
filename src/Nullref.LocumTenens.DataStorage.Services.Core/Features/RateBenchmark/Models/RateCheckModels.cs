using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

/// <summary>A facility's proposed pay rate and the market it is to be compared against.</summary>
public class RateCheckQueryModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    [AutoTrim]
    public string SpecialtySlug { get; set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    [AutoTrim]
    public string StateSlug { get; set; }

    [MaxLength(DbEntity.Discipline.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? DisciplineSlug { get; set; }

    [Required]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; set; }

    /// <summary>The low end of the band being proposed, or the single figure, in <see cref="CompUnit"/>s.</summary>
    [Required]
    [Range(0.01, 10_000_000)]
    public decimal ProposedRate { get; set; }

    /// <summary>The high end, when a band is proposed. The midpoint is what is compared.</summary>
    [Range(0.01, 10_000_000)]
    public decimal? ProposedRateMax { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (ProposedRateMax is { } max && max < ProposedRate)
            yield return new ValidationResult(
                "The top of the band cannot be below the bottom.", [nameof(ProposedRateMax)]);
    }
}

/// <summary>
/// Where a proposed <b>pay</b> rate falls against advertised pay. It is a pay check, not a bill-rate
/// check: the boards hold pay, and a bill-rate check needs real bill rates.
/// </summary>
[ReadOnly(true)]
public class RateCheckModel : AbstractValidatableModel, IModel
{
    /// <summary>Null when there was not enough data to say — never a guess.</summary>
    [EnumDataType(typeof(RateBandConstants))]
    public RateBandConstants? Band { get; internal set; }

    /// <summary>The figure that was compared: the proposed rate, or the midpoint of a proposed band.</summary>
    [Required]
    public decimal ComparedRate { get; internal set; }

    [Required]
    public RateBenchmarkModel Benchmark { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Band?.ToString() ?? "No data";
}

/// <summary>One of the calling facility's open postings priced below the typical range.</summary>
[ReadOnly(true)]
public class UnderpricedJobModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid JobId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Job.MaxLengthValues.ReferenceId)]
    public string ReferenceId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Job.MaxLengthValues.Title)]
    public string Title { get; internal set; }

    [Required]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; internal set; }

    /// <summary>The posting's own figure: the midpoint of its band, or its single figure.</summary>
    [Required]
    public decimal PostedRate { get; internal set; }

    /// <summary>The bottom of the typical range the posting was compared with.</summary>
    [Required]
    public decimal TypicalLow { get; internal set; }

    [Required]
    public decimal TypicalMedian { get; internal set; }

    [Required]
    [EnumDataType(typeof(RateBenchmarkLevelConstants))]
    public RateBenchmarkLevelConstants Level { get; internal set; }

    /// <summary>How many applications the posting has, so a low rate can be read against its response.</summary>
    [Required]
    public int ApplicationCount { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{ReferenceId}: {PostedRate} vs {TypicalLow}";
}
