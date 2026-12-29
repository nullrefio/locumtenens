using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// The taxonomy the website's filter dropdowns and SEO routes are built from. Anonymous, because
/// every one of these is needed to render a public page.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[AllowAnonymous]
public class DataController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "data";
    internal const string DisciplinesPath = "discipline";
    internal const string SpecialtiesPath = "specialty";
    internal const string StatesPath = "state";
    internal const string RegionsPath = "region";
    internal const string JobTypesPath = "job-type";

    [SwaggerOperation(Summary = "Gets the list of clinician disciplines (Physician, NP, PA, CRNA, ...)")]
    [HttpGet(DisciplinesPath)]
    public async Task<ActionResult<ListItemsModel<DisciplineModel>>> GetDisciplines()
        => Ok(await _mediator.Send(new GetDisciplinesStaticDataQuery()));

    [SwaggerOperation(Summary = "Gets the list of clinical specialties, each with its primary discipline")]
    [HttpGet(SpecialtiesPath)]
    public async Task<ActionResult<ListItemsModel<SpecialtyModel>>> GetSpecialties()
        => Ok(await _mediator.Send(new GetSpecialtiesStaticDataQuery()));

    [SwaggerOperation(Summary = "Gets the list of states, territories and Armed Forces designations")]
    [HttpGet(StatesPath)]
    public async Task<ActionResult<ListItemsModel<StateModel>>> GetStates()
        => Ok(await _mediator.Send(new GetStatesStaticDataQuery()));

    [SwaggerOperation(Summary = "Gets the list of geographic regions")]
    [HttpGet(RegionsPath)]
    public async Task<ActionResult<ListItemsModel<RegionModel>>> GetRegions()
        => Ok(await _mediator.Send(new GetRegionsStaticDataQuery()));

    [SwaggerOperation(Summary = "Gets the list of job durations (Locum Tenens, Permanent, ...)")]
    [HttpGet(JobTypesPath)]
    public async Task<ActionResult<ListItemsModel<JobTypeModel>>> GetJobTypes()
        => Ok(await _mediator.Send(new GetJobTypesStaticDataQuery()));
}
