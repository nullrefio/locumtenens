using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Models;

/// <summary>Request body for saving the HireHub connection.</summary>
public class UpdateHirehubConnectionModel : IValidatableObject, IModel
{
    /// <summary>The HireHub API token. Leave it out to change only <see cref="IsEnabled"/> and keep the saved token.</summary>
    [MaxLength(400)]
    public string? ApiToken { get; set; }

    [Required]
    public bool IsEnabled { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
