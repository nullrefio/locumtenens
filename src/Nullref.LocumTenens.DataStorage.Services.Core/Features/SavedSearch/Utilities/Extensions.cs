using Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Utilities;

public static class Extensions
{
    public static SavedSearchModel ToModel(this DbEntity.SavedSearch item, int newMatchCount)
        => new()
        {
            SavedSearchId = item.Id,
            Name = item.Name,
            QueryJson = item.QueryJson,
            AlertsEnabled = item.AlertsEnabled,
            LastRunTimestamp = item.LastRunTimestamp?.ToLocalDateTime(),
            NewMatchCount = newMatchCount,
        };
}
