using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;

/// <summary>Which state measure to read, and for a projection which profession and year.</summary>
public class StateMetricQueryModel : IValidatableObject, IModel
{
    /// <summary>
    /// The measure. Not <c>[Required]</c> here because the model is bound from the query string; the
    /// service refuses a missing one.
    /// </summary>
    [EnumDataType(typeof(MarketMetricConstants))]
    public MarketMetricConstants? Metric { get; set; }

    /// <summary>A profession key from <c>market-data/professions</c>. Needed for <c>ProjectedAdequacy</c>, ignored otherwise.</summary>
    [MaxLength(60)]
    [AutoTrim]
    public string? Profession { get; set; }

    /// <summary>The projection year, 2023 to 2038. Defaults to 2038. Ignored by the other measures.</summary>
    [Range(2023, 2038)]
    public int? Year { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>One state's value of a measure. A state with no published value has a null <see cref="Value"/> and a <see cref="Note"/> saying why.</summary>
[ReadOnly(true)]
public class StateMetricPointModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string StateAbbr { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string StateName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    public string StateSlug { get; internal set; }

    /// <summary>Null means not published. Never zero as a stand-in.</summary>
    public decimal? Value { get; internal set; }

    /// <summary>Why <see cref="Value"/> is null ("not published", "fewer than 5 reports"); null when it is not.</summary>
    [MaxLength(120)]
    public string? Note { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{StateAbbr}: {Value}";
}

/// <summary>
/// One measure for every state, with the national figure and the sources it came from. Public data only.
/// </summary>
[ReadOnly(true)]
public class StateMetricModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(MarketMetricConstants))]
    public MarketMetricConstants Metric { get; internal set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; internal set; }

    /// <summary>
    /// <c>Fraction</c> (0.83 is 83%) or <c>Index</c> (a price index where the country is 100). Tells the website how to print a value.
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Unit { get; internal set; }

    /// <summary>The profession key for a projection; null for the other measures.</summary>
    [MaxLength(60)]
    public string? Profession { get; internal set; }

    [MaxLength(120)]
    public string? ProfessionLabel { get; internal set; }

    /// <summary>The period the figures describe: a year, a quarter ("2026Q2") or a fiscal-year label.</summary>
    [Required]
    [MaxLength(60)]
    public string Period { get; internal set; }

    /// <summary>The national figure on the same basis; null when none is published.</summary>
    public decimal? NationalValue { get; internal set; }

    [Required]
    public IReadOnlyList<StateMetricPointModel> States { get; internal set; } = [];

    [Required]
    public IReadOnlyList<MarketSourceModel> Sources { get; internal set; } = [];

    /// <summary>The plain-words limit of this measure, printed with it.</summary>
    [Required]
    [MaxLength(600)]
    public string Caveat { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Metric}: {Title}";
}
