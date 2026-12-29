using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;

public class CreateMessageModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.Message.MaxLengthValues.Body)]
    [AutoTrim]
    public string Body { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
