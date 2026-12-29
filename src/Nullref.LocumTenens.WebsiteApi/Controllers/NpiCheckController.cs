using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// The signed-in clinician's NPI check against the public registry. Self-only: the caller is the
/// bearer token and no route takes a clinician id. A facility never reaches this; it sees only the
/// status on an applicant card.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[Authorize(Roles = TokenService.ClinicianRole)]
public class NpiCheckController(IMediator mediator) : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "npi-check";

    [SwaggerOperation(Summary = "Gets the stored result of the clinician's NPI check without contacting the registry")]
    [HttpGet]
    public async Task<ActionResult<NpiCheckModel>> GetStatus()
        => Ok(await _mediator.Send(new GetStatusNpiCheckQuery()));

    [SwaggerOperation(Summary = "Checks the clinician's NPI number and last name against the NPI registry now; an unreachable registry changes nothing and is reported in the result")]
    [HttpPost]
    public async Task<ActionResult<NpiCheckModel>> ExecuteCheck()
        => Ok(await _mediator.Send(new CheckNpiCheckCommand()));
}
