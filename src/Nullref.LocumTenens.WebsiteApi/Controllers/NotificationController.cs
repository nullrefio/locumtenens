using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// Push registration for whoever is signed in.
/// </summary>
/// <remarks>
/// <para>
/// Class-level <c>[Authorize]</c> with no role gate, deliberately: the bearer token carries only a
/// user key, both login-able account types register the same way, and <c>DeviceTokenService</c>
/// resolves which kind of account it belongs to. Do not add a clinician-side and a facility-side
/// copy of these three routes.
/// </para>
/// <para>
/// Nothing here passes the caller down. <c>UserContextMiddleware</c> puts the id from the validated
/// token on the request's <c>IUserContextService.UserId</c> and the service reads it from there.
/// </para>
/// <para>
/// Registering a device is all this does. Nothing in this solution sends to one — see
/// <c>LoggingNotificationService</c>, which resolves recipients and tokens for real and then logs
/// what it would have delivered.
/// </para>
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[Authorize]
public class NotificationController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "notification";
    internal const string DevicePath = "device";

    [SwaggerOperation(Summary = "Registers or refreshes this device's push token for the calling user (safe to call on every launch)")]
    [HttpPost(DevicePath)]
    public async Task<ActionResult<DeviceTokenModel>> CreateDevice([FromBody][Required] RegisterDeviceTokenModel model)
        => Ok(await _mediator.Send(new RegisterDeviceDeviceTokenCommand(model)));

    [SwaggerOperation(Summary = "Gets the calling user's registered devices (the tokens themselves are masked)")]
    [HttpGet(DevicePath)]
    public async Task<ActionResult<ListItemsModel<DeviceTokenModel>>> GetDevices()
        => Ok(await _mediator.Send(new GetDevicesDeviceTokenQuery()));

    /// <summary>
    /// The token travels in the query string rather than a body: a DELETE with a body is
    /// inconsistently supported across HTTP clients and proxies, and the value is already a
    /// capability the caller holds rather than a secret this request is establishing.
    /// </summary>
    [SwaggerOperation(Summary = "Unregisters a push token belonging to the calling user")]
    [HttpDelete(DevicePath)]
    public async Task<ActionResult> DeleteDevice([FromQuery][Required] string token)
    {
        await _mediator.Send(new UnregisterDeviceDeviceTokenCommand(token));
        return NoContent();
    }
}
