using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

/// <summary>The market to give pay context for: a specialty and/or a credential, and optionally a state (left out, the whole country).</summary>
public class PayContextQueryModel : IValidatableObject, IModel
{
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? DisciplineSlug { get; set; }

    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? SpecialtySlug { get; set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? StateSlug { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
