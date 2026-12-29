using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;

/// <summary>
/// A full replacement of the editable profile. Every optional field is sent explicitly, null
/// included — a partial "only what changed" body means a field can never be <i>cleared</i>, which
/// turns "remove my LinkedIn" into a silent no-op.
/// </summary>
public class UpdateClinicianModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.FirstName)]
    [AutoTrim]
    public string FirstName { get; set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.LastName)]
    [AutoTrim]
    public string LastName { get; set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.City)]
    [AutoTrim]
    public string? City { get; set; }

    public Guid? StateId { get; set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.PostalCode)]
    [AutoTrim]
    public string? PostalCode { get; set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Phone)]
    [AutoTrim]
    public string? PhoneHome { get; set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Phone)]
    [AutoTrim]
    public string? PhoneMobile { get; set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Headline)]
    [AutoTrim]
    public string? Headline { get; set; }

    public Guid? DisciplineId { get; set; }

    public Guid? SpecialtyId { get; set; }

    [Range(0, 70)]
    public int? YearsExperience { get; set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.NpiNumber)]
    [AutoTrim]
    public string? NpiNumber { get; set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.ResumeSummary)]
    public string? ResumeSummary { get; set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.LinkedInUrl)]
    [AutoTrim]
    public string? LinkedInUrl { get; set; }

    /// <summary>Two-letter state abbreviations. Unknown values are dropped rather than rejected.</summary>
    public List<string> LicensedStateAbbrs { get; set; } = [];

    [LocalDateRange]
    public LocalDate? AvailableFrom { get; set; }

    [Required]
    public bool IsOpenToWork { get; set; } = true;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
