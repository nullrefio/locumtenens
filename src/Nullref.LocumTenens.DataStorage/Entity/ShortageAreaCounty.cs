namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// The strongest live HRSA shortage-area designation in one county for one discipline (primary care, dental or
/// mental health). Public data from the build script's aggregate file, loaded by the seeder and never rebased.
/// </summary>
/// <remarks>
/// <para>
/// Withdrawn and "proposed for withdrawal" designations are left out when the file is built, so every row here is a
/// designation HRSA currently stands behind. A county with no row is not designated, which is a fact, unlike a
/// blank <see cref="MaxScore"/>, which is a designation HRSA published without a score.
/// </para>
/// <para>
/// The split between <see cref="GeographicMaxScore"/> and <see cref="OtherMaxScore"/> matters to a clinician: a
/// geographic designation says the area is short of providers (and is the only kind the Medicare 10% HPSA bonus applies
/// to), while a population-group or facility designation (a health center, a rural health clinic, a prison, a
/// low-income group) says a site or a group is underserved and almost every county has one. The job badge, the search
/// filter and the county map's shading use the geographic score only.
/// </para>
/// </remarks>
public class ShortageAreaCounty : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int CountyFips = 5;
        public const int RuralStatus = 20;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The five-digit state-and-county FIPS code, leading zeros kept.</summary>
    [Required]
    [MaxLength(MaxLengthValues.CountyFips)]
    public string CountyFips { get; set; }

    [Required]
    [Indexed(name: "ShortageAreaCountyStateIdDiscipline", columnIndex: 0)]
    public Guid StateId { get; set; }

    [Required]
    [Indexed(name: "ShortageAreaCountyStateIdDiscipline", columnIndex: 1)]
    public ShortageDisciplineConstants Discipline { get; set; }

    /// <summary>The highest HPSA score among the county's live designations (0-26; higher is more severe). Null when none has a score.</summary>
    public int? MaxScore { get; set; }

    /// <summary>True when at least one live designation is geographic (or high-needs geographic).</summary>
    [Required]
    public bool HasGeographic { get; set; }

    /// <summary>The highest score among the county's live geographic designations. Null when there is none, or none has a score.</summary>
    public int? GeographicMaxScore { get; set; }

    /// <summary>Whole when a geographic designation is the single county, Partial when only tracts or subdivisions are. Null without a geographic designation.</summary>
    public ShortageCoverageConstants? GeographicCoverage { get; set; }

    /// <summary>The highest score among population-group and facility designations. Null when there is none, or none has a score.</summary>
    public int? OtherMaxScore { get; set; }

    /// <summary><c>Rural</c>, <c>Partially Rural</c>, <c>Non-Rural</c> or <c>Unknown</c>; the most rural designation wins. Null when HRSA gives none.</summary>
    [MaxLength(MaxLengthValues.RuralStatus)]
    public string? RuralStatus { get; set; }

    /// <summary>How many distinct live designations touch the county.</summary>
    [Required]
    public int DesignationCount { get; set; }

    /// <summary>The population of those designations (each counted once), which can exceed the county's own when a designation spans several.</summary>
    public int? DesignatedPopulation { get; set; }

    // Navigation properties
    public virtual State State { get; set; } = null!;
}
