using MediatR;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// Clinician-supply figures from the public NPI registry (npidata.cc), beside this site's own open
/// postings. The brief is anonymous and reads only stored snapshots; the buyer-targets list is for
/// site admins and is enforced in <c>MarketIntelService</c>. The browser never talks to the registry.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class MarketIntelController(IMediator mediator) : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "market-intel";
    internal const string BriefPath = "brief";
    internal const string TargetsPath = "targets";
    internal const string BuyerTargetsPath = "buyer-targets";

    [SwaggerOperation(Summary = "Gets the registry supply brief for a specialty and optional state, read from the last stored snapshot")]
    [HttpGet(BriefPath)]
    [AllowAnonymous]
    public async Task<ActionResult<MarketBriefModel>> GetBrief([FromQuery, Required] MarketBriefQueryModel query)
        => Ok(await _mediator.Send(new GetBriefMarketIntelQuery(query)));

    [Authorize(Roles = TokenService.FacilityRole)]
    [SwaggerOperation(Summary = "Gets the largest employers of a specialty in a state from the NPI registry (site admins only)")]
    [HttpGet(TargetsPath)]
    public async Task<ActionResult<ListItemsModel<MarketTargetModel>>> GetTargets([FromQuery, Required] MarketTargetsQueryModel query)
        => Ok(await _mediator.Send(new GetTargetsMarketIntelQuery(query)));

    [Authorize(Roles = TokenService.FacilityRole)]
    [SwaggerOperation(Summary = "Gets a state's hospitals ranked by contract labor and nursing homes ranked by agency share, merged with the registry's employers (site admins only)")]
    [HttpGet(BuyerTargetsPath)]
    public async Task<ActionResult<BuyerTargetsModel>> GetBuyerTargets([FromQuery, Required] BuyerTargetsQueryModel query)
        => Ok(await _mediator.Send(new GetBuyerTargetsMarketIntelQuery(query)));
}
