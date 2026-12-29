using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

/// <summary>
/// What to benchmark: any of a credential, a specialty and a state (none given means the whole
/// board), in one comp unit. Pay is never averaged across units, so a read is always one unit; left
/// out, the unit with the most postings is used.
/// </summary>
public class RateBenchmarkQueryModel : IValidatableObject, IModel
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

    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants? CompUnit { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
