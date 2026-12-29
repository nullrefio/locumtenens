using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Models;

[ReadOnly(true)]
public class StateModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid Id { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string Abbr { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    public string Slug { get; internal set; }

    [Required]
    public Guid RegionId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Region.MaxLengthValues.Name)]
    public string Region { get; internal set; }

    /// <summary>False for the Armed Forces designations, which carry no postings.</summary>
    [Required]
    public bool IsJobLocation { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
