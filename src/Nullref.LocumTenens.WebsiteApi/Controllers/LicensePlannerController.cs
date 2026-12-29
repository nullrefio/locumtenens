using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Queries;
using Nullref.LocumTenens.WebsiteApi.ServiceInstallers;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// The License Planner: which compacts exist, what a state's board asks for, and which route a
/// clinician has into each state. Three of the four routes are anonymous, like <c>DataController</c>
/// and <c>NewsController</c> — the public tool needs no account and stores nothing.
/// </summary>
/// <remarks>
/// <para>
/// <b>Every route here is a read.</b> <c>POST licensing/evaluate</c> is a POST only because its
/// input (a credential, up to 60 state abbreviations and a home state) is a body rather than a
/// URL; it is the generated <c>EvaluateLicensePlannerQuery</c>, a query that changes nothing. That
/// is also why its action is named <c>ExecuteEvaluate</c>: <c>DefaultApiResponses</c> only knows
/// the POST prefixes <c>Create</c>/<c>Queue</c>/<c>Execute</c>/<c>Upload</c>, and <c>Execute</c> is
/// the one that does not claim a resource was created.
/// </para>
/// <para>
/// The evaluate route is the only anonymous route that does real work per call (it loads the
/// reference rows and runs the rules over all 60 locations), so it alone carries the named
/// <c>licensing-evaluate</c> rate-limit policy on top of the global per-IP limiter.
/// </para>
/// <para>
/// <c>licensing/mine</c> is self-only: the caller is the bearer token, read inside
/// <c>LicensePlannerService</c>. The role attribute is only the coarse gate.
/// </para>
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class LicensePlannerController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "licensing";
    internal const string CompactPath = "compact";
    internal const string RequirementPath = "requirement";
    internal const string EvaluatePath = "evaluate";
    internal const string MinePath = "mine";

    /// <remarks>
    /// <c>disciplineSlug</c> is optional with a C# default, so (like <c>take</c> on the featured
    /// jobs read) it is not <c>[Required]</c>. An absent value is sent on as an empty string, which
    /// the service reads as "all credentials"; the generated request rejects a null argument.
    /// </remarks>
    [SwaggerOperation(Summary = "Gets the interstate licensure compacts with their member states, optionally only those covering one credential")]
    [HttpGet(CompactPath)]
    [AllowAnonymous]
    public async Task<ActionResult<ListItemsModel<LicensureCompactModel>>> GetCompacts([FromQuery] string? disciplineSlug = null)
        => Ok(await _mediator.Send(new GetCompactsLicensePlannerQuery(disciplineSlug ?? string.Empty)));

    [SwaggerOperation(Summary = "Gets what a state's board asks for one credential (fee, processing time, exams) and the compact routes into that state")]
    [HttpGet(RequirementPath)]
    [AllowAnonymous]
    public async Task<ActionResult<StateLicensingRequirementModel>> GetRequirement(
        [FromQuery, Required] string disciplineSlug,
        [FromQuery, Required] string stateSlug)
        => Ok(await _mediator.Send(new GetRequirementLicensePlannerQuery(disciplineSlug, stateSlug)));

    /// <remarks>
    /// A POST that is still a query: nothing is stored and no resource is created. Rate-limited by
    /// the named policy in <c>RateLimiterInstaller</c>.
    /// </remarks>
    [SwaggerOperation(Summary = "Evaluates the best route into every state for a credential, the states held and a home state. Nothing is stored")]
    [HttpPost(EvaluatePath)]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimiterInstaller.LicensingEvaluatePolicy)]
    public async Task<ActionResult<LicensePlanResultModel>> ExecuteEvaluate([FromBody, Required] LicensePlanQueryModel model)
        => Ok(await _mediator.Send(new EvaluateLicensePlannerQuery(model)));

    /// <remarks>
    /// Same optional-argument handling as <see cref="GetCompacts"/>. With no slug the service uses
    /// the credential on the clinician's profile and answers 422 if there is none.
    /// </remarks>
    [SwaggerOperation(Summary = "Gets the calling clinician's own plan, built from their licenses and home state")]
    [HttpGet(MinePath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<LicensePlanResultModel>> GetMine([FromQuery] string? disciplineSlug = null)
        => Ok(await _mediator.Send(new GetMineLicensePlannerQuery(disciplineSlug ?? string.Empty)));
}
