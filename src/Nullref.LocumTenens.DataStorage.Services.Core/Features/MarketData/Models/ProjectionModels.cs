using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;

/// <summary>Which profession's workforce projection to read, nationally or for one state.</summary>
public class ProjectionQueryModel : IValidatableObject, IModel
{
    /// <summary>A profession key from the professions list (<c>anesthesiology</c>, <c>nurse-practitioners</c>). Required.</summary>
    [MaxLength(60)]
    [AutoTrim]
    public string? Profession { get; set; }

    /// <summary>A state slug or abbreviation; left out, the national projection.</summary>
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? State { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>One year of HRSA's projection for a profession: the full-time-equivalent supply and demand and their ratio.</summary>
[ReadOnly(true)]
public class ProjectionPointModel : AbstractValidatableModel, IModel
{
    [Required]
    public int Year { get; internal set; }

    /// <summary>Projected supply in full-time equivalents; null when HRSA publishes none for the state.</summary>
    public decimal? Supply { get; internal set; }

    public decimal? Demand { get; internal set; }

    /// <summary>Supply divided by demand as a fraction (0.83 is 83%); null when either is not published.</summary>
    public decimal? Adequacy { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Year}: {Supply}/{Demand}";
}

/// <summary>HRSA's supply and demand projection for one profession, 2023 to 2038, nationally or for a state.</summary>
[ReadOnly(true)]
public class ProjectionModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(60)]
    public string ProfessionKey { get; internal set; }

    [Required]
    [MaxLength(120)]
    public string ProfessionLabel { get; internal set; }

    /// <summary>Null for the national projection.</summary>
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    public string? StateSlug { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string? StateName { get; internal set; }

    /// <summary>False when HRSA publishes nothing for this profession in this state; the points are then empty, never zeros.</summary>
    [Required]
    public bool HasData { get; internal set; }

    [Required]
    public IReadOnlyList<ProjectionPointModel> Points { get; internal set; } = [];

    [Required]
    public IReadOnlyList<MarketSourceModel> Sources { get; internal set; } = [];

    [Required]
    [MaxLength(500)]
    public string Caveat { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{ProfessionKey} {StateSlug ?? "US"}: {Points.Count} years";
}
