using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Models;

/// <summary>The planner's answer for every state, for one credential.</summary>
[ReadOnly(true)]
public class LicensePlanResultModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Slug)]
    public string DisciplineSlug { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Name)]
    public string DisciplineName { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string? HomeStateAbbr { get; internal set; }

    [Required]
    public IReadOnlyList<LicenseStateResultModel> Results { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => DisciplineSlug;
}
