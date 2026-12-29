using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Utilities;

public static class Extensions
{
    /// <summary>
    /// The fields the completeness meter counts, in the order the nudge should ask for them —
    /// cheapest and most useful first. Headline and specialty are what a facility reads before
    /// anything else on an applicant card, so they come before the CV summary.
    /// </summary>
    private static readonly (string Label, Func<DbEntity.Clinician, bool> IsPresent)[] ProfileFields =
    [
        ("Discipline", c => c.DisciplineId is not null),
        ("Specialty", c => c.SpecialtyId is not null),
        ("Headline", c => !string.IsNullOrWhiteSpace(c.Headline)),
        ("Years of experience", c => c.YearsExperience is > 0),
        ("State", c => c.StateId is not null),
        ("Mobile number", c => !string.IsNullOrWhiteSpace(c.PhoneMobile)),
        ("NPI number", c => !string.IsNullOrWhiteSpace(c.NpiNumber)),
        ("State licenses", c => c.LicensedStateAbbrs is { Count: > 0 }),
        ("CV summary", c => !string.IsNullOrWhiteSpace(c.ResumeSummary)),
        ("Availability date", c => c.AvailableFrom is not null),
    ];

    public static ClinicianModel ToModel(this DbEntity.Clinician item)
    {
        var gaps = ProfileFields.Where(f => !f.IsPresent(item)).Select(f => f.Label).ToList();
        var completeness = (int)Math.Round(
            100.0 * (ProfileFields.Length - gaps.Count) / ProfileFields.Length);

        return new ClinicianModel
        {
            ClinicianId = item.Id,
            Slug = item.Slug,
            FirstName = item.FirstName,
            LastName = item.LastName,
            Email = item.Email,
            City = item.City,
            StateId = item.StateId,
            State = item.State?.Name,
            PostalCode = item.PostalCode,
            PhoneHome = item.PhoneHome,
            PhoneMobile = item.PhoneMobile,
            Headline = item.Headline,
            DisciplineId = item.DisciplineId,
            Discipline = item.Discipline?.Name,
            SpecialtyId = item.SpecialtyId,
            Specialty = item.Specialty?.Name,
            SpecialtySlug = item.Specialty?.Slug,
            YearsExperience = item.YearsExperience,
            NpiNumber = item.NpiNumber,
            ResumeSummary = item.ResumeSummary,
            LinkedInUrl = item.LinkedInUrl,
            LicensedStateAbbrs = (item.LicensedStateAbbrs ?? []).ToList(),
            AvailableFrom = item.AvailableFrom?.ToLocalDate(),
            IsOpenToWork = item.IsOpenToWork,
            PartyId = item.Party?.Id,
            ProfileCompleteness = completeness,
            ProfileGaps = gaps,
        };
    }

    /// <summary>
    /// Everything <c>/lt/{slug}</c> shows: the profile fields a clinician would put on a public
    /// resume, plus the parsed-resume sections a facility application card already surfaces.
    /// Deliberately narrower than <see cref="ToModel"/> — no email, phone, NPI/DEA/Medicaid
    /// numbers, references or documents, none of which belong on a page reachable without a
    /// bearer token.
    /// </summary>
    public static ClinicianPublicProfileModel ToPublicProfileModel(
        this DbEntity.Clinician item,
        List<ClinicianEmploymentModel> employment,
        List<ClinicianEducationModel> education,
        List<ClinicianParsedItemModel> certifications)
        => new()
        {
            ClinicianId = item.Id,
            Slug = item.Slug,
            FirstName = item.FirstName,
            LastName = item.LastName,
            Headline = item.Headline,
            City = item.City,
            State = item.State?.Name,
            DisciplineId = item.DisciplineId,
            Discipline = item.Discipline?.Name,
            SpecialtyId = item.SpecialtyId,
            Specialty = item.Specialty?.Name,
            YearsExperience = item.YearsExperience,
            IsBoardCertified = item.IsBoardCertified,
            IsBoardEligible = item.IsBoardEligible,
            ResumeSummary = item.ResumeSummary,
            LinkedInUrl = item.LinkedInUrl,
            LicensedStateAbbrs = (item.LicensedStateAbbrs ?? []).ToList(),
            AvailableFrom = item.AvailableFrom?.ToLocalDate(),
            IsOpenToWork = item.IsOpenToWork,
            Employment = employment,
            Education = education,
            Certifications = certifications,
        };

    /// <summary>
    /// The navigations <see cref="ToModel"/> reads. Proxies and lazy loading are both off, so
    /// omitting one of these is a null in the mapped model rather than an extra query.
    /// </summary>
    public static IQueryable<DbEntity.Clinician> WithProfileIncludes(this IQueryable<DbEntity.Clinician> source)
        => source
            .Include(x => x.State)
            .Include(x => x.Discipline)
            .Include(x => x.Specialty)
            .Include(x => x.Party);
}
