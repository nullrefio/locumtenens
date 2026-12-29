using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;

[ReadOnly(true)]
public class ApplicationStatusCountModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(JobApplicationStatusConstants))]
    public JobApplicationStatusConstants Status { get; internal set; }

    [Required]
    public int Count { get; internal set; }
}
