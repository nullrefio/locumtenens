using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;

/// <summary>
/// Everything the clinician's home screen renders, in one request.
/// </summary>
/// <remarks>
/// One request rather than six, because a dashboard that assembles itself from six round trips
/// spends its first second visibly assembling itself. The cost is one wider endpoint; the benefit
/// is a screen that arrives whole.
/// </remarks>
[ReadOnly(true)]
public class ClinicianDashboardModel : AbstractValidatableModel, IModel
{
    [Required]
    public int TotalApplications { get; internal set; }

    [Required]
    public int ActiveApplications { get; internal set; }

    [Required]
    public int InterviewingCount { get; internal set; }

    [Required]
    public int OfferCount { get; internal set; }

    [Required]
    public int SavedJobCount { get; internal set; }

    [Required]
    public int UnreadMessageCount { get; internal set; }

    [Required]
    public int ProfileCompleteness { get; internal set; }

    [Required]
    public List<string> ProfileGaps { get; internal set; } = [];

    [Required]
    public List<ApplicationStatusCountModel> StatusCounts { get; internal set; } = [];

    [Required]
    public List<ClinicianApplicationModel> RecentApplications { get; internal set; } = [];

    /// <summary>Open jobs matching the clinician's own specialty and discipline.</summary>
    [Required]
    public List<JobListModel> RecommendedJobs { get; internal set; } = [];

    [Required]
    public List<JobListModel> RecentSavedJobs { get; internal set; } = [];
}
