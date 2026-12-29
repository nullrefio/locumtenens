using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// Facility organizations. Reads are public — a facility page is a landing page. There is no
/// create and no delete: a facility is born with its first user at sign-up, and deleting one would
/// orphan every posting and application ever made against it.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class FacilityController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "facility";
    internal const string SlugPath = "slug/{slug}";
    internal const string MinePath = "mine";

    [SwaggerOperation(Summary = "Gets one facility by id")]
    [HttpGet("{facilityId:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<FacilityModel>> GetFacility([FromRoute][Required] Guid facilityId)
        => Ok(await _mediator.Send(new GetFacilityQuery(facilityId)));

    [SwaggerOperation(Summary = "Gets one facility by its URL slug")]
    [HttpGet(SlugPath)]
    [AllowAnonymous]
    public async Task<ActionResult<FacilityModel>> GetFacilityBySlug([FromRoute][Required] string slug)
        => Ok(await _mediator.Send(new GetBySlugFacilityQuery(slug)));

    [SwaggerOperation(Summary = "Gets the calling user's own facility")]
    [HttpGet(MinePath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<FacilityModel>> GetMine()
        => Ok(await _mediator.Send(new GetOwnFacilityQuery()));

    [SwaggerOperation(Summary = "Updates the calling user's own facility")]
    [HttpPut(MinePath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<FacilityModel>> UpdateMine([FromBody][Required] UpdateFacilityModel model)
        => Ok(await _mediator.Send(new UpdateOwnFacilityCommand(model)));
}
