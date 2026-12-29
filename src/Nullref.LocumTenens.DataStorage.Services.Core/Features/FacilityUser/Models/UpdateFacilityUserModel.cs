using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Models;

public class UpdateFacilityUserModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.FirstName)]
    [AutoTrim]
    public string FirstName { get; set; }

    [Required]
    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.LastName)]
    [AutoTrim]
    public string LastName { get; set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.JobTitle)]
    [AutoTrim]
    public string? JobTitle { get; set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.City)]
    [AutoTrim]
    public string? City { get; set; }

    public Guid? StateId { get; set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.PostalCode)]
    [AutoTrim]
    public string? PostalCode { get; set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.Phone)]
    [AutoTrim]
    public string? PhoneOffice { get; set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.Phone)]
    [AutoTrim]
    public string? PhoneMobile { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
