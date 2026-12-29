using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;

/// <summary>
/// One registered install, for a "your devices" list.
/// </summary>
/// <remarks>
/// <see cref="TokenSuffix"/> carries the last few characters rather than the token itself. The token
/// is a send capability: anything holding it can push to that device, so echoing it back over the
/// wire would turn a list endpoint into a way to harvest them. The suffix is enough to tell two of
/// your own browsers apart, which is all this list is for.
/// </remarks>
[ReadOnly(true)]
public class DeviceTokenModel : AbstractValidatableModel, IModel
{
    /// <summary>Caps for values this model derives rather than copies from a column.</summary>
    public readonly struct MaxLengthValues
    {
        public const int TokenSuffix = 32;
    }

    [Required]
    public Guid DeviceTokenId { get; internal set; }

    [Required]
    [EnumDataType(typeof(DevicePlatformConstants))]
    public DevicePlatformConstants Platform { get; internal set; }

    [MaxLength(DbEntity.DeviceToken.MaxLengthValues.DeviceName)]
    public string? DeviceName { get; internal set; }

    [Required]
    [MaxLength(MaxLengthValues.TokenSuffix)]
    public string TokenSuffix { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime LastSeenTimestamp { get; internal set; }

    [Required]
    public bool IsActive { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => DeviceName ?? Platform.ToString();
}
