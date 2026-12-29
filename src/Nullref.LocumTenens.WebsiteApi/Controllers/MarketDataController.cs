using MediatR;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// Real public market data (HRSA workforce projections, BLS wages, BEA price parities, CMS cost reports and
/// nursing-home staffing, the Indeed postings index) beside the demo listings. Every route is an anonymous read
/// of reference tables the seeder's loader writes; the responses carry their sources and change only when the
/// loader runs, so a client may cache them hard. No route names a hospital or a nursing home.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class MarketDataController(IMediator mediator) : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "market-data";
    internal const string SourcesPath = "sources";
    internal const string ProfessionsPath = "professions";
    internal const string StatePath = "state";
    internal const string PostingsIndexPath = "postings-index";
    internal const string ShortagePayPath = "shortage-pay";
    internal const string CountyShortagePath = "county-shortage";
    internal const string LocationPath = "location";
    internal const string ProjectionPath = "projection";
    internal const string StateBuyersPath = "state-buyers";

    [SwaggerOperation(Summary = "Gets every public source behind the market panels, with its publisher, as-of date, licence and link")]
    [HttpGet(SourcesPath)]
    [AllowAnonymous]
    public async Task<ActionResult<ListItemsModel<MarketSourceModel>>> GetSources()
        => Ok(await _mediator.Send(new GetSourcesMarketDataQuery()));

    [SwaggerOperation(Summary = "Gets the professions the market pages offer, for the picker")]
    [HttpGet(ProfessionsPath)]
    [AllowAnonymous]
    public async Task<ActionResult<ListItemsModel<MarketProfessionModel>>> GetProfessions()
        => Ok(await _mediator.Send(new GetProfessionsMarketDataQuery()));

    [SwaggerOperation(Summary = "Gets one public measure for every state: projected workforce adequacy for a profession and year, nursing-home agency share, hospital contract labor as a share of salaries, or price parity")]
    [HttpGet(StatePath)]
    [AllowAnonymous]
    public async Task<ActionResult<StateMetricModel>> GetStateMetric([FromQuery, Required] StateMetricQueryModel query)
        => Ok(await _mediator.Send(new GetStateMetricMarketDataQuery(query)));

    [SwaggerOperation(Summary = "Gets the Indeed Hiring Lab job postings index since 2020 for the healthcare sectors, one point a week (CC BY 4.0)")]
    [HttpGet(PostingsIndexPath)]
    [AllowAnonymous]
    public async Task<ActionResult<PostingsIndexModel>> GetPostingsIndex([FromQuery, Required] PostingsIndexQueryModel query)
        => Ok(await _mediator.Send(new GetPostingsIndexMarketDataQuery(query)));

    [SwaggerOperation(Summary = "Gets, for each state, the projected workforce adequacy and the BLS staff wage for a profession, with the number of demo postings on this board")]
    [HttpGet(ShortagePayPath)]
    [AllowAnonymous]
    public async Task<ActionResult<ShortagePayModel>> GetShortagePay([FromQuery, Required] ShortagePayQueryModel query)
        => Ok(await _mediator.Send(new GetShortagePayMarketDataQuery(query)));

    [SwaggerOperation(Summary = "Gets every county of a state with its HRSA shortage-area designation (primary care, dental or mental health) and the demo postings in it")]
    [HttpGet(CountyShortagePath)]
    [AllowAnonymous]
    public async Task<ActionResult<CountyShortageModel>> GetCountyShortage([FromQuery, Required] CountyShortageQueryModel query)
        => Ok(await _mediator.Send(new GetCountyShortageMarketDataQuery(query)));

    [SwaggerOperation(Summary = "Gets what the public data says about where one job is: its county, shortage-area designations, county rent and income, the state's price level and the state's projected outlook for the job's profession")]
    [HttpGet(LocationPath)]
    [AllowAnonymous]
    public async Task<ActionResult<LocationInsightModel>> GetLocationInsight([FromQuery, Required] LocationInsightQueryModel query)
        => Ok(await _mediator.Send(new GetLocationInsightMarketDataQuery(query)));

    [SwaggerOperation(Summary = "Gets HRSA's projected supply and demand (full-time equivalents) for a profession from 2023 to 2038, nationally or for one state")]
    [HttpGet(ProjectionPath)]
    [AllowAnonymous]
    public async Task<ActionResult<ProjectionModel>> GetProjection([FromQuery, Required] ProjectionQueryModel query)
        => Ok(await _mediator.Send(new GetProjectionMarketDataQuery(query)));

    [SwaggerOperation(Summary = "Gets what a state's hospitals spend on contract labor and how nursing homes use agency staff, as counts and shares; no facility is named")]
    [HttpGet(StateBuyersPath)]
    [AllowAnonymous]
    public async Task<ActionResult<StateBuyersModel>> GetStateBuyers([FromQuery, Required] StateBuyersQueryModel query)
        => Ok(await _mediator.Send(new GetStateBuyersMarketDataQuery(query)));
}
