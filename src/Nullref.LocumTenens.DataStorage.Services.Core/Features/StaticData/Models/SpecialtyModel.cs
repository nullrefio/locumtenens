using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Models;

[ReadOnly(true)]
public class SpecialtyModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid Id { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    public string Slug { get; internal set; }

    /// <summary>
    /// The specialty's primary discipline — a default and a label, never a constraint on which
    /// discipline a job in this specialty may carry. See <c>DbEntity.Discipline</c>.
    /// </summary>
    [Required]
    public Guid DisciplineId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Name)]
    public string Discipline { get; internal set; }

    [Required]
    public int DemandWeight { get; internal set; }

    [Required]
    public bool IsFeatured { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
