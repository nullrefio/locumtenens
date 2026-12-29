using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

/// <summary>
/// The full posting. A strict superset of <see cref="JobListModel"/> — keep it that way, so the
/// detail page never has to fetch a second time for a field the card already showed.
/// </summary>
[ReadOnly(true)]
public class JobModel : JobListModel
{
    [Required]
    public List<string> Requirements { get; internal set; } = [];

    [Required]
    public List<string> Description { get; internal set; } = [];

    /// <summary>
    /// The short scannable bullets at the top of the detail page ("Hotel and rental car covered",
    /// "No prescribing required"). Separate from <see cref="Description"/> because they are the
    /// part a clinician reads before deciding to read anything else.
    /// </summary>
    [Required]
    public List<string> Highlights { get; internal set; } = [];

    [Required]
    public bool IsBoardCertificationRequired { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Setting)]
    public string? FacilitySetting { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.City)]
    public string? FacilityCity { get; internal set; }

    public int? FacilityBedCount { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Slug)]
    public string? FacilitySlug { get; internal set; }

    /// <summary>
    /// Null on a public read. The ZIP is an input to geocoding rather than something a clinician
    /// is shown — the city, state and the map pin are what a job page says about where it is — but
    /// the facility editing its own posting needs to see what it typed.
    /// </summary>
    [MaxLength(DbEntity.Job.MaxLengthValues.Zip)]
    public string? Zip { get; internal set; }

    /// <summary>Set when the posting reached <see cref="JobStatusConstants.Filled"/>.</summary>
    [LocalDateTimeRange]
    public NodaTime.LocalDateTime? FilledDate { get; internal set; }

    /// <summary>
    /// The calling clinician's best path to practising in this job's state under this job's
    /// credential, from the License Planner. Null when the caller is signed out or is not a
    /// clinician, and always null on every read except the public detail reads
    /// (<c>jobs/{jobId}</c> and <c>jobs/reference/{referenceId}</c>): it is not on
    /// <see cref="JobListModel"/>, so a list or search never pays for it.
    /// </summary>
    [EnumDataType(typeof(LicensePathConstants))]
    public LicensePathConstants? LicensePathForCaller { get; internal set; }
}
