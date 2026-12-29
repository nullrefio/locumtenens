using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Models;

[ReadOnly(true)]
public class DisciplineModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid Id { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Code)]
    public string Code { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.LongName)]
    public string LongName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Slug)]
    public string Slug { get; internal set; }

    [Required]
    public int SortOrder { get; internal set; }

    [Required]
    public bool IsFeatured { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
