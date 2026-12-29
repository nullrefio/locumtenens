using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Models;

/// <summary>Request body for starting a sync.</summary>
public class ExecuteHirehubSyncModel : IValidatableObject, IModel
{
    /// <summary>
    /// True sends everything. False (the default) sends only what changed since the last run that
    /// finished cleanly, which is everything when there has been none.
    /// </summary>
    [Required]
    public bool FullSync { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
