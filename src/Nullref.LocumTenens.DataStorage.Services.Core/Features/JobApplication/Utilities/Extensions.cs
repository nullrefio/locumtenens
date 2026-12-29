using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Utilities;

public static class Extensions
{
    private const int PreviewLength = 400;

    /// <summary>
    /// What an inbox card needs: the applicant's professional block, their party row (for the
    /// "Message applicant" action) and the job's state (to answer "are they licensed here?").
    /// </summary>
    public static IQueryable<DbEntity.JobApplication> WithCardIncludes(this IQueryable<DbEntity.JobApplication> source)
        => source
            .Include(x => x.Clinician).ThenInclude(c => c.Discipline)
            .Include(x => x.Clinician).ThenInclude(c => c.Specialty)
            .Include(x => x.Clinician).ThenInclude(c => c.Party)
            .Include(x => x.Job).ThenInclude(j => j.State);

    /// <summary>The card includes plus the applicant's contact details and home state.</summary>
    public static IQueryable<DbEntity.JobApplication> WithDetailIncludes(this IQueryable<DbEntity.JobApplication> source)
        => source
            .WithCardIncludes()
            .Include(x => x.Clinician).ThenInclude(c => c.State);

    /// <summary>Everything a clinician's own view of their application needs — chiefly the whole job.</summary>
    public static IQueryable<DbEntity.JobApplication> WithClinicianIncludes(this IQueryable<DbEntity.JobApplication> source)
        => source
            .Include(x => x.Job).ThenInclude(j => j.Discipline)
            .Include(x => x.Job).ThenInclude(j => j.Specialty)
            .Include(x => x.Job).ThenInclude(j => j.JobType)
            .Include(x => x.Job).ThenInclude(j => j.State).ThenInclude(s => s.Region)
            .Include(x => x.Job).ThenInclude(j => j.Facility);

    public static JobApplicationListModel ToListModel(this DbEntity.JobApplication item)
        => new()
        {
            ApplicationId = item.Id,
            JobId = item.JobId,
            JobReferenceId = item.Job.ReferenceId,
            JobTitle = item.Job.Title,
            ClinicianId = item.ClinicianId,
            ClinicianName = $"{item.Clinician.FirstName} {item.Clinician.LastName}",
            ClinicianSlug = item.Clinician.Slug,
            ClinicianEmail = item.Clinician.Email,
            ClinicianHeadline = item.Clinician.Headline,
            ClinicianDiscipline = item.Clinician.Discipline?.Name,
            ClinicianSpecialty = item.Clinician.Specialty?.Name,
            ClinicianYearsExperience = item.Clinician.YearsExperience,
            IsLicensedInJobState = item.IsLicensedInJobState(),
            ClinicianPartyId = item.Clinician.Party?.Id,
            Status = item.Status,
            AppliedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
            StatusChangedTimestamp = item.StatusChangedTimestamp?.ToLocalDateTime(),
            ViewedTimestamp = item.ViewedTimestamp?.ToLocalDateTime(),
            IsUnread = item.ViewedTimestamp is null,
            IsWithdrawn = item.IsWithdrawn,
            IsArchived = item.IsArchived,
            TextPreview = item.Text.Length <= PreviewLength ? item.Text : item.Text[..PreviewLength],
        };

    public static JobApplicationModel ToModel(this DbEntity.JobApplication item)
    {
        var list = item.ToListModel();

        return new JobApplicationModel
        {
            ApplicationId = list.ApplicationId,
            JobId = list.JobId,
            JobReferenceId = list.JobReferenceId,
            JobTitle = list.JobTitle,
            ClinicianId = list.ClinicianId,
            ClinicianName = list.ClinicianName,
            ClinicianSlug = list.ClinicianSlug,
            ClinicianEmail = list.ClinicianEmail,
            ClinicianHeadline = list.ClinicianHeadline,
            ClinicianDiscipline = list.ClinicianDiscipline,
            ClinicianSpecialty = list.ClinicianSpecialty,
            ClinicianYearsExperience = list.ClinicianYearsExperience,
            IsLicensedInJobState = list.IsLicensedInJobState,
            ClinicianPartyId = list.ClinicianPartyId,
            Status = list.Status,
            AppliedTimestamp = list.AppliedTimestamp,
            StatusChangedTimestamp = list.StatusChangedTimestamp,
            ViewedTimestamp = list.ViewedTimestamp,
            IsUnread = list.IsUnread,
            IsWithdrawn = list.IsWithdrawn,
            IsArchived = list.IsArchived,
            TextPreview = list.TextPreview,

            Text = item.Text,
            FacilityNote = item.FacilityNote,
            ClinicianPhoneMobile = item.Clinician.PhoneMobile,
            ClinicianCity = item.Clinician.City,
            ClinicianState = item.Clinician.State?.Name,
            ClinicianNpiNumber = item.Clinician.NpiNumber,
            ClinicianNpiStatus = item.Clinician.NpiCheckStatus,
            ClinicianResumeSummary = item.Clinician.ResumeSummary,
            ClinicianLinkedInUrl = item.Clinician.LinkedInUrl,
            ClinicianLicensedStateAbbrs = (item.Clinician.LicensedStateAbbrs ?? []).ToList(),
            ClinicianAvailableFrom = item.Clinician.AvailableFrom?.ToLocalDate(),
            JobStateAbbr = item.Job.State.Abbr,
            JobState = item.Job.State.Name,
        };
    }

    /// <summary>
    /// The clinician's own view. Note what is not copied across: no facility note, ever.
    /// </summary>
    public static ClinicianApplicationModel ToClinicianModel(this DbEntity.JobApplication item)
        => new()
        {
            ApplicationId = item.Id,
            Status = item.Status,
            AppliedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
            StatusChangedTimestamp = item.StatusChangedTimestamp?.ToLocalDateTime(),
            IsViewedByFacility = item.ViewedTimestamp is not null,
            IsWithdrawn = item.IsWithdrawn,
            Text = item.Text,
            Job = item.Job.ToListModel(),
        };

    private static bool IsLicensedInJobState(this DbEntity.JobApplication item)
    {
        var licenses = item.Clinician.LicensedStateAbbrs;
        if (licenses is null || licenses.Count == 0) return false;
        return licenses.Any(x => string.Equals(x, item.Job.State.Abbr, StringComparison.OrdinalIgnoreCase));
    }
}
