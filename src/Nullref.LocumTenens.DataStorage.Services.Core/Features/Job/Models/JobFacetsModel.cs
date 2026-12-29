using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

/// <summary>
/// Live job counts across all three taxonomy axes in one response.
/// </summary>
/// <remarks>
/// One endpoint rather than three, because every page that wants one wants all of them: the home
/// page's "browse by" panels, the search page's filter sidebar and every SEO landing page's
/// related-links block all render specialty, discipline and state counts together. Three requests
/// for three <c>GROUP BY</c>s over the same table is three times the latency for no benefit.
/// </remarks>
[ReadOnly(true)]
public class JobFacetsModel : AbstractValidatableModel, IModel
{
    [Required]
    public int TotalJobs { get; internal set; }

    [Required]
    public List<JobFacetModel> Specialties { get; internal set; } = [];

    [Required]
    public List<JobFacetModel> Disciplines { get; internal set; } = [];

    [Required]
    public List<JobFacetModel> States { get; internal set; } = [];
}
