using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Models;

/// <summary>
/// Query for a facility's own template list. There is no facility parameter — the facility comes
/// from the caller's bearer token, exactly as it does on every other facility-side read, so a
/// client cannot widen the result past its own shelf.
/// </summary>
/// <remarks>
/// The list filters bind from <b>repeated query-string keys</b>
/// (<c>?specialtyFilter=a&amp;specialtyFilter=b</c>) rather than comma-joined strings, the same as
/// <c>JobListQueryModel</c>. There is no <c>Setting</c> or <c>Shift</c> filter because neither is
/// a lookup table on this platform — both are free text on the row, and free text belongs in
/// <see cref="PagingCriteriaModel.Search"/>.
/// </remarks>
public class JobTemplateListQueryModel : PagingCriteriaModel, IValidatableObject
{
    public List<Guid>? DisciplineFilter { get; set; }
    public List<Guid>? SpecialtyFilter { get; set; }
    public List<Guid>? JobTypeFilter { get; set; }
    public List<Guid>? StateFilter { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
