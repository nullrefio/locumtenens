using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;

/// <summary>Which sector of the Indeed index to read; none means every healthcare sector.</summary>
public class PostingsIndexQueryModel : IValidatableObject, IModel
{
    [MaxLength(DbEntity.PostingsIndex.MaxLengthValues.Sector)]
    [AutoTrim]
    public string? Sector { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>One weekly value of the index.</summary>
[ReadOnly(true)]
public class PostingsIndexPointModel : AbstractValidatableModel, IModel
{
    [Required]
    [LocalDateRange]
    public LocalDate Date { get; internal set; }

    /// <summary>100 on 1 February 2020.</summary>
    [Required]
    public decimal Value { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Date}: {Value}";
}

/// <summary>One sector's weekly series.</summary>
[ReadOnly(true)]
public class PostingsIndexSeriesModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.PostingsIndex.MaxLengthValues.Sector)]
    public string Sector { get; internal set; }

    [Required]
    public IReadOnlyList<PostingsIndexPointModel> Points { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Sector}: {Points.Count} points";
}

/// <summary>
/// The Indeed Hiring Lab postings index since 2020 for the healthcare sectors, one point a week.
/// Licence CC BY 4.0: <see cref="Sources"/> carries the credit the page must print.
/// </summary>
[ReadOnly(true)]
public class PostingsIndexModel : AbstractValidatableModel, IModel
{
    [Required]
    public IReadOnlyList<PostingsIndexSeriesModel> Series { get; internal set; } = [];

    /// <summary>What 100 means, in words ("1 February 2020 = 100").</summary>
    [Required]
    [MaxLength(120)]
    public string Baseline { get; internal set; }

    /// <summary>The last day in any series; null when no sector matched.</summary>
    [LocalDateRange]
    public LocalDate? LatestDate { get; internal set; }

    [Required]
    public IReadOnlyList<MarketSourceModel> Sources { get; internal set; } = [];

    [Required]
    [MaxLength(600)]
    public string Caveat { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Series.Count} sectors";
}
