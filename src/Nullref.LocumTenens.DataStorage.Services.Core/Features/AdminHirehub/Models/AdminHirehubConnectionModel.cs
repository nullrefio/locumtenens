using NodaTime;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.LocumTenens.Integrations.Hirehub.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Models;

/// <summary>
/// What the HireHub tab may know about the connection. The token itself never leaves the server:
/// only whether there is one, and the last four characters so an admin can tell which one is saved.
/// </summary>
[ReadOnly(true)]
public class AdminHirehubConnectionModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(HirehubTokenSourceConstants))]
    public HirehubTokenSourceConstants TokenSource { get; internal set; }

    /// <summary>Whether any token is available, saved here or supplied by configuration.</summary>
    [Required]
    public bool HasToken { get; internal set; }

    [MaxLength(10)]
    public string? TokenHint { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? TokenSavedTimestamp { get; internal set; }

    [Required]
    public bool IsEnabled { get; internal set; }

    /// <summary>A token, the switch on and a usable address: the Sync button is enabled only when this is true.</summary>
    [Required]
    public bool CanSync { get; internal set; }

    [Required]
    [MaxLength(500)]
    public string BaseUrl { get; internal set; } = string.Empty;
}
