using MediatR;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// The Admin section's HireHub tab: the API token, a connection test and the Sync button. Site
/// admins only - enforced in <c>AdminHirehubService</c>. The token is write-only: no response ever
/// carries it, only whether one is saved and its last four characters.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class AdminHirehubController(IMediator mediator) : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "admin/hirehub";
    internal const string ConnectionPath = "connection";
    internal const string TokenPath = "token";
    internal const string TestAction = "test";
    internal const string SyncPath = "sync";

    [Authorize(Roles = TokenService.FacilityRole)]
    [SwaggerOperation(Summary = "Gets the HireHub connection: whether a token is saved, its last four characters, the on/off switch, and whether Sync is available (site admins only)")]
    [HttpGet(ConnectionPath)]
    public async Task<ActionResult<AdminHirehubConnectionModel>> GetConnection()
        => Ok(await _mediator.Send(new GetConnectionAdminHirehubQuery()));

    [Authorize(Roles = TokenService.FacilityRole)]
    [SwaggerOperation(Summary = "Saves the HireHub API token (encrypted at rest) and the on/off switch; leave the token out to change only the switch (site admins only)")]
    [HttpPut(ConnectionPath)]
    public async Task<ActionResult<AdminHirehubConnectionModel>> UpdateConnection([Required, FromBody] UpdateHirehubConnectionModel model)
        => Ok(await _mediator.Send(new UpdateConnectionAdminHirehubCommand(model)));

    [Authorize(Roles = TokenService.FacilityRole)]
    [SwaggerOperation(Summary = "Removes the saved HireHub API token (site admins only)")]
    [HttpDelete(ConnectionPath + "/" + TokenPath)]
    public async Task<ActionResult<AdminHirehubConnectionModel>> DeleteToken()
        => Ok(await _mediator.Send(new DeleteTokenAdminHirehubCommand()));

    [Authorize(Roles = TokenService.FacilityRole)]
    [SwaggerOperation(Summary = "Asks HireHub who the saved token belongs to; a failure is returned as the answer, not an error (site admins only)")]
    [HttpPost(ConnectionPath + "/" + TestAction)]
    public async Task<ActionResult<AdminHirehubTestModel>> ExecuteTest()
        => Ok(await _mediator.Send(new TestAdminHirehubCommand()));

    [Authorize(Roles = TokenService.FacilityRole)]
    [SwaggerOperation(Summary = "Queues a sync of users, candidates, jobs and applications to HireHub; a background worker sends them (site admins only; 422 until a token is saved, 409 while a sync is already queued or running)")]
    [HttpPost(SyncPath)]
    public async Task<ActionResult<AdminHirehubSyncModel>> ExecuteSync([Required, FromBody] ExecuteHirehubSyncModel model)
        => Accepted(await _mediator.Send(new SyncAdminHirehubCommand(model)));

    [Authorize(Roles = TokenService.FacilityRole)]
    [SwaggerOperation(Summary = "Lists the most recent syncs, newest first, with per-stage progress (site admins only)")]
    [HttpGet(SyncPath)]
    public async Task<ActionResult<ListItemsModel<AdminHirehubSyncModel>>> GetSyncs()
        => Ok(await _mediator.Send(new GetSyncsAdminHirehubQuery()));
}
