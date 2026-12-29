using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Models;

/// <summary>
/// The clinician's answer, with whatever they wanted to say about it. Which answer it is comes
/// from the route — accept and decline are different endpoints — so this body cannot carry a
/// status and a client cannot post "accept" meaning "decline".
/// </summary>
public class OfferResponseModel : IValidatableObject, IModel
{
    [MaxLength(DbEntity.Offer.MaxLengthValues.ClinicianResponseNote)]
    [AutoTrim]
    public string? ClinicianResponseNote { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
