using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;

/// <summary>What a successful sign-in returns: the bearer token, when it dies, and who it is.</summary>
[ReadOnly(true)]
public class TokenResultModel : AbstractValidatableModel, IModel
{
    /// <summary>Caps for values this model composes rather than copies from a column.</summary>
    public readonly struct MaxLengthValues
    {
        public const int Role = 20;
        public const int AccessToken = 4096;
    }

    [Required]
    [MaxLength(MaxLengthValues.AccessToken)]
    public string AccessToken { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime ExpiresAtUtc { get; internal set; }

    /// <summary><c>clinician</c> or <c>facility</c> — the only two roles.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Role)]
    public string Role { get; internal set; }

    [Required]
    public Guid UserId { get; internal set; }
}
