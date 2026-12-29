using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Models;

/// <summary>
/// What it takes to get a license in one state for one credential. A null fee or time means
/// "not recorded — see the board", never zero.
/// </summary>
[ReadOnly(true)]
public class StateLicensingRequirementModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.StateLicensingRequirement.MaxLengthValues.BoardName)]
    public string BoardName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.StateLicensingRequirement.MaxLengthValues.Url)]
    public string BoardUrl { get; internal set; }

    public decimal? ApplicationFeeUsd { get; internal set; }

    public int? TypicalProcessingDaysLow { get; internal set; }

    public int? TypicalProcessingDaysHigh { get; internal set; }

    /// <summary>Null when no board page stated it: not recorded, which is not the same as no.</summary>
    public bool? TemporaryLicenseAvailable { get; internal set; }

    /// <summary>Null when no board page stated it: not recorded, which is not the same as no.</summary>
    public bool? RequiresJurisprudenceExam { get; internal set; }

    /// <summary>Null when no board page stated it: not recorded, which is not the same as no.</summary>
    public bool? RequiresFingerprints { get; internal set; }

    [MaxLength(DbEntity.StateLicensingRequirement.MaxLengthValues.Notes)]
    public string? Notes { get; internal set; }

    [Required]
    [MaxLength(DbEntity.StateLicensingRequirement.MaxLengthValues.Url)]
    public string SourceUrl { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate AsOfDate { get; internal set; }

    /// <summary>
    /// Only on the single-state read (<c>licensing/requirement</c>): the compact routes into this
    /// state for this credential. Empty on a row nested in a planner result.
    /// </summary>
    public IReadOnlyList<LicensureCompactModel> CompactRoutes { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => BoardName;
}
