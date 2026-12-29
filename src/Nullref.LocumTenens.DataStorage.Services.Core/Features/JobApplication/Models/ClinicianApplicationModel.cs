using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;

/// <summary>
/// An application as the clinician who made it sees it.
/// </summary>
/// <remarks>
/// A separate model from <see cref="JobApplicationModel"/> rather than a filtered view of it,
/// because the fields that must never cross the line are easier to get right when they are absent
/// from the type than when they are conditionally nulled in a mapper: there is no
/// <c>FacilityNote</c> here, and no way to add one by accident.
/// </remarks>
[ReadOnly(true)]
public class ClinicianApplicationModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ApplicationId { get; internal set; }

    [Required]
    [EnumDataType(typeof(JobApplicationStatusConstants))]
    public JobApplicationStatusConstants Status { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime AppliedTimestamp { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? StatusChangedTimestamp { get; internal set; }

    /// <summary>
    /// Whether a recruiter has opened it. Shown to the clinician on purpose — "submitted and
    /// unread after nine days" is information they can act on, and hiding it is how a job board
    /// becomes a void people shout into.
    /// </summary>
    [Required]
    public bool IsViewedByFacility { get; internal set; }

    [Required]
    public bool IsWithdrawn { get; internal set; }

    [Required]
    [MaxLength(DbEntity.JobApplication.MaxLengthValues.Text)]
    public string Text { get; internal set; }

    /// <summary>The job applied to, in the same shape the search results use.</summary>
    [Required]
    public JobListModel Job { get; internal set; }
}
