using System.ComponentModel.DataAnnotations;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Models;

/// <summary>
/// Create or rename a saved search. The criteria arrive as a real
/// <see cref="JobListQueryModel"/> rather than an opaque string so the server validates them the
/// same way it validates a live search — a saved search that could never have been run is a
/// notification that will never arrive, and nobody would ever find out why.
/// </summary>
public class WriteSavedSearchModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.SavedSearch.MaxLengthValues.Name)]
    [AutoTrim]
    public string Name { get; set; }

    [Required]
    public JobListQueryModel Query { get; set; }

    [Required]
    public bool AlertsEnabled { get; set; } = true;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
