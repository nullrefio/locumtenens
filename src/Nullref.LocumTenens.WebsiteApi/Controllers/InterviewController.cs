using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// Interview scheduling — both sides of it, on one controller.
/// </summary>
/// <remarks>
/// <para>
/// The role attribute on each action is the coarse gate: a facility token cannot reach the
/// clinician's two actions and a clinician token cannot reach the facility's. Which <i>seat</i>
/// inside a facility may write is settled in <c>InterviewService</c> and never in a token — see
/// <c>FacilityUserRole</c> for why a role baked into a token issued an hour ago is a role that
/// survives being revoked. The service also re-checks that every round belongs to the caller's own
/// facility, so a guessed id from another facility is a 403 rather than a leak.
/// </para>
/// <para>
/// Nothing here deletes. A cancelled, declined, completed or no-show round stays on the record
/// because the application timeline is made of exactly these rows.
/// </para>
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class InterviewController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "interview";
    internal const string ApplicationPath = "application/{applicationId:guid}";
    internal const string UpcomingPath = "upcoming";
    internal const string ClinicianListPath = "clinician";
    internal const string RescheduleAction = "{interviewId:guid}/reschedule";
    internal const string CancelAction = "{interviewId:guid}/cancel";
    internal const string CompleteAction = "{interviewId:guid}/complete";
    internal const string NoShowAction = "{interviewId:guid}/no-show";
    internal const string SelectSlotAction = "{interviewId:guid}/select-slot";
    internal const string DeclineAction = "{interviewId:guid}/decline";

    [SwaggerOperation(Summary = "Gets every interview round on one of the calling facility's applications, oldest round first")]
    [HttpGet(ApplicationPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<ListItemsModel<InterviewModel>>> GetInterviewsForApplication(
        [FromRoute][Required] Guid applicationId)
        => Ok(await _mediator.Send(new GetForApplicationInterviewQuery(applicationId)));

    [SwaggerOperation(Summary = "Gets the calling facility's upcoming interviews, soonest first")]
    [HttpGet(UpcomingPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<ListItemsModel<InterviewModel>>> GetUpcomingInterviews([FromQuery] int take = 25)
        => Ok(await _mediator.Send(new GetUpcomingInterviewQuery(take)));

    [SwaggerOperation(Summary = "Proposes two to five interview times, moving the application to Interviewing")]
    [HttpPost(ApplicationPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<InterviewModel>> CreateInterview(
        [FromRoute][Required] Guid applicationId,
        [FromBody][Required] ProposeInterviewModel model)
        => Ok(await _mediator.Send(new ProposeInterviewCommand(applicationId, model)));

    [SwaggerOperation(Summary = "Proposes a fresh set of times for an interview, clearing whatever time was confirmed")]
    [HttpPost(RescheduleAction)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<InterviewModel>> ExecuteRescheduleInterview(
        [FromRoute][Required] Guid interviewId,
        [FromBody][Required] RescheduleInterviewModel model)
        => Ok(await _mediator.Send(new RescheduleInterviewCommand(interviewId, model)));

    [SwaggerOperation(Summary = "Cancels an interview, optionally recording why")]
    [HttpPost(CancelAction)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<InterviewModel>> ExecuteCancelInterview(
        [FromRoute][Required] Guid interviewId,
        [FromBody][Required] InterviewOutcomeModel model)
        => Ok(await _mediator.Send(new CancelInterviewCommand(interviewId, model)));

    [SwaggerOperation(Summary = "Marks an interview completed, optionally recording how it went")]
    [HttpPost(CompleteAction)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<InterviewModel>> ExecuteCompleteInterview(
        [FromRoute][Required] Guid interviewId,
        [FromBody][Required] InterviewOutcomeModel model)
        => Ok(await _mediator.Send(new CompleteInterviewCommand(interviewId, model)));

    [SwaggerOperation(Summary = "Marks a confirmed interview a no-show")]
    [HttpPost(NoShowAction)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<InterviewModel>> ExecuteNoShowInterview(
        [FromRoute][Required] Guid interviewId,
        [FromBody][Required] InterviewOutcomeModel model)
        => Ok(await _mediator.Send(new MarkNoShowInterviewCommand(interviewId, model)));

    [SwaggerOperation(Summary = "Gets the calling clinician's own interview invitations")]
    [HttpGet(ClinicianListPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ListItemsModel<ClinicianInterviewModel>>> GetClinicianInterviews()
        => Ok(await _mediator.Send(new GetForClinicianInterviewQuery()));

    [SwaggerOperation(Summary = "Picks one of the proposed times, confirming the interview. The clinician's route alone.")]
    [HttpPost(SelectSlotAction)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianInterviewModel>> ExecuteSelectInterviewSlot(
        [FromRoute][Required] Guid interviewId,
        [FromBody][Required] SelectInterviewSlotModel model)
        => Ok(await _mediator.Send(new SelectSlotInterviewCommand(interviewId, model)));

    [SwaggerOperation(Summary = "Declines an interview invitation, optionally saying why")]
    [HttpPost(DeclineAction)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianInterviewModel>> ExecuteDeclineInterview(
        [FromRoute][Required] Guid interviewId,
        [FromBody][Required] DeclineInterviewModel model)
        => Ok(await _mediator.Send(new DeclineInterviewCommand(interviewId, model)));
}
