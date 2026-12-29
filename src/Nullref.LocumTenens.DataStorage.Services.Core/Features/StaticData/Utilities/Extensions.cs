using Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Utilities;

public static class Extensions
{
    public static DisciplineModel ToModel(this DbEntity.Discipline item)
    {
        return new DisciplineModel
        {
            Id = item.Id,
            Code = item.Code,
            Name = item.Name,
            LongName = item.LongName,
            Slug = item.Slug,
            SortOrder = item.SortOrder,
            IsFeatured = item.IsFeatured,
        };
    }

    public static SpecialtyModel ToModel(this DbEntity.Specialty item)
    {
        return new SpecialtyModel
        {
            Id = item.Id,
            Name = item.Name,
            Slug = item.Slug,
            DisciplineId = item.DisciplineId,
            Discipline = item.Discipline.Name,
            DemandWeight = item.DemandWeight,
            IsFeatured = item.IsFeatured,
        };
    }

    public static StateModel ToModel(this DbEntity.State item)
    {
        return new StateModel
        {
            Id = item.Id,
            Name = item.Name,
            Abbr = item.Abbr,
            Slug = item.Slug,
            RegionId = item.RegionId,
            Region = item.Region.Name,
            IsJobLocation = item.IsJobLocation,
        };
    }

    public static RegionModel ToModel(this DbEntity.Region item)
    {
        return new RegionModel
        {
            Id = item.Id,
            Name = item.Name,
            Slug = item.Slug,
            SortOrder = item.SortOrder,
        };
    }

    public static JobTypeModel ToModel(this DbEntity.JobType item)
    {
        return new JobTypeModel
        {
            Id = item.Id,
            Name = item.Name,
            Slug = item.Slug,
            SortOrder = item.SortOrder,
        };
    }
}
