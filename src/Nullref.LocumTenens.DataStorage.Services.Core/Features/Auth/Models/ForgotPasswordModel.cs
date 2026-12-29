using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Models;

/// <summary>
/// Request body for starting a password reset. The response is the same whether or not the address
/// is on file — an endpoint that tells you which email addresses are registered is an endpoint that
/// enumerates your users. See <c>PasswordService.RequestReset</c>.
/// </summary>
/// <remarks>
/// There is no "which kind of account" field, and there will not be one. The address is looked up in
/// both login-able tables, so a field here would be a second thing the caller could get wrong and a
/// second dimension to probe with.
/// </remarks>
public class ForgotPasswordModel : IValidatableObject, IModel
{
    [Required]
    [EmailAddress]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.Email)]
    [AutoTrim]
    public string Email { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
