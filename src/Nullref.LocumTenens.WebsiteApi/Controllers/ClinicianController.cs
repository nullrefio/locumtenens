using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// The clinician's account, and the actions they take on jobs.
/// </summary>
/// <remarks>
/// Every authenticated route here is self-only and takes no clinician id — the caller is the
/// bearer token. There is deliberately no "get clinician by id" endpoint: a clinician's full
/// profile is reachable only through an application their own facility received. The one
/// exception is <see cref="GetPublicProfileBySlug"/>: a slug-addressed, anonymous, deliberately
/// narrow public profile page, not an id lookup — see <c>ClinicianPublicProfileModel</c>.
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[Authorize(Roles = TokenService.ClinicianRole)]
public class ClinicianController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "clinician";
    internal const string RegisterPath = "register";
    internal const string LoginPath = "login";
    internal const string ProfilePath = "profile";
    internal const string PublicProfileSlugPath = "profile/slug/{slug}";
    internal const string PasswordPath = "password";
    internal const string ForgotPasswordPath = "password/forgot";
    internal const string ResetPasswordPath = "password/reset";
    internal const string ActionIdsPath = "jobs/action-ids";
    internal const string SavedJobsPath = "jobs/saved";
    internal const string SaveJobPath = "jobs/{jobId:guid}/save";
    internal const string ApplyPath = "jobs/{jobId:guid}/apply";
    internal const string WithdrawPath = "jobs/{jobId:guid}/withdraw";

    [SwaggerOperation(Summary = "Creates a clinician account and returns a bearer token")]
    [HttpPost(RegisterPath)]
    [AllowAnonymous]
    public async Task<ActionResult<TokenResultModel>> Create([FromBody][Required] RegisterClinicianModel model)
        => Ok(await _mediator.Send(new RegisterClinicianCommand(model)));

    [SwaggerOperation(Summary = "Signs a clinician in and returns a bearer token")]
    [HttpPost(LoginPath)]
    [AllowAnonymous]
    public async Task<ActionResult<TokenResultModel>> CreateLogin([FromBody][Required] LoginModel model)
        => Ok(await _mediator.Send(new LoginClinicianCommand(model)));

    /// <remarks>
    /// The same two actions exist on <see cref="FacilityUserController"/> and reach the same
    /// <see cref="IPasswordService"/>, which is account-agnostic — it finds the address in whichever
    /// of the two login-able tables holds it. They are duplicated as routes rather than shared
    /// because a clinician who has forgotten their password should not be sent to a URL with
    /// "facility-user" in it, and because the two portals are separate front doors on this site.
    /// One behavior, two doors; never two implementations.
    /// </remarks>
    [SwaggerOperation(Summary = "Sends a password reset link (answers identically whether or not the address is on file)")]
    [HttpPost(ForgotPasswordPath)]
    [AllowAnonymous]
    public async Task<ActionResult> CreatePasswordResetRequest([FromBody][Required] ForgotPasswordModel model)
    {
        await _mediator.Send(new RequestResetPasswordCommand(model));
        return NoContent();
    }

    [SwaggerOperation(Summary = "Sets a new password using a reset token")]
    [HttpPost(ResetPasswordPath)]
    [AllowAnonymous]
    public async Task<ActionResult> ExecutePasswordReset([FromBody][Required] ResetPasswordModel model)
    {
        await _mediator.Send(new ResetPasswordCommand(model));
        return NoContent();
    }

    [SwaggerOperation(Summary = "Gets the calling clinician's own profile")]
    [HttpGet(ProfilePath)]
    public async Task<ActionResult<ClinicianModel>> GetProfile()
        => Ok(await _mediator.Send(new GetProfileClinicianQuery()));

    [SwaggerOperation(Summary = "Gets a clinician's public profile page by its URL slug")]
    [HttpGet(PublicProfileSlugPath)]
    [AllowAnonymous]
    public async Task<ActionResult<ClinicianPublicProfileModel>> GetPublicProfileBySlug([FromRoute][Required] string slug)
        => Ok(await _mediator.Send(new GetPublicProfileClinicianQuery(slug)));

    [SwaggerOperation(Summary = "Replaces the calling clinician's profile")]
    [HttpPut(ProfilePath)]
    public async Task<ActionResult<ClinicianModel>> UpdateProfile([FromBody][Required] UpdateClinicianModel model)
        => Ok(await _mediator.Send(new UpdateProfileClinicianCommand(model)));

    [SwaggerOperation(Summary = "Changes the calling clinician's password")]
    [HttpPut(PasswordPath)]
    public async Task<ActionResult> UpdatePassword([FromBody][Required] ChangePasswordModel model)
    {
        await _mediator.Send(new ChangePasswordClinicianCommand(model));
        return NoContent();
    }

    [SwaggerOperation(Summary = "Gets the job ids the caller has saved, applied to, or withdrawn from")]
    [HttpGet(ActionIdsPath)]
    public async Task<ActionResult<ClinicianJobActionIdsModel>> GetJobActionIds()
        => Ok(await _mediator.Send(new GetJobActionIdsClinicianQuery()));

    [SwaggerOperation(Summary = "Gets the caller's saved jobs")]
    [HttpGet(SavedJobsPath)]
    public async Task<ActionResult<ListItemsModel<JobListModel>>> GetSavedJobs()
        => Ok(await _mediator.Send(new GetSavedJobsClinicianQuery()));

    [SwaggerOperation(Summary = "Saves a job for the caller")]
    [HttpPut(SaveJobPath)]
    public async Task<ActionResult> UpdateSaveJob([FromRoute][Required] Guid jobId)
    {
        await _mediator.Send(new SaveJobClinicianCommand(jobId));
        return NoContent();
    }

    [SwaggerOperation(Summary = "Removes a job from the caller's saved list")]
    [HttpDelete(SaveJobPath)]
    public async Task<ActionResult> DeleteSaveJob([FromRoute][Required] Guid jobId)
    {
        await _mediator.Send(new UnsaveJobClinicianCommand(jobId));
        return NoContent();
    }

    [SwaggerOperation(Summary = "Applies to a job, opening a conversation with the facility")]
    [HttpPost(ApplyPath)]
    public async Task<ActionResult> CreateApplication([FromRoute][Required] Guid jobId, [FromBody][Required] ApplyJobModel model)
    {
        await _mediator.Send(new ApplyJobClinicianCommand(jobId, model));
        return NoContent();
    }

    [SwaggerOperation(Summary = "Withdraws the caller's application to a job")]
    [HttpPut(WithdrawPath)]
    public async Task<ActionResult> UpdateWithdraw([FromRoute][Required] Guid jobId)
    {
        await _mediator.Send(new WithdrawApplicationClinicianCommand(jobId));
        return NoContent();
    }
}
