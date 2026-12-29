using NodaTime;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Models;

/// <summary>The outcome of asking HireHub who the saved token belongs to.</summary>
[ReadOnly(true)]
public class AdminHirehubTestModel : AbstractValidatableModel, IModel
{
    [Required]
    public bool Succeeded { get; internal set; }

    [MaxLength(300)]
    public string? ClientName { get; internal set; }

    [MaxLength(300)]
    public string? TokenName { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? TokenExpiresAt { get; internal set; }

    [MaxLength(1000)]
    public string? Message { get; internal set; }

    [MaxLength(100)]
    public string? Code { get; internal set; }
}
