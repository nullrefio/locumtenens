using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Models;

public class MarketBriefQueryModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    [AutoTrim]
    public string SpecialtySlug { get; set; } = string.Empty;

    /// <summary>Two-letter state; empty for the whole country.</summary>
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    [AutoTrim]
    public string? State { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
