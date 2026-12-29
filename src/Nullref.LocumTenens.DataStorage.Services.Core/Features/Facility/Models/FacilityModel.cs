using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>
/// The public face of a facility — what the job detail page's "About this facility" panel and the
/// facility landing page render. Everything here is deliberately public; a facility's own users
/// read the same model.
/// </summary>
[ReadOnly(true)]
public class FacilityModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Slug)]
    public string Slug { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.City)]
    public string? City { get; internal set; }

    public Guid? StateId { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string? StateAbbr { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Setting)]
    public string? Setting { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.WebsiteUrl)]
    public string? WebsiteUrl { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Phone)]
    public string? Phone { get; internal set; }

    public int? BedCount { get; internal set; }

    [MaxLength(ModelMaxLengthValues.UnboundedText)]
    public string? About { get; internal set; }

    /// <summary>Live postings. What makes a facility page worth linking to rather than a dead end.</summary>
    [Required]
    public int OpenJobCount { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
