using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

/// <summary>
/// The federal (GSA) per diem for a place: what the government allows for lodging and meals there.
/// A reference for a clinician to compare a stipend with — never part of the pay on a posting.
/// </summary>
[ReadOnly(true)]
public class PerDiemModel : AbstractValidatableModel, IModel
{
    [Required]
    public int FiscalYear { get; internal set; }

    /// <summary>The place GSA names; "Standard CONUS" when the location has no special rate.</summary>
    [Required]
    [MaxLength(DbEntity.GsaPerDiemRate.MaxLengthValues.Destination)]
    public string Place { get; internal set; }

    [Required]
    public bool IsStandardRate { get; internal set; }

    /// <summary>Maximum lodging per night.</summary>
    [Required]
    public int LodgingNightly { get; internal set; }

    /// <summary>Meals and incidental expenses per day.</summary>
    [Required]
    public int MealsDaily { get; internal set; }

    /// <summary>Seven nights of lodging.</summary>
    [Required]
    public int LodgingWeekly { get; internal set; }

    /// <summary>Seven days of meals and incidentals.</summary>
    [Required]
    public int MealsWeekly { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate SeasonBegin { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate SeasonEnd { get; internal set; }

    [Required]
    [MaxLength(DbEntity.GsaPerDiemRate.MaxLengthValues.Url)]
    public string SourceUrl { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate AsOfDate { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Place}: {LodgingNightly}/{MealsDaily}";
}
