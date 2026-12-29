using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Models;

/// <summary>An interstate compact, the credentials it covers and its member states.</summary>
[ReadOnly(true)]
public class LicensureCompactModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.LicensureCompact.MaxLengthValues.Code)]
    public string Code { get; internal set; }

    [Required]
    [MaxLength(DbEntity.LicensureCompact.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [Required]
    [EnumDataType(typeof(CompactKindConstants))]
    public CompactKindConstants Kind { get; internal set; }

    [MaxLength(DbEntity.LicensureCompact.MaxLengthValues.Description)]
    public string? Description { get; internal set; }

    [Required]
    [MaxLength(DbEntity.LicensureCompact.MaxLengthValues.Url)]
    public string OfficialUrl { get; internal set; }

    [Required]
    [MaxLength(DbEntity.LicensureCompact.MaxLengthValues.Url)]
    public string SourceUrl { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate AsOfDate { get; internal set; }

    /// <summary>Slugs of the credentials this compact covers.</summary>
    [Required]
    public IReadOnlyList<string> DisciplineSlugs { get; internal set; } = [];

    [Required]
    public IReadOnlyList<LicensureCompactMemberModel> Members { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Code;
}

/// <summary>One state's membership of a compact. Only <c>Issuing</c> is a usable route.</summary>
[ReadOnly(true)]
public class LicensureCompactMemberModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string StateAbbr { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string StateName { get; internal set; }

    [Required]
    [EnumDataType(typeof(CompactMemberStatusConstants))]
    public CompactMemberStatusConstants Status { get; internal set; }

    [LocalDateRange]
    public LocalDate? EffectiveDate { get; internal set; }

    [MaxLength(DbEntity.LicensureCompactMember.MaxLengthValues.Notes)]
    public string? Notes { get; internal set; }

    [Required]
    [MaxLength(DbEntity.LicensureCompactMember.MaxLengthValues.Url)]
    public string SourceUrl { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate AsOfDate { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{StateAbbr}: {Status}";
}
