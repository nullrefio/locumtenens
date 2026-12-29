using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Models;

/// <summary>
/// The public planner's input: a credential, the states the visitor holds licenses in, and their
/// primary residence state. Nothing here is stored — the anonymous tool evaluates and forgets.
/// </summary>
public class LicensePlanQueryModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Slug)]
    [AutoTrim]
    public string DisciplineSlug { get; set; }

    /// <summary>Two-letter abbreviations of the states the visitor holds a current license in.</summary>
    [Required]
    [MaxLength(60)]
    public IReadOnlyList<string> HeldStateAbbrs { get; set; } = [];

    /// <summary>
    /// Primary residence state. Without it compact routes cannot be confirmed and are only shown
    /// as "possible if your home state is a member".
    /// </summary>
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    [AutoTrim]
    public string? HomeStateAbbr { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
