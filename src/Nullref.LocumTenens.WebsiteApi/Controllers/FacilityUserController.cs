using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// The facility user's account, and the seats at their facility. Mirrors
/// <see cref="ClinicianController"/>'s shape for the account half.
/// </summary>
/// <remarks>
/// <para>
/// The seat routes are <c>Admin</c>-only except for the list, and that is enforced in
/// <c>FacilityUserService</c> rather than by an attribute: the bearer token carries only
/// <c>clinician</c> or <c>facility</c>, so there is no admin claim for
/// <c>[Authorize(Roles = …)]</c> to test. The role gate here keeps clinicians off the seat routes;
/// the service decides whether the seat behind the token may change anything.
/// </para>
/// <para>
/// The two password-reset routes sit under this controller's path but the service behind them is
/// <b>not</b> facility-specific: <c>PasswordService</c> looks the address up in both login-able
/// tables and reads the account off the token when it is redeemed, so the same two actions belong on
/// <see cref="ClinicianController"/> as well, pointing at the same service. Adding them there is a
/// second route onto one behavior, not a second implementation of it.
/// </para>
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[Authorize(Roles = TokenService.FacilityRole)]
public class FacilityUserController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "facility-user";
    internal const string RegisterPath = "register";
    internal const string LoginPath = "login";
    internal const string ProfilePath = "profile";
    internal const string PasswordPath = "password";
    internal const string ForgotPasswordPath = "password/forgot";
    internal const string ResetPasswordPath = "password/reset";
    internal const string AcceptInvitationPath = "invitation/accept";
    internal const string ContactsPath = "contacts/{facilityId:guid}";
    internal const string SeatsPath = "seats";
    internal const string SeatPath = "seats/{facilityUserId:guid}";
    internal const string SeatRolePath = "seats/{facilityUserId:guid}/role";

    [SwaggerOperation(Summary = "Creates a facility and its founding Admin user, and returns a bearer token")]
    [HttpPost(RegisterPath)]
    [AllowAnonymous]
    public async Task<ActionResult<TokenResultModel>> Create([FromBody][Required] RegisterFacilityUserModel model)
        => Ok(await _mediator.Send(new RegisterFacilityUserCommand(model)));

    [SwaggerOperation(Summary = "Signs a facility user in and returns a bearer token")]
    [HttpPost(LoginPath)]
    [AllowAnonymous]
    public async Task<ActionResult<TokenResultModel>> CreateLogin([FromBody][Required] LoginModel model)
        => Ok(await _mediator.Send(new LoginFacilityUserCommand(model)));

    [SwaggerOperation(Summary = "Gets the calling facility user's own profile")]
    [HttpGet(ProfilePath)]
    public async Task<ActionResult<FacilityUserModel>> GetProfile()
        => Ok(await _mediator.Send(new GetProfileFacilityUserQuery()));

    [SwaggerOperation(Summary = "Replaces the calling facility user's profile")]
    [HttpPut(ProfilePath)]
    public async Task<ActionResult<FacilityUserModel>> UpdateProfile([FromBody][Required] UpdateFacilityUserModel model)
        => Ok(await _mediator.Send(new UpdateProfileFacilityUserCommand(model)));

    [SwaggerOperation(Summary = "Changes the calling facility user's password")]
    [HttpPut(PasswordPath)]
    public async Task<ActionResult> UpdatePassword([FromBody][Required] ChangePasswordModel model)
    {
        await _mediator.Send(new ChangePasswordFacilityUserCommand(model));
        return NoContent();
    }

    /// <summary>
    /// Always answers the same way, whether or not the address is on file. Telling an anonymous
    /// caller that an email is unknown turns this endpoint into a way to enumerate accounts.
    /// </summary>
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

    /// <summary>
    /// Accepting a seat invitation is redeeming the token that came with it, which is the same
    /// operation as a reset — one table, one code path. It gets its own route because the page the
    /// invitation link opens is not the "forgot your password" page, and a client should not have to
    /// know they are the same request to call the right one.
    /// </summary>
    [SwaggerOperation(Summary = "Accepts a facility seat invitation: sets the password, activates the seat and stamps when it was accepted")]
    [HttpPost(AcceptInvitationPath)]
    [AllowAnonymous]
    public async Task<ActionResult> ExecuteInvitationAcceptance([FromBody][Required] ResetPasswordModel model)
    {
        await _mediator.Send(new ResetPasswordCommand(model));
        return NoContent();
    }

    /// <summary>
    /// Deliberately <c>[AllowAnonymous]</c>, same as <c>ClinicianController.GetPublicProfileBySlug</c>:
    /// a clinician's bearer token cannot satisfy this controller's <c>facility</c>-role gate, so the
    /// route is opened up rather than duplicated. What keeps this safe to be public is the payload —
    /// <see cref="FacilityContactModel"/> carries no email, phone, or other direct contact info; see
    /// its doc comment.
    /// </summary>
    [SwaggerOperation(Summary = "Gets the people at a facility a clinician can message")]
    [HttpGet(ContactsPath)]
    [AllowAnonymous]
    public async Task<ActionResult<ListItemsModel<FacilityContactModel>>> GetContacts([FromRoute][Required] Guid facilityId)
        => Ok(await _mediator.Send(new GetFacilityContactsFacilityUserQuery(facilityId)));

    [SwaggerOperation(Summary = "Gets every seat at the calling user's facility, active and inactive (any role may read it)")]
    [HttpGet(SeatsPath)]
    public async Task<ActionResult<ListItemsModel<FacilityUserModel>>> GetFacilityUsers()
        => Ok(await _mediator.Send(new GetSeatsFacilityUserQuery()));

    [SwaggerOperation(Summary = "Invites a seat to the calling user's facility (Admin only; creates an inactive user and sends them a link that sets a password)")]
    [HttpPost(SeatsPath)]
    public async Task<ActionResult<FacilityUserModel>> CreateFacilityUserInvite([FromBody][Required] InviteFacilityUserModel model)
        => Ok(await _mediator.Send(new InviteFacilityUserCommand(model)));

    [SwaggerOperation(Summary = "Changes a seat's role (Admin only; a facility must keep an active Admin)")]
    [HttpPut(SeatRolePath)]
    public async Task<ActionResult<FacilityUserModel>> UpdateFacilityUserRole(
        [FromRoute][Required] Guid facilityUserId,
        [FromBody][Required] UpdateFacilityUserRoleModel model)
        => Ok(await _mediator.Send(new UpdateRoleFacilityUserCommand(facilityUserId, model)));

    /// <summary>
    /// Deactivates the seat rather than deleting the row, so everything the person created stays
    /// attributed to them. Admin only, a facility must keep an active Admin, and an admin cannot do
    /// this to themselves.
    /// </summary>
    [SwaggerOperation(Summary = "Removes a seat from the calling user's facility by deactivating it (Admin only)")]
    [HttpDelete(SeatPath)]
    public async Task<ActionResult> DeleteFacilityUser([FromRoute][Required] Guid facilityUserId)
    {
        await _mediator.Send(new DeleteFacilityUserCommand(facilityUserId));
        return NoContent();
    }
}
