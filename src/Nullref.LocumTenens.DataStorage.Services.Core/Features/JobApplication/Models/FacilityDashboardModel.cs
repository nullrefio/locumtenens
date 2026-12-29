using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;

/// <summary>The facility home screen, in one request. Same reasoning as the clinician's.</summary>
[ReadOnly(true)]
public class FacilityDashboardModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string FacilityName { get; internal set; }

    [Required]
    public int ActiveJobCount { get; internal set; }

    [Required]
    public int TotalApplicationCount { get; internal set; }

    /// <summary>Applications no one has opened yet. The number the whole screen is really about.</summary>
    [Required]
    public int UnreadApplicationCount { get; internal set; }

    [Required]
    public int ApplicationsLast7Days { get; internal set; }

    [Required]
    public int UnreadMessageCount { get; internal set; }

    [Required]
    public List<ApplicationStatusCountModel> StatusCounts { get; internal set; } = [];

    [Required]
    public List<JobApplicationListModel> RecentApplications { get; internal set; } = [];

    [Required]
    public List<FacilityJobApplicationCountModel> TopJobs { get; internal set; } = [];
}
