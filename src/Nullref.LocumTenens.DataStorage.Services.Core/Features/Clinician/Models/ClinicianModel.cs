using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;

/// <summary>
/// A clinician's own profile, and what a facility user sees on an applicant card. There is no
/// second, thinner model for the facility view on purpose — everything here is information the
/// clinician entered in order to be evaluated on it. What is <i>not</i> here is equally
/// deliberate: no password hash, and no read of another clinician's row (every route that returns
/// this is self-only, or reached through an application the caller's own facility received).
/// </summary>
[ReadOnly(true)]
public class ClinicianModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ClinicianId { get; internal set; }

    /// <summary>The URL segment of this clinician's public profile page, at <c>/lt/{slug}</c>.</summary>
    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.Slug)]
    public string Slug { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.FirstName)]
    public string FirstName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.LastName)]
    public string LastName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.Email)]
    public string Email { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.City)]
    public string? City { get; internal set; }

    public Guid? StateId { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.PostalCode)]
    public string? PostalCode { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Phone)]
    public string? PhoneHome { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Phone)]
    public string? PhoneMobile { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Headline)]
    public string? Headline { get; internal set; }

    public Guid? DisciplineId { get; internal set; }

    [MaxLength(DbEntity.Discipline.MaxLengthValues.Name)]
    public string? Discipline { get; internal set; }

    public Guid? SpecialtyId { get; internal set; }

    [MaxLength(DbEntity.Specialty.MaxLengthValues.Name)]
    public string? Specialty { get; internal set; }

    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    public string? SpecialtySlug { get; internal set; }

    public int? YearsExperience { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.NpiNumber)]
    public string? NpiNumber { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.ResumeSummary)]
    public string? ResumeSummary { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.LinkedInUrl)]
    public string? LinkedInUrl { get; internal set; }

    [Required]
    public List<string> LicensedStateAbbrs { get; internal set; } = [];

    [LocalDateRange]
    public LocalDate? AvailableFrom { get; internal set; }

    [Required]
    public bool IsOpenToWork { get; internal set; }

    /// <summary>
    /// The messaging identity. Null until the clinician first messages someone — seeded accounts
    /// are lazy this way, and nothing needs a clinician's own party id, since the message service
    /// adds the caller's party itself.
    /// </summary>
    public Guid? PartyId { get; internal set; }

    /// <summary>
    /// How complete the profile is, 0-100. Computed rather than stored, so it can never drift out
    /// of step with the fields it counts. The dashboard's "complete your profile" nudge is driven
    /// by this and by <see cref="ProfileGaps"/>.
    /// </summary>
    [Required]
    public int ProfileCompleteness { get; internal set; }

    /// <summary>The named fields still missing, so the nudge can say what to do rather than just scold.</summary>
    [Required]
    public List<string> ProfileGaps { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{FirstName} {LastName}";
}
