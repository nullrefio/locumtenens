using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// A facility's reusable posting skeletons.
/// </summary>
/// <remarks>
/// Facility-only at class level rather than per action: a clinician has no use for a template, and
/// gating the class keeps that true for every route added here later. The facility itself is never
/// taken from the request — <c>JobTemplateService</c> resolves it from the caller's token, and a
/// template belonging to another facility is a 403 rather than a leak. Which <i>seats</i> may write
/// one is a service-layer decision too; the token carries only the <c>facility</c> role.
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[Authorize(Roles = TokenService.FacilityRole)]
public class JobTemplateController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "job-template";
    internal const string CreateJobPath = "{templateId:guid}/create-job";

    [SwaggerOperation(Summary = "Gets a page of the calling facility's job templates")]
    [HttpGet]
    public async Task<ActionResult<PaginatedResponseModel<JobTemplateListModel>>> GetTemplates(
        [FromQuery, Required] JobTemplateListQueryModel query)
        => Ok(await _mediator.Send(new GetJobTemplateQuery(query)));

    [SwaggerOperation(Summary = "Gets one of the calling facility's job templates in full")]
    [HttpGet("{templateId:guid}")]
    public async Task<ActionResult<JobTemplateModel>> GetTemplate([FromRoute][Required] Guid templateId)
        => Ok(await _mediator.Send(new GetTemplateJobTemplateQuery(templateId)));

    [SwaggerOperation(Summary = "Creates a job template for the calling facility")]
    [HttpPost]
    public async Task<ActionResult<JobTemplateModel>> Create([FromBody][Required] CreateJobTemplateModel model)
        => Ok(await _mediator.Send(new CreateJobTemplateCommand(model)));

    [SwaggerOperation(Summary = "Replaces one of the calling facility's job templates")]
    [HttpPut("{templateId:guid}")]
    public async Task<ActionResult<JobTemplateModel>> Update(
        [FromRoute][Required] Guid templateId,
        [FromBody][Required] UpdateJobTemplateModel model)
        => Ok(await _mediator.Send(new UpdateJobTemplateCommand(templateId, model)));

    [SwaggerOperation(Summary = "Takes down one of the calling facility's job templates")]
    [HttpDelete("{templateId:guid}")]
    public async Task<ActionResult> Delete([FromRoute][Required] Guid templateId)
    {
        await _mediator.Send(new DeleteJobTemplateCommand(templateId));
        return NoContent();
    }

    /// <summary>
    /// Nothing links the posting back to the template afterwards, so editing the template later
    /// never rewrites a job made from it.
    /// </summary>
    [SwaggerOperation(Summary = "Creates a job posting from a template, applying the supplied overrides")]
    [HttpPost(CreateJobPath)]
    public async Task<ActionResult<JobModel>> CreateJobFromTemplate(
        [FromRoute][Required] Guid templateId,
        [FromBody][Required] CreateJobFromTemplateModel model)
        => Ok(await _mediator.Send(new CreateJobFromTemplateJobTemplateCommand(templateId, model)));
}
