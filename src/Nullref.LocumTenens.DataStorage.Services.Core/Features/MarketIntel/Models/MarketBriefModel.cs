using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Models;

/// <summary>
/// The clinician supply picture for one specialty (and optionally one state) from the public NPI
/// registry, set beside the open postings on this site. Read from the last stored snapshot; no
/// request ever waits on the registry.
/// </summary>
[ReadOnly(true)]
public class MarketBriefModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    public string SpecialtySlug { get; internal set; }

    [MaxLength(DbEntity.Specialty.MaxLengthValues.Name)]
    public string? SpecialtyName { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string? State { get; internal set; }

    /// <summary>False when there is nothing to show; <see cref="Note"/> says why.</summary>
    [Required]
    public bool Available { get; internal set; }

    /// <summary>Why a brief is unavailable (no registry pairing, not refreshed yet), or a caveat on a figure.</summary>
    [MaxLength(300)]
    public string? Note { get; internal set; }

    /// <summary>Published, active postings on this site for the same specialty (and state).</summary>
    [Required]
    public int OpenJobs { get; internal set; }

    public int? ProviderCount { get; internal set; }

    public decimal? Per100k { get; internal set; }

    public decimal? StatePer100k { get; internal set; }

    public decimal? NationalPer100k { get; internal set; }

    /// <summary>Share of providers with a known graduation year who graduated 30+ years ago. Registry data has gaps; see <see cref="KnownGraduationShare"/>.</summary>
    public decimal? RetirementExposure { get; internal set; }

    /// <summary>Share of providers whose graduation year is known. The honest denominator for the figure above.</summary>
    public decimal? KnownGraduationShare { get; internal set; }

    public int? NewNpiLast90Days { get; internal set; }

    public int? NewNpiLast12Months { get; internal set; }

    /// <summary>When the registry last answered for this brief.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? RefreshedTimestamp { get; internal set; }

    [MaxLength(200)]
    public string? Source { get; internal set; }
}
