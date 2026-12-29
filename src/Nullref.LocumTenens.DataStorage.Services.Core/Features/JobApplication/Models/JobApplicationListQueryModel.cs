using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;

public class JobApplicationListQueryModel : PagingCriteriaModel, IValidatableObject
{
    public List<JobApplicationStatusConstants>? StatusFilter { get; set; }

    public Guid? JobFilter { get; set; }

    public bool? IsUnread { get; set; }

    public bool? IsWithdrawn { get; set; }

    /// <summary>
    /// Defaults to false rather than null: an inbox opens on the live pipeline, and archived
    /// applications are something you go looking for.
    /// </summary>
    public bool? IsArchived { get; set; } = false;

    /// <summary>
    /// "Licensed or compact-eligible" (LP-D8): <c>true</c> keeps applicants whose License Planner
    /// path to the job's state is already licensed, covered by a multistate license, a practice
    /// privilege or an expedited compact license; <c>false</c> keeps the rest; null does not
    /// filter. A separate filter from "licensed in this state" (<see cref="JobApplicationListModel.IsLicensedInJobState"/>),
    /// never merged with it, so a facility always knows which one it is looking at.
    /// </summary>
    public bool? CompactEligible { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
