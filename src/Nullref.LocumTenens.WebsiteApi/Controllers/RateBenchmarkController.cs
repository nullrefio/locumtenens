using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Queries;
using Nullref.LocumTenens.WebsiteApi.ServiceInstallers;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// Rate Benchmarks: what a job pays for a credential, specialty and state, from the postings on this
/// site; a weekly pay calculator; the federal per diem; and, for facilities, a check of a proposed rate.
/// The public routes are anonymous — like <c>licensing/*</c> they need no account and store nothing.
/// </summary>
/// <remarks>
/// <para>
/// <b>Every route here is a read.</b> <c>POST pay/calculate</c> and <c>POST pay/check</c> are POSTs only
/// because their input is a body; each is a generated query that changes nothing. That is why their
/// actions are named <c>Execute…</c>: <c>DefaultApiResponses</c> only knows the POST prefixes
/// <c>Create</c>/<c>Queue</c>/<c>Execute</c>/<c>Upload</c>, and <c>Execute</c> is the one that does not
/// claim a resource was created.
/// </para>
/// <para>
/// The anonymous routes carry the named <c>pay-benchmark</c> rate-limit policy on top of the global
/// per-IP limiter. The two facility routes need a facility bearer token; the caller's seat is read
/// inside <c>RateBenchmarkService</c>.
/// </para>
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class RateBenchmarkController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "pay";
    internal const string BenchmarkPath = "benchmark";
    internal const string TrendPath = "trend";
    internal const string ContextPath = "context";
    internal const string CalculatePath = "calculate";
    internal const string PerDiemPath = "per-diem";
    internal const string CheckPath = "check";
    internal const string UnderpricedPath = "underpriced";

    [SwaggerOperation(Summary = "Gets the typical advertised pay (25th percentile, median, 75th percentile) for a credential, specialty and state, falling back to a wider market when the one asked for has too few postings")]
    [HttpGet(BenchmarkPath)]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimiterInstaller.PayBenchmarkPolicy)]
    public async Task<ActionResult<RateBenchmarkModel>> GetBenchmark([FromQuery, Required] RateBenchmarkQueryModel query)
        => Ok(await _mediator.Send(new GetRateBenchmarkQuery(query)));

    [SwaggerOperation(Summary = "Gets the BLS staff wage for a market's occupation beside the pay advertised on this site (a demo figure), both as hourly figures, with the state's price parity")]
    [HttpGet(ContextPath)]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimiterInstaller.PayBenchmarkPolicy)]
    public async Task<ActionResult<PayContextModel>> GetPayContext([FromQuery, Required] PayContextQueryModel query)
        => Ok(await _mediator.Send(new GetPayContextRateBenchmarkQuery(query)));

    [SwaggerOperation(Summary = "Gets how the typical advertised pay for a market has moved over recent weeks")]
    [HttpGet(TrendPath)]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimiterInstaller.PayBenchmarkPolicy)]
    public async Task<ActionResult<RateTrendModel>> GetTrend([FromQuery, Required] RateTrendQueryModel query)
        => Ok(await _mediator.Send(new GetTrendRateBenchmarkQuery(query)));

    [SwaggerOperation(Summary = "Works out the weekly gross, stipend portion, contract total and blended hourly rate of a package. Gross amounts only, no tax estimate. Nothing is stored")]
    [HttpPost(CalculatePath)]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimiterInstaller.PayBenchmarkPolicy)]
    public async Task<ActionResult<PayCalculatorResultModel>> ExecuteCalculate([FromBody, Required] PayCalculatorInputModel model)
        => Ok(await _mediator.Send(new CalculateRateBenchmarkQuery(model)));

    [SwaggerOperation(Summary = "Gets the federal (GSA) per diem for a place, as a reference for comparing a stipend")]
    [HttpGet(PerDiemPath)]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimiterInstaller.PayBenchmarkPolicy)]
    public async Task<ActionResult<PerDiemModel>> GetPerDiem([FromQuery, Required] PerDiemQueryModel query)
        => Ok(await _mediator.Send(new GetPerDiemRateBenchmarkQuery(query)));

    /// <remarks>A POST that is still a query: nothing is stored. Compares pay, not a bill rate.</remarks>
    [SwaggerOperation(Summary = "Checks where a proposed pay rate falls (low, typical or high) against comparable open postings")]
    [HttpPost(CheckPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<RateCheckModel>> ExecuteCheck([FromBody, Required] RateCheckQueryModel model)
        => Ok(await _mediator.Send(new CheckRateRateBenchmarkQuery(model)));

    [SwaggerOperation(Summary = "Gets the calling facility's open postings that are priced below the typical range, with their application counts")]
    [HttpGet(UnderpricedPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<ListItemsModel<UnderpricedJobModel>>> GetUnderpriced()
        => Ok(await _mediator.Send(new GetUnderpricedRateBenchmarkQuery()));
}
