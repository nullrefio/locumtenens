using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>A clinician's saved searches and job alerts.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[Authorize(Roles = TokenService.ClinicianRole)]
public class SavedSearchController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "saved-search";
    internal const string ResultsPath = "{savedSearchId:guid}/results";

    [SwaggerOperation(Summary = "Gets the caller's saved searches, each with its count of new matches")]
    [HttpGet]
    public async Task<ActionResult<ListItemsModel<SavedSearchModel>>> GetSavedSearches()
        => Ok(await _mediator.Send(new GetSavedSearchQuery()));

    [SwaggerOperation(Summary = "Saves a search")]
    [HttpPost]
    public async Task<ActionResult<SavedSearchModel>> Create([FromBody][Required] WriteSavedSearchModel model)
        => Ok(await _mediator.Send(new CreateSavedSearchCommand(model)));

    [SwaggerOperation(Summary = "Replaces a saved search")]
    [HttpPut("{savedSearchId:guid}")]
    public async Task<ActionResult<SavedSearchModel>> Update(
        [FromRoute][Required] Guid savedSearchId,
        [FromBody][Required] WriteSavedSearchModel model)
        => Ok(await _mediator.Send(new UpdateSavedSearchCommand(savedSearchId, model)));

    [SwaggerOperation(Summary = "Deletes a saved search")]
    [HttpDelete("{savedSearchId:guid}")]
    public async Task<ActionResult> Delete([FromRoute][Required] Guid savedSearchId)
    {
        await _mediator.Send(new DeleteSavedSearchCommand(savedSearchId));
        return NoContent();
    }

    [SwaggerOperation(Summary = "Runs a saved search. This is what clears its new-match badge.")]
    [HttpGet(ResultsPath)]
    public async Task<ActionResult<PaginatedResponseModel<JobListModel>>> GetResults([FromRoute][Required] Guid savedSearchId)
        => Ok(await _mediator.Send(new GetResultsSavedSearchQuery(savedSearchId)));
}
