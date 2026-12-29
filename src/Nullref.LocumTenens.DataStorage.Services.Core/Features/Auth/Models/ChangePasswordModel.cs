using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;

/// <summary>
/// The current password is required even though the caller is already authenticated. A bearer
/// token can be a borrowed laptop; a password is the person.
/// </summary>
public class ChangePasswordModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string CurrentPassword { get; set; }

    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string NewPassword { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        var failure = PasswordPolicy.Validate(NewPassword);
        if (failure is not null)
            yield return new ValidationResult(failure, [nameof(NewPassword)]);

        if (!string.IsNullOrEmpty(NewPassword) && NewPassword == CurrentPassword)
            yield return new ValidationResult("The new password must be different from the current one.", [nameof(NewPassword)]);
    }
}
