using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Models;

/// <summary>An organization that employs clinicians in a specialty and state, by registry headcount.</summary>
[ReadOnly(true)]
public class MarketTargetModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.NpiNumber)]
    public string Npi { get; internal set; }

    [Required]
    [MaxLength(300)]
    public string Name { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string? State { get; internal set; }

    [Required]
    public int ClinicianCount { get; internal set; }
}
