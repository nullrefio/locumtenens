using Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Utilities;

public static class Extensions
{
    public static FacilityModel ToModel(this DbEntity.Facility item, int openJobCount = 0)
    {
        return new FacilityModel
        {
            FacilityId = item.Id,
            Name = item.Name,
            Slug = item.Slug,
            City = item.City,
            StateId = item.StateId,
            State = item.State?.Name,
            StateAbbr = item.State?.Abbr,
            Setting = item.Setting,
            WebsiteUrl = item.WebsiteUrl,
            Phone = item.Phone,
            BedCount = item.BedCount,
            About = item.About,
            OpenJobCount = openJobCount,
        };
    }
}
