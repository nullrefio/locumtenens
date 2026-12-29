using System.Net.Mime;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// The application pipeline — the facility's inbox and both sides' dashboards.
/// </summary>
/// <remarks>
/// Creating an application lives on <see cref="ClinicianController"/> alongside the clinician's
/// other job actions; this controller is what happens to one afterwards. The role attribute on
/// each action is the coarse gate; the service re-derives the caller's facility and re-checks
/// ownership on every single-application route.
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class ApplicationController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "application";
    internal const string FacilityDashboardPath = "facility/dashboard";
    internal const string ClinicianListPath = "clinician";
    internal const string ClinicianDashboardPath = "clinician/dashboard";
    internal const string ArchivePath = "{applicationId:guid}/archive";
    internal const string ResumePath = "{applicationId:guid}/resume";

    [SwaggerOperation(Summary = "Gets the calling facility's application inbox")]
    [HttpGet]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<PaginatedResponseModel<JobApplicationListModel>>> GetApplications([FromQuery, Required] JobApplicationListQueryModel query)
        => Ok(await _mediator.Send(new GetJobApplicationQuery(query)));

    [SwaggerOperation(Summary = "Gets one application in full. Opening it marks it read and promotes New to Reviewed.")]
    [HttpGet("{applicationId:guid}")]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<JobApplicationModel>> GetApplication([FromRoute][Required] Guid applicationId)
        => Ok(await _mediator.Send(new GetApplicationJobApplicationQuery(applicationId)));

    [SwaggerOperation(Summary = "Downloads the applicant's current resume, the same bytes they uploaded")]
    [HttpGet(ResumePath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    [Produces(MediaTypeNames.Application.Octet)]
    public async Task<IActionResult> GetApplicationResume([FromRoute][Required] Guid applicationId)
    {
        var content = await _mediator.Send(new GetApplicationResumeJobApplicationQuery(applicationId));
        return File(content.Content, content.ContentType, content.FileName);
    }

    [SwaggerOperation(Summary = "Moves an application's pipeline stage and/or edits the facility's private note")]
    [HttpPut("{applicationId:guid}")]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<JobApplicationModel>> UpdateApplication(
        [FromRoute][Required] Guid applicationId,
        [FromBody][Required] UpdateJobApplicationStatusModel model)
        => Ok(await _mediator.Send(new UpdateApplicationStatusJobApplicationCommand(applicationId, model)));

    [SwaggerOperation(Summary = "Files an application away, or brings it back. Does not change its stage.")]
    [HttpPut(ArchivePath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<JobApplicationModel>> UpdateArchived(
        [FromRoute][Required] Guid applicationId,
        [FromQuery] bool isArchived = true)
        => Ok(await _mediator.Send(new UpdateApplicationArchivedJobApplicationCommand(applicationId, isArchived)));

    [SwaggerOperation(Summary = "Gets the calling facility's dashboard")]
    [HttpGet(FacilityDashboardPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<FacilityDashboardModel>> GetFacilityDashboard()
        => Ok(await _mediator.Send(new GetFacilityDashboardJobApplicationQuery()));

    [SwaggerOperation(Summary = "Gets the calling clinician's own applications")]
    [HttpGet(ClinicianListPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ListItemsModel<ClinicianApplicationModel>>> GetClinicianApplications()
        => Ok(await _mediator.Send(new GetClinicianApplicationsJobApplicationQuery()));

    [SwaggerOperation(Summary = "Gets the calling clinician's dashboard")]
    [HttpGet(ClinicianDashboardPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianDashboardModel>> GetClinicianDashboard()
        => Ok(await _mediator.Send(new GetClinicianDashboardJobApplicationQuery()));
}
