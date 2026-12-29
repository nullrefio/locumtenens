using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>
/// What a facility user may change about their own organization. There is no create model and no
/// delete: a facility is created alongside its first user at sign-up, and removing one would
/// orphan every posting and application ever made against it.
/// </summary>
public class UpdateFacilityModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    [AutoTrim]
    public string Name { get; set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.City)]
    [AutoTrim]
    public string? City { get; set; }

    public Guid? StateId { get; set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Setting)]
    [AutoTrim]
    public string? Setting { get; set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.WebsiteUrl)]
    [AutoTrim]
    public string? WebsiteUrl { get; set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Phone)]
    [AutoTrim]
    public string? Phone { get; set; }

    [Range(0, 10000)]
    public int? BedCount { get; set; }

    [MaxLength(ModelMaxLengthValues.UnboundedText)]
    public string? About { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
