using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;

/// <summary>
/// Request body for redeeming a reset token, and for accepting a facility seat invitation — one
/// table, one redemption path, one model.
/// </summary>
/// <remarks>
/// <see cref="Email"/> is carried alongside the token rather than inferred from it. The token alone
/// already identifies the account, so this is a second factor of a sort: a token pasted into the
/// wrong account's form fails rather than silently resetting the account it actually belongs to.
/// </remarks>
public class ResetPasswordModel : IValidatableObject, IModel
{
    [Required]
    [EmailAddress]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.Email)]
    [AutoTrim]
    public string Email { get; set; }

    /// <summary>
    /// The raw token from the link. Bounded by the column that holds its digest rather than by its
    /// own 43-character length, which is generous on purpose — the bound is here to stop an
    /// unreasonable body, not to validate the shape of a secret.
    /// </summary>
    [Required]
    [MaxLength(DbEntity.PasswordResetToken.MaxLengthValues.TokenHash)]
    [AutoTrim]
    public string Token { get; set; }

    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string NewPassword { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PasswordPolicy.Validate(NewPassword) is { } failure)
            yield return new ValidationResult(failure, [nameof(NewPassword)]);
    }
}
