using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Utilities;

public static class Extensions
{
    public static DeviceTokenModel ToModel(this DbEntity.DeviceToken item)
    {
        return new DeviceTokenModel
        {
            DeviceTokenId = item.Id,
            Platform = item.Platform,
            DeviceName = item.DeviceName,
            TokenSuffix = Suffix(item.Token),
            LastSeenTimestamp = item.LastSeenTimestamp.ToLocalDateTime(),
            IsActive = item.IsActive,
        };
    }

    /// <summary>
    /// The last six characters, which is enough to distinguish a phone from a laptop in a list and
    /// far too little to send with.
    /// </summary>
    private static string Suffix(string? token)
    {
        if (string.IsNullOrEmpty(token)) return string.Empty;

        return token.Length <= 6 ? token : token[^6..];
    }
}
