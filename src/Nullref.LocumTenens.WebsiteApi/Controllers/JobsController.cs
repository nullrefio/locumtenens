using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// Job search and job postings.
/// </summary>
/// <remarks>
/// The reads are anonymous by design — requiring a sign-in to look at jobs is how a job board gets
/// no traffic. The writes carry <c>[Authorize(Roles = "facility")]</c>, and both the owning
/// facility and the caller's seat role are derived from the token inside the service rather than
/// accepted here. That is why there is no seat role on any route: the rule is about the row being
/// written, not the endpoint being called.
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class JobsController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "jobs";
    internal const string SearchPath = "search";
    internal const string FeaturedPath = "featured";
    internal const string FacetsPath = "facets";
    internal const string ReferencePath = "reference/{referenceId}";
    internal const string RelatedPath = "{jobId:guid}/related";
    internal const string ViewPath = "{jobId:guid}/view";
    internal const string MinePath = "mine";
    internal const string MineItemPath = "mine/{jobId:guid}";
    internal const string StatusPath = "{jobId:guid}/status/{status}";
    internal const string DuplicatePath = "{jobId:guid}/duplicate";
    internal const string BulkStatusPath = "bulk-status";

    [SwaggerOperation(Summary = "Searches active job postings, optionally within a mile radius of a place")]
    [HttpGet(SearchPath)]
    [AllowAnonymous]
    public async Task<ActionResult<PaginatedResponseModel<JobListModel>>> GetSearch([FromQuery, Required] JobListQueryModel query)
        => Ok(await _mediator.Send(new GetJobQuery(query)));

    [SwaggerOperation(Summary = "Gets the featured job postings for the home page")]
    [HttpGet(FeaturedPath)]
    [AllowAnonymous]
    public async Task<ActionResult<ListItemsModel<JobListModel>>> GetFeatured([FromQuery] int take = 8)
        => Ok(await _mediator.Send(new GetFeaturedJobQuery(take)));

    [SwaggerOperation(Summary = "Gets live job counts by specialty, discipline and state")]
    [HttpGet(FacetsPath)]
    [AllowAnonymous]
    public async Task<ActionResult<JobFacetsModel>> GetFacets()
        => Ok(await _mediator.Send(new GetFacetsJobQuery()));

    [SwaggerOperation(Summary = "Gets one job posting by its id")]
    [HttpGet("{jobId:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<JobModel>> GetJob([FromRoute][Required] Guid jobId)
        => Ok(await _mediator.Send(new FindJobQuery(jobId)));

    [SwaggerOperation(Summary = "Gets one job posting by its public reference id, with or without the 'job-' prefix")]
    [HttpGet(ReferencePath)]
    [AllowAnonymous]
    public async Task<ActionResult<JobModel>> GetJobByReference([FromRoute][Required] string referenceId)
        => Ok(await _mediator.Send(new GetByReferenceIdJobQuery(referenceId)));

    [SwaggerOperation(Summary = "Gets similar job postings, in-state first")]
    [HttpGet(RelatedPath)]
    [AllowAnonymous]
    public async Task<ActionResult<ListItemsModel<JobListModel>>> GetRelated([FromRoute][Required] Guid jobId, [FromQuery] int take = 6)
        => Ok(await _mediator.Send(new GetRelatedJobQuery(jobId, take)));

    /// <remarks>
    /// Separate from the detail read on purpose — see <c>JobService.RecordView</c>. It answers 204
    /// whatever happened, including for a posting that is gone: this is telemetry from a page that
    /// has already rendered, and there is nothing a client could usefully do with a failure.
    /// </remarks>
    [SwaggerOperation(Summary = "Records one view of a published job posting")]
    [HttpPost(ViewPath)]
    [AllowAnonymous]
    public async Task<ActionResult> CreateJobViewNoReturn([FromRoute][Required] Guid jobId)
    {
        await _mediator.Send(new RecordViewJobCommand(jobId));
        return NoContent();
    }

    [SwaggerOperation(Summary = "Gets the calling facility's own postings, in every status except deleted")]
    [HttpGet(MinePath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<PaginatedResponseModel<JobListModel>>> GetMine([FromQuery, Required] JobListQueryModel query)
        => Ok(await _mediator.Send(new GetMineJobQuery(query)));

    /// <remarks>
    /// The employer's edit screen cannot use the public read: a draft it has never published would
    /// 404 there, and that is precisely the posting it is trying to finish.
    /// </remarks>
    [SwaggerOperation(Summary = "Gets one of the calling facility's own postings, whatever its status")]
    [HttpGet(MineItemPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<JobModel>> GetMineJob([FromRoute][Required] Guid jobId)
        => Ok(await _mediator.Send(new FindMineJobQuery(jobId)));

    [SwaggerOperation(Summary = "Creates a job posting for the calling facility, as a draft unless asked to publish")]
    [HttpPost]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<JobModel>> Create([FromBody][Required] CreateJobModel model)
        => Ok(await _mediator.Send(new CreateJobCommand(model)));

    [SwaggerOperation(Summary = "Replaces one of the calling facility's job postings and re-geocodes it")]
    [HttpPut("{jobId:guid}")]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<JobModel>> Update([FromRoute][Required] Guid jobId, [FromBody][Required] UpdateJobModel model)
        => Ok(await _mediator.Send(new UpdateJobCommand(jobId, model)));

    [SwaggerOperation(Summary = "Moves one of the calling facility's postings through the publishing workflow")]
    [HttpPost(StatusPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<JobModel>> ExecuteStatus(
        [FromRoute][Required] Guid jobId,
        [FromRoute][Required] JobStatusConstants status)
        => Ok(await _mediator.Send(new SetStatusJobCommand(jobId, status)));

    [SwaggerOperation(Summary = "Moves several of the calling facility's postings to one status")]
    [HttpPost(BulkStatusPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<BulkJobStatusResultModel>> ExecuteBulkStatus([FromBody][Required] BulkJobStatusModel model)
        => Ok(await _mediator.Send(new SetBulkStatusJobCommand(model)));

    [SwaggerOperation(Summary = "Copies one of the calling facility's postings into a fresh draft")]
    [HttpPost(DuplicatePath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<JobModel>> ExecuteDuplicate([FromRoute][Required] Guid jobId)
        => Ok(await _mediator.Send(new DuplicateJobCommand(jobId)));

    [SwaggerOperation(Summary = "Takes down one of the calling facility's job postings")]
    [HttpDelete("{jobId:guid}")]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult> Delete([FromRoute][Required] Guid jobId)
    {
        await _mediator.Send(new DeleteJobCommand(jobId));
        return NoContent();
    }
}
