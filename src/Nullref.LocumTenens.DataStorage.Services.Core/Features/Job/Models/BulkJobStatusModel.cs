using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

/// <summary>
/// Moves several of the calling facility's postings to one status in a single request — the
/// "select all, pause" action on the facility's board.
/// </summary>
/// <remarks>
/// Bulk is not a convenience wrapper over a loop of single calls. A facility closing out a season
/// selects forty postings at once, and forty round trips is forty chances for the tab to be closed
/// halfway through, leaving a board in a state nobody chose.
/// </remarks>
public class BulkJobStatusModel : IValidatableObject, IModel
{
    /// <summary>
    /// The postings to move. Capped: a request large enough to rewrite a facility's whole board in
    /// one transaction is a request worth making the client think about.
    /// </summary>
    [Required]
    public List<Guid> JobIds { get; set; } = [];

    [Required]
    [EnumDataType(typeof(JobStatusConstants))]
    public JobStatusConstants Status { get; set; }

    public const int MaxJobsPerRequest = 200;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (JobIds.Count == 0)
        {
            yield return new ValidationResult(
                "Select at least one posting.",
                [nameof(JobIds)]);
        }

        if (JobIds.Count > MaxJobsPerRequest)
        {
            yield return new ValidationResult(
                $"Up to {MaxJobsPerRequest} postings can be changed in one request.",
                [nameof(JobIds)]);
        }

        if (JobIds.Distinct().Count() != JobIds.Count)
        {
            // Left as an error rather than silently de-duplicated, because a client sending the
            // same id twice has a bug and the result counts below would quietly disagree with what
            // it asked for.
            yield return new ValidationResult(
                "The same posting was listed more than once.",
                [nameof(JobIds)]);
        }
    }
}

/// <summary>
/// What a bulk status change actually did. A partial success is the normal case — one of the forty
/// selected postings is already closed, or belongs to a facility the caller left last month — and
/// answering "200, trust me" for that would be a lie the client cannot check.
/// </summary>
[ReadOnly(true)]
public class BulkJobStatusResultModel : AbstractValidatableModel, IModel
{
    [Required]
    public int Requested { get; internal set; }

    [Required]
    public int Changed { get; internal set; }

    /// <summary>
    /// Postings the caller asked for that were left alone — not theirs, deleted, or already at the
    /// requested status. Deliberately not broken down by reason: "not yours" and "does not exist"
    /// are the same answer on purpose.
    /// </summary>
    [Required]
    public List<Guid> SkippedJobIds { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Changed} of {Requested} changed";
}
