using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Utilities;

public static class Extensions
{
    public static FacilityUserModel ToModel(this DbEntity.FacilityUser item)
    {
        return new FacilityUserModel
        {
            FacilityUserId = item.Id,
            FirstName = item.FirstName,
            LastName = item.LastName,
            Email = item.Email,
            FacilityId = item.FacilityId,
            Facility = item.Facility.Name,
            Role = item.Role,
            JobTitle = item.JobTitle,
            City = item.City,
            StateId = item.StateId,
            State = item.State?.Name,
            PostalCode = item.PostalCode,
            PhoneOffice = item.PhoneOffice,
            PhoneMobile = item.PhoneMobile,
            PartyId = item.Party?.Id,
            IsActive = item.IsActive,
            IsSiteAdmin = item.IsSiteAdmin,
            InvitedTimestamp = item.InvitedTimestamp?.ToLocalDateTime(),
            AcceptedTimestamp = item.AcceptedTimestamp?.ToLocalDateTime(),
        };
    }

    public static FacilityContactModel ToContactModel(this DbEntity.FacilityUser item)
    {
        return new FacilityContactModel
        {
            FacilityUserId = item.Id,
            FirstName = item.FirstName,
            LastName = item.LastName,
            FacilityId = item.FacilityId,
            Facility = item.Facility.Name,
            Role = item.Role,
            JobTitle = item.JobTitle,
            City = item.City,
            State = item.State?.Name,
            PartyId = item.Party?.Id,
        };
    }

    public static IQueryable<DbEntity.FacilityUser> WithProfileIncludes(this IQueryable<DbEntity.FacilityUser> source)
        => source
            .Include(x => x.Facility)
            .Include(x => x.State)
            .Include(x => x.Party);
}
