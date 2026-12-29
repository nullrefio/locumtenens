using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Utilities;

public static class Extensions
{
    public static PerDiemModel ToModel(this DbEntity.GsaPerDiemRate item)
    {
        return new PerDiemModel
        {
            FiscalYear = item.FiscalYear,
            Place = item.Destination,
            IsStandardRate = item.StateId is null,
            LodgingNightly = item.LodgingNightly,
            MealsDaily = item.MealsDaily,
            LodgingWeekly = item.LodgingNightly * 7,
            MealsWeekly = item.MealsDaily * 7,
            SeasonBegin = LocalDate.FromDateTime(item.SeasonBegin),
            SeasonEnd = LocalDate.FromDateTime(item.SeasonEnd),
            SourceUrl = item.SourceUrl,
            AsOfDate = LocalDate.FromDateTime(item.AsOfDate),
        };
    }
}
