namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Models;

/// <summary>
/// The News page's only filter is free-text search (<see cref="PagingCriteriaModel.Search"/>) —
/// there is no taxonomy to slice a press-release feed by. Unpublished articles never appear here;
/// this is a public, anonymous endpoint.
/// </summary>
public class NewsListQueryModel : PagingCriteriaModel
{
}
