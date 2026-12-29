using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Queries;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Services;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.LocumTenens.WebsiteApi.Controllers;

/// <summary>
/// The public News page. Anonymous, like <c>DataController</c> — a press-release feed nobody can
/// read without signing in has no reason to exist.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[AllowAnonymous]
public class NewsController(IMediator mediator)
    : AppControllerBase(mediator)
{
    internal const string ControllerMainPath = "news";
    internal const string SlugPath = "{slug}";

    [SwaggerOperation(Summary = "Searches published news articles, newest first")]
    [HttpGet]
    public async Task<ActionResult<PaginatedResponseModel<NewsArticleListModel>>> Get([FromQuery, Required] NewsListQueryModel query)
        => Ok(await _mediator.Send(new GetNewsQuery(query)));

    [SwaggerOperation(Summary = "Gets one published news article by its URL slug")]
    [HttpGet(SlugPath)]
    public async Task<ActionResult<NewsArticleModel>> GetBySlug([FromRoute, Required] string slug)
        => Ok(await _mediator.Send(new GetBySlugNewsQuery(slug)));
}
