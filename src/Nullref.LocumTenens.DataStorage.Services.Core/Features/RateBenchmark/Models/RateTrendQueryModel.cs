using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

/// <summary>A benchmark query plus how many weeks of history to return.</summary>
public class RateTrendQueryModel : IValidatableObject, IModel
{
    public const int DefaultWeeks = 12;
    public const int MaxWeeks = 78;

    [MaxLength(DbEntity.Discipline.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? DisciplineSlug { get; set; }

    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? SpecialtySlug { get; set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? StateSlug { get; set; }

    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants? CompUnit { get; set; }

    [Required]
    [Range(1, MaxWeeks)]
    public int Weeks { get; set; } = DefaultWeeks;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
