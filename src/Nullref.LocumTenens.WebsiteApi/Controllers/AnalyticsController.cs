using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// The facility's hiring report: one facility, one window, one response.
/// </summary>
/// <remarks>
/// Facility-only at class level. The facility is resolved from the caller's token inside
/// <c>HiringAnalyticsService</c>, so the query model's filters can only narrow the caller's own
/// postings and never reach another facility's. The window is capped by
/// <c>AnalyticsQueryModel.MaxWindowDays</c>, which is what bounds the cost of a report that is
/// aggregated in memory.
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[Authorize(Roles = TokenService.FacilityRole)]
public class AnalyticsController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "analytics";
    internal const string HiringPath = "hiring";
    internal const string MarketPath = "market";

    [SwaggerOperation(Summary = "Gets the calling facility's hiring analytics: postings by status, the application funnel, applications and hires per week, time-to-fill, source mix, top jobs, top specialties and states, and interview and offer conversion")]
    [HttpGet(HiringPath)]
    public async Task<ActionResult<HiringAnalyticsModel>> GetHiringAnalytics([FromQuery, Required] AnalyticsQueryModel query)
        => Ok(await _mediator.Send(new GetHiringAnalyticsQuery(query)));

    [SwaggerOperation(Summary = "Gets the calling facility's market from public data: its county's shortage status and how real hospitals of its size and nursing homes in its state use agency labor")]
    [HttpGet(MarketPath)]
    public async Task<ActionResult<FacilityMarketModel>> GetFacilityMarket()
        => Ok(await _mediator.Send(new GetFacilityMarketMarketDataQuery()));
}
