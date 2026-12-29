using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;

/// <summary>
/// Request body for <c>NotificationController.CreateDevice</c>. Clients call this on every launch,
/// not only the first: registration tokens rotate, and re-registering an unchanged token is how
/// <c>DeviceToken.LastSeenTimestamp</c> stays current.
/// </summary>
public class RegisterDeviceTokenModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.DeviceToken.MaxLengthValues.Token)]
    [AutoTrim]
    public string Token { get; set; }

    /// <summary>
    /// Which transport issued <see cref="Token"/>. There is no mobile app in this repo, so the
    /// website registers <c>Web</c>; the other two exist so that adding a client is not a migration.
    /// </summary>
    [Required]
    [EnumDataType(typeof(DevicePlatformConstants))]
    public DevicePlatformConstants Platform { get; set; }

    [MaxLength(DbEntity.DeviceToken.MaxLengthValues.DeviceName)]
    [AutoTrim]
    public string? DeviceName { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
