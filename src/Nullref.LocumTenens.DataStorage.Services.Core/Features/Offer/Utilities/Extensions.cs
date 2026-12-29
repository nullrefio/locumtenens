using Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Utilities;

public static class Extensions
{
    /// <summary>
    /// Everything the two offer mappers touch, plus the <c>Job</c> that
    /// <c>OfferService.FillJobIfPositionsExhausted</c> writes to. Lazy loading is off, so a query
    /// that skips one of these throws in the mapper rather than rendering blank.
    /// </summary>
    public static IQueryable<DbEntity.Offer> WithOfferIncludes(this IQueryable<DbEntity.Offer> source)
        => source
            .Include(x => x.JobApplication).ThenInclude(x => x.Job).ThenInclude(x => x.Facility)
            .Include(x => x.JobApplication).ThenInclude(x => x.Clinician);

    /// <summary>
    /// The status an offer actually has today.
    /// </summary>
    /// <remarks>
    /// An <see cref="OfferStatusConstants.Extended"/> offer past its <c>ExpiresOn</c> is
    /// <see cref="OfferStatusConstants.Expired"/>, computed here rather than written by a sweeper —
    /// there is no scheduler in this solution, and an offer that is only expired once something has
    /// run is an offer a clinician can accept a week late. Every other stored status stands as it
    /// is: a <see cref="OfferStatusConstants.Draft"/> is not out with anybody yet, and an answered
    /// or rescinded offer has an outcome that a date cannot overwrite.
    /// </remarks>
    public static OfferStatusConstants EffectiveStatus(this DbEntity.Offer item, DateTime nowUtc)
        => item.Status == OfferStatusConstants.Extended && item.ExpiresOn is { } expiresOn && expiresOn < nowUtc
            ? OfferStatusConstants.Expired
            : item.Status;

    /// <summary>The one test both response endpoints ask: is this offer still live with the clinician?</summary>
    public static bool IsLiveWithClinician(this DbEntity.Offer item, DateTime nowUtc)
        => item.EffectiveStatus(nowUtc) == OfferStatusConstants.Extended;

    /// <summary>
    /// The facility's view. Requires the application (with its job and clinician) to be included.
    /// </summary>
    public static OfferModel ToModel(this DbEntity.Offer item, DateTime nowUtc)
    {
        return new OfferModel
        {
            OfferId = item.Id,
            ApplicationId = item.JobApplicationId,
            JobId = item.JobApplication.JobId,
            JobReferenceId = item.JobApplication.Job.ReferenceId,
            JobTitle = item.JobApplication.Job.Title,
            ClinicianId = item.JobApplication.ClinicianId,
            ClinicianName = $"{item.JobApplication.Clinician.FirstName} {item.JobApplication.Clinician.LastName}",
            Status = item.EffectiveStatus(nowUtc),
            RecordedStatus = item.Status,
            CompValue = item.CompValue,
            CompUnit = item.CompUnit,
            StartDate = item.StartDate.ToLocalDateTime(),
            DurationWeeks = item.DurationWeeks,
            HoursPerWeek = item.HoursPerWeek,
            ExpiresOn = item.ExpiresOn?.ToLocalDateTime(),
            Terms = item.Terms,
            ClinicianResponseNote = item.ClinicianResponseNote,
            ExtendedTimestamp = item.ExtendedTimestamp?.ToLocalDateTime(),
            RespondedTimestamp = item.RespondedTimestamp?.ToLocalDateTime(),
            StatusChangedTimestamp = item.StatusChangedTimestamp.ToLocalDateTime(),
            CreatedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
        };
    }

    /// <summary>
    /// The clinician's view. Carries no facility note of any kind and no
    /// <c>RecordedStatus</c> — the person the offer is about sees the offer as it stands, not the
    /// facility's bookkeeping behind it.
    /// </summary>
    public static ClinicianOfferModel ToClinicianModel(this DbEntity.Offer item, DateTime nowUtc)
    {
        var status = item.EffectiveStatus(nowUtc);

        return new ClinicianOfferModel
        {
            OfferId = item.Id,
            ApplicationId = item.JobApplicationId,
            JobId = item.JobApplication.JobId,
            JobReferenceId = item.JobApplication.Job.ReferenceId,
            JobTitle = item.JobApplication.Job.Title,
            Facility = item.JobApplication.Job.Facility.Name,
            Status = status,
            CompValue = item.CompValue,
            CompUnit = item.CompUnit,
            StartDate = item.StartDate.ToLocalDateTime(),
            DurationWeeks = item.DurationWeeks,
            HoursPerWeek = item.HoursPerWeek,
            ExpiresOn = item.ExpiresOn?.ToLocalDateTime(),
            AwaitingResponse = status == OfferStatusConstants.Extended,
            Terms = item.Terms,
            ClinicianResponseNote = item.ClinicianResponseNote,
            ExtendedTimestamp = item.ExtendedTimestamp?.ToLocalDateTime(),
            RespondedTimestamp = item.RespondedTimestamp?.ToLocalDateTime(),
            StatusChangedTimestamp = item.StatusChangedTimestamp.ToLocalDateTime(),
        };
    }
}
