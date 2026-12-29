using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Models;

/// <summary>The planner's answer for one state: the best path, why, and what it takes.</summary>
[ReadOnly(true)]
public class LicenseStateResultModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid StateId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string StateAbbr { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string StateName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    public string StateSlug { get; internal set; }

    [Required]
    [EnumDataType(typeof(LicensePathConstants))]
    public LicensePathConstants Path { get; internal set; }

    /// <summary>Which held license and which compact made this possible, in plain words.</summary>
    [Required]
    public IReadOnlyList<string> Reasons { get; internal set; }

    [MaxLength(DbEntity.LicensureCompact.MaxLengthValues.Code)]
    public string? CompactCode { get; internal set; }

    [MaxLength(DbEntity.LicensureCompact.MaxLengthValues.Name)]
    public string? CompactName { get; internal set; }

    /// <summary>The compact member's practice limits, e.g. "telehealth only".</summary>
    [MaxLength(DbEntity.LicensureCompactMember.MaxLengthValues.Notes)]
    public string? CompactNotes { get; internal set; }

    /// <summary>True when no home state was given and a compact route could exist if it were a member.</summary>
    [Required]
    public bool PossibleIfHomeStateIsMember { get; internal set; }

    public StateLicensingRequirementModel? Requirement { get; internal set; }

    /// <summary>The oldest <c>AsOfDate</c> of every reference row this result used.</summary>
    [LocalDateRange]
    public LocalDate? AsOfDate { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{StateAbbr}: {Path}";
}
