using Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Utilities;

public static class Extensions
{
    /// <summary>
    /// Everything the two interview mappers touch. Lazy loading is off, so a query that skips one
    /// of these throws in the mapper rather than rendering blank.
    /// </summary>
    public static IQueryable<DbEntity.Interview> WithInterviewIncludes(this IQueryable<DbEntity.Interview> source)
        => source
            .Include(x => x.SlotList)
            .Include(x => x.JobApplication).ThenInclude(x => x.Job).ThenInclude(x => x.Facility)
            .Include(x => x.JobApplication).ThenInclude(x => x.Clinician);

    /// <summary>
    /// The rounds that are still live — the ones a clinician can still answer and the facility can
    /// still move. The other four (<see cref="InterviewStatusConstants.Declined"/>,
    /// <see cref="InterviewStatusConstants.Completed"/>,
    /// <see cref="InterviewStatusConstants.Cancelled"/>,
    /// <see cref="InterviewStatusConstants.NoShow"/>) are outcomes, and an outcome is never
    /// deleted — it is what the application timeline is made of.
    /// </summary>
    public static readonly InterviewStatusConstants[] OpenStatuses =
    [
        InterviewStatusConstants.Proposed,
        InterviewStatusConstants.Confirmed,
        InterviewStatusConstants.Rescheduled,
    ];

    public static bool IsOpen(this InterviewStatusConstants item) => OpenStatuses.Contains(item);

    /// <summary>True while the ball is in the clinician's court.</summary>
    public static bool IsAwaitingClinician(this InterviewStatusConstants item)
        => item is InterviewStatusConstants.Proposed or InterviewStatusConstants.Rescheduled;

    public static InterviewSlotModel ToModel(this DbEntity.InterviewSlot item)
    {
        return new InterviewSlotModel
        {
            InterviewSlotId = item.Id,
            ProposedStart = item.ProposedStart.ToLocalDateTime(),
            DurationMinutes = item.DurationMinutes,
            IsSelected = item.IsSelected,
        };
    }

    /// <summary>
    /// The facility's view. Requires the application (with its job and clinician) and the slot list
    /// to be included.
    /// </summary>
    public static InterviewModel ToModel(this DbEntity.Interview item)
    {
        return new InterviewModel
        {
            InterviewId = item.Id,
            ApplicationId = item.JobApplicationId,
            JobId = item.JobApplication.JobId,
            JobReferenceId = item.JobApplication.Job.ReferenceId,
            JobTitle = item.JobApplication.Job.Title,
            ClinicianId = item.JobApplication.ClinicianId,
            ClinicianName = $"{item.JobApplication.Clinician.FirstName} {item.JobApplication.Clinician.LastName}",
            Round = item.Round,
            Mode = item.Mode,
            Status = item.Status,
            ScheduledStart = item.ScheduledStart?.ToLocalDateTime(),
            DurationMinutes = item.DurationMinutes,
            Location = item.Location,
            MeetingUrl = item.MeetingUrl,
            FacilityNote = item.FacilityNote,
            ClinicianNote = item.ClinicianNote,
            StatusChangedTimestamp = item.StatusChangedTimestamp.ToLocalDateTime(),
            CreatedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
            Slots = item.SlotList.OrderBy(x => x.ProposedStart).Select(x => x.ToModel()).ToList(),
        };
    }

    /// <summary>
    /// The clinician's view. Maps a different shape from <see cref="ToModel(DbEntity.Interview)"/>
    /// so the facility's private note cannot reach the person it is about — this and the offer
    /// mapper are the only places that decision is made.
    /// </summary>
    public static ClinicianInterviewModel ToClinicianModel(this DbEntity.Interview item)
    {
        return new ClinicianInterviewModel
        {
            InterviewId = item.Id,
            ApplicationId = item.JobApplicationId,
            JobId = item.JobApplication.JobId,
            JobReferenceId = item.JobApplication.Job.ReferenceId,
            JobTitle = item.JobApplication.Job.Title,
            Facility = item.JobApplication.Job.Facility.Name,
            Round = item.Round,
            Mode = item.Mode,
            Status = item.Status,
            ScheduledStart = item.ScheduledStart?.ToLocalDateTime(),
            DurationMinutes = item.DurationMinutes,
            Location = item.Location,
            MeetingUrl = item.MeetingUrl,
            ClinicianNote = item.ClinicianNote,
            AwaitingResponse = item.Status.IsAwaitingClinician(),
            StatusChangedTimestamp = item.StatusChangedTimestamp.ToLocalDateTime(),
            CreatedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
            Slots = item.SlotList.OrderBy(x => x.ProposedStart).Select(x => x.ToModel()).ToList(),
        };
    }
}
