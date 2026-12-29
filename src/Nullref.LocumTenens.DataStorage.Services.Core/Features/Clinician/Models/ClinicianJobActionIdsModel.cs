using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;

/// <summary>
/// Which jobs the caller has already saved, applied to, or withdrawn from — ids only.
/// </summary>
/// <remarks>
/// This exists so a client can render the bookmark and "Applied" states on a page of search
/// results without downloading two more complete job listings to answer a question about ids. It
/// is fetched once on sign-in and kept current locally.
/// </remarks>
[ReadOnly(true)]
public class ClinicianJobActionIdsModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<Guid> SavedJobIds { get; internal set; } = [];

    [Required]
    public List<Guid> AppliedJobIds { get; internal set; } = [];

    /// <summary>
    /// A subset of <see cref="AppliedJobIds"/>: the row survives a withdrawal, so re-applying is a
    /// conflict rather than a new application, and the card needs its own state for that.
    /// </summary>
    [Required]
    public List<Guid> WithdrawnJobIds { get; internal set; } = [];
}
