using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

/// <summary>
/// A count of live jobs under one taxonomy value. One shape for all three axes rather than three
/// near-identical models, because every consumer of them does the same thing: render a link with a
/// number beside it.
/// </summary>
[ReadOnly(true)]
public class JobFacetModel : AbstractValidatableModel, IModel
{
    /// <summary>Facets span specialties, disciplines and states, so the cap is the widest of those columns.</summary>
    public readonly struct MaxLengthValues
    {
        public const int Name = 200;
        public const int Slug = 200;
    }

    [Required]
    public Guid Id { get; internal set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [Required]
    [MaxLength(MaxLengthValues.Slug)]
    public string Slug { get; internal set; }

    /// <summary>Set on specialty facets; the specialty's primary discipline.</summary>
    public Guid? DisciplineId { get; internal set; }

    [Required]
    public int Count { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Name} ({Count})";
}
