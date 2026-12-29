using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Models;

public class MarketTargetsQueryModel : IValidatableObject, IModel
{
    public const int MaxCount = 50;

    [Required]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    [AutoTrim]
    public string SpecialtySlug { get; set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    [AutoTrim]
    public string State { get; set; } = string.Empty;

    [Required]
    [Range(1, MaxCount)]
    public int Count { get; set; } = 15;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
