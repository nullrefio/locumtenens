using System.Net.Mime;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// The base of every controller (standards.md §15): the API-wide attributes and the mediator. An
/// action is one <c>_mediator.Send</c> — controllers never inject a service.
/// </summary>
/// <remarks>
/// Controllers do not carry a caller id. <c>UserContextMiddleware</c> lifts the bearer token's
/// <c>NameIdentifier</c> claim onto the request's <c>IUserContextService.UserId</c>, and every
/// service reads it from there — so an action passes the route and body through and nothing else.
/// See <c>src/AGENTS.md</c>.
/// </remarks>
[ApiController]
[ApiVersion("1")]
[Consumes(MediaTypeNames.Application.Json)]
[Produces(MediaTypeNames.Application.Json)]
[ResponseCache(NoStore = true)]
public abstract class AppControllerBase(IMediator mediator) : ControllerBase
{
    protected readonly IMediator _mediator = mediator;
}
