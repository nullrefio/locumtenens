using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;

/// <summary>Which profession's states to compare, and the projection year.</summary>
public class ShortagePayQueryModel : IValidatableObject, IModel
{
    /// <summary>A profession key from <c>market-data/professions</c>.</summary>
    [MaxLength(60)]
    [AutoTrim]
    public string? Profession { get; set; }

    /// <summary>The projection year, 2023 to 2038. Defaults to 2038.</summary>
    [Range(2023, 2038)]
    public int? Year { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>
/// One state's dot: how short it is projected to be (HRSA, real), what staff in that occupation earn
/// (BLS, real) and how many open postings this board shows for it (seeded, demo). Public figures are null
/// when not published, never zero.
/// </summary>
[ReadOnly(true)]
public class ShortagePayPointModel : AbstractValidatableModel, IModel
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

    /// <summary>Projected supply divided by demand as a fraction; null when HRSA publishes none.</summary>
    public decimal? Adequacy { get; internal set; }

    /// <summary>The BLS median annual wage; null when BLS prints none.</summary>
    public decimal? MedianAnnualWage { get; internal set; }

    /// <summary>Why <see cref="MedianAnnualWage"/> is null ("top-coded", "not available"); null when it is not.</summary>
    [MaxLength(30)]
    public string? WageNote { get; internal set; }

    /// <summary><b>Demo data.</b> Open seeded postings on this board in the state that count as the profession.</summary>
    [Required]
    public int DemoPostings { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{StateAbbr}: {Adequacy}, {MedianAnnualWage}, {DemoPostings}";
}

/// <summary>The data behind the "where shortage meets pay" scatter.</summary>
[ReadOnly(true)]
public class ShortagePayModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(60)]
    public string Profession { get; internal set; }

    [Required]
    [MaxLength(120)]
    public string ProfessionLabel { get; internal set; }

    [Required]
    public int Year { get; internal set; }

    /// <summary>The BLS occupation the wage is for, for example "Nurse Practitioners (29-1171)".</summary>
    [Required]
    [MaxLength(260)]
    public string WageOccupation { get; internal set; }

    /// <summary>The BLS survey year of the wages.</summary>
    [Required]
    public int WageYear { get; internal set; }

    [Required]
    public IReadOnlyList<ShortagePayPointModel> States { get; internal set; } = [];

    /// <summary>The public sources (HRSA, BLS). The demo postings are not a public source and are not listed here.</summary>
    [Required]
    public IReadOnlyList<MarketSourceModel> Sources { get; internal set; } = [];

    [Required]
    [MaxLength(600)]
    public string Caveat { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Profession} {Year}: {States.Count} states";
}
