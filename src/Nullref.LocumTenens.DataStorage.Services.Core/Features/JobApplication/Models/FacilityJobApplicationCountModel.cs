using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;

/// <summary>A posting and how many applications it has drawn — the facility's "what is working" list.</summary>
[ReadOnly(true)]
public class FacilityJobApplicationCountModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid JobId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Job.MaxLengthValues.ReferenceId)]
    public string ReferenceId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Job.MaxLengthValues.Title)]
    public string Title { get; internal set; }

    [Required]
    public int ApplicationCount { get; internal set; }

    [Required]
    public int UnreadCount { get; internal set; }
}
