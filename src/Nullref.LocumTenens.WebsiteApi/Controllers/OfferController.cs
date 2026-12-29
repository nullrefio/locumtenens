using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Commands;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// Offers on an application — drafting and sending one, and answering it.
/// </summary>
/// <remarks>
/// <para>
/// An offer is created as a draft and reaches the clinician only through
/// <see cref="ExecuteExtendOffer"/>; the clinician's own reads never return a draft at all. An
/// extended offer past its expiry date reads as expired without anything sweeping it, so it cannot
/// be accepted late.
/// </para>
/// <para>
/// The role attribute on each action is the coarse gate. Which seat inside a facility may write is
/// settled in <c>OfferService</c> rather than in a token, and the service re-checks that every
/// offer sits on one of the caller's own postings.
/// </para>
/// </remarks>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class OfferController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "offer";
    internal const string ApplicationPath = "application/{applicationId:guid}";
    internal const string ClinicianListPath = "clinician";
    internal const string ExtendAction = "{offerId:guid}/extend";
    internal const string RescindAction = "{offerId:guid}/rescind";
    internal const string AcceptAction = "{offerId:guid}/accept";
    internal const string DeclineAction = "{offerId:guid}/decline";

    [SwaggerOperation(Summary = "Gets every offer on one of the calling facility's applications, newest first")]
    [HttpGet(ApplicationPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<ListItemsModel<OfferModel>>> GetOffersForApplication(
        [FromRoute][Required] Guid applicationId)
        => Ok(await _mediator.Send(new GetForApplicationOfferQuery(applicationId)));

    [SwaggerOperation(Summary = "Drafts an offer on an application. The clinician cannot see it until it is extended.")]
    [HttpPost(ApplicationPath)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<OfferModel>> CreateOffer(
        [FromRoute][Required] Guid applicationId,
        [FromBody][Required] CreateOfferModel model)
        => Ok(await _mediator.Send(new CreateOfferCommand(applicationId, model)));

    [SwaggerOperation(Summary = "Extends a draft offer to the clinician and moves the application to Offer")]
    [HttpPost(ExtendAction)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<OfferModel>> ExecuteExtendOffer([FromRoute][Required] Guid offerId)
        => Ok(await _mediator.Send(new ExtendOfferCommand(offerId)));

    [SwaggerOperation(Summary = "Rescinds an offer the clinician has not answered")]
    [HttpPost(RescindAction)]
    [Authorize(Roles = TokenService.FacilityRole)]
    public async Task<ActionResult<OfferModel>> ExecuteRescindOffer([FromRoute][Required] Guid offerId)
        => Ok(await _mediator.Send(new RescindOfferCommand(offerId)));

    [SwaggerOperation(Summary = "Gets the calling clinician's own offers. Never includes a facility's drafts.")]
    [HttpGet(ClinicianListPath)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ListItemsModel<ClinicianOfferModel>>> GetClinicianOffers()
        => Ok(await _mediator.Send(new GetForClinicianOfferQuery()));

    [SwaggerOperation(Summary = "Accepts an offer, moving the application to Hired and pulling every other live offer on it")]
    [HttpPost(AcceptAction)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianOfferModel>> ExecuteAcceptOffer(
        [FromRoute][Required] Guid offerId,
        [FromBody][Required] OfferResponseModel model)
        => Ok(await _mediator.Send(new AcceptOfferCommand(offerId, model)));

    [SwaggerOperation(Summary = "Declines an offer. The application keeps the stage it had reached.")]
    [HttpPost(DeclineAction)]
    [Authorize(Roles = TokenService.ClinicianRole)]
    public async Task<ActionResult<ClinicianOfferModel>> ExecuteDeclineOffer(
        [FromRoute][Required] Guid offerId,
        [FromBody][Required] OfferResponseModel model)
        => Ok(await _mediator.Send(new DeclineOfferCommand(offerId, model)));
}
