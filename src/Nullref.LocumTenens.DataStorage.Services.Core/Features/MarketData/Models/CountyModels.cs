using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;

/// <summary>Which state's counties to shade, and for which kind of shortage area.</summary>
public class CountyShortageQueryModel : IValidatableObject, IModel
{
    /// <summary>A state slug ("texas") or abbreviation ("TX"). The service refuses a missing or unknown one.</summary>
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? State { get; set; }

    /// <summary>Which designation to show. Defaults to primary care.</summary>
    [EnumDataType(typeof(ShortageDisciplineConstants))]
    public ShortageDisciplineConstants? Discipline { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>
/// One county of a state's shortage map. A county HRSA does not designate is a real answer (<see cref="IsDesignated"/>
/// false), not a missing one; a blank <see cref="MaxScore"/> on a designated county is a designation published without a
/// score.
/// </summary>
[ReadOnly(true)]
public class CountyShortagePointModel : AbstractValidatableModel, IModel
{
    /// <summary>Five digits; the key the map geometry uses.</summary>
    [Required]
    [MaxLength(DbEntity.CountyProfile.MaxLengthValues.CountyFips)]
    public string CountyFips { get; internal set; }

    /// <summary>For example "Harris County".</summary>
    [Required]
    [MaxLength(DbEntity.CountyProfile.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    public int? Population { get; internal set; }

    /// <summary>True when the county has any live designation of this kind, geographic or not (see <see cref="IsGeographic"/>).</summary>
    [Required]
    public bool IsDesignated { get; internal set; }

    /// <summary>True when the county has a live geographic designation. The map shades by this; the others are drawn apart.</summary>
    [Required]
    public bool IsGeographic { get; internal set; }

    /// <summary>The geographic designations' highest score; null when there is none, or none has a score.</summary>
    public int? GeographicScore { get; internal set; }

    /// <summary>Whole county or only parts of it; null without a geographic designation.</summary>
    [EnumDataType(typeof(ShortageCoverageConstants))]
    public ShortageCoverageConstants? Coverage { get; internal set; }

    /// <summary>The population-group and facility designations' highest score; these never drive the badge.</summary>
    public int? OtherScore { get; internal set; }

    /// <summary>The strongest live designation's score (higher is worse). Null when not designated, or designated without a score.</summary>
    public int? MaxScore { get; internal set; }

    /// <summary>True when a live designation is geographic; only those qualify for the Medicare 10% HPSA bonus.</summary>
    [Required]
    public bool HasGeographic { get; internal set; }

    [MaxLength(DbEntity.ShortageAreaCounty.MaxLengthValues.RuralStatus)]
    public string? RuralStatus { get; internal set; }

    [Required]
    public int DesignationCount { get; internal set; }

    public int? DesignatedPopulation { get; internal set; }

    /// <summary>How many demo postings this board shows in the county (published, open). Demo data.</summary>
    [Required]
    public int DemoPostings { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{CountyFips} {Name}: {MaxScore}";
}

/// <summary>Every county of one state with its shortage designation of one kind, and the sources behind it.</summary>
[ReadOnly(true)]
public class CountyShortageModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string StateAbbr { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string StateName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    public string StateSlug { get; internal set; }

    [Required]
    [EnumDataType(typeof(ShortageDisciplineConstants))]
    public ShortageDisciplineConstants Discipline { get; internal set; }

    [Required]
    public int CountyCount { get; internal set; }

    /// <summary>Counties with any live designation of this kind (geographic or not).</summary>
    [Required]
    public int DesignatedCount { get; internal set; }

    /// <summary>Counties with a live geographic designation, whole or partial; the ones the map shades.</summary>
    [Required]
    public int GeographicCount { get; internal set; }

    /// <summary>Of <see cref="GeographicCount"/>, the counties where the designation covers the whole county.</summary>
    [Required]
    public int GeographicWholeCount { get; internal set; }

    /// <summary>Counties with only population-group or facility designations.</summary>
    [Required]
    public int OtherOnlyCount { get; internal set; }

    [Required]
    public IReadOnlyList<CountyShortagePointModel> Counties { get; internal set; } = [];

    [Required]
    public IReadOnlyList<MarketSourceModel> Sources { get; internal set; } = [];

    /// <summary>The plain-words limit of this map, printed with it.</summary>
    [Required]
    [MaxLength(700)]
    public string Caveat { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{StateAbbr} {Discipline}: {DesignatedCount}/{CountyCount}";
}

/// <summary>Which posting's location to explain: its public reference id, with or without the <c>job-</c> prefix.</summary>
public class LocationInsightQueryModel : IValidatableObject, IModel
{
    [MaxLength(DbEntity.Job.MaxLengthValues.ReferenceId)]
    [AutoTrim]
    public string? JobReferenceId { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>One kind of shortage designation in a job's county.</summary>
[ReadOnly(true)]
public class LocationShortageModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(ShortageDisciplineConstants))]
    public ShortageDisciplineConstants Discipline { get; internal set; }

    /// <summary>Null when HRSA published the designation without a score.</summary>
    public int? MaxScore { get; internal set; }

    [Required]
    public bool HasGeographic { get; internal set; }

    /// <summary>The geographic designations' highest score; null without one.</summary>
    public int? GeographicScore { get; internal set; }

    [EnumDataType(typeof(ShortageCoverageConstants))]
    public ShortageCoverageConstants? Coverage { get; internal set; }

    /// <summary>The population-group and facility designations' highest score; null without one.</summary>
    public int? OtherScore { get; internal set; }

    [Required]
    public int DesignationCount { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Discipline}: {MaxScore}";
}

/// <summary>
/// What the public data says about where a job is: its county, whether HRSA designates it a shortage area, the county's
/// rent and income, the state's price level and the state's projected outlook for the job's profession. The job itself is
/// demo data; every figure here is public and the sources are listed.
/// </summary>
[ReadOnly(true)]
public class LocationInsightModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Job.MaxLengthValues.ReferenceId)]
    public string JobReferenceId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string StateAbbr { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string StateName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    public string StateSlug { get; internal set; }

    /// <summary>Null when the posting has no ZIP the county table knows.</summary>
    [MaxLength(DbEntity.CountyProfile.MaxLengthValues.CountyFips)]
    public string? CountyFips { get; internal set; }

    [MaxLength(DbEntity.CountyProfile.MaxLengthValues.Name)]
    public string? CountyName { get; internal set; }

    public int? CountyPopulation { get; internal set; }

    public int? MedianGrossRent { get; internal set; }

    public int? MedianHouseholdIncome { get; internal set; }

    /// <summary>The most rural designation's status in the county; null when HRSA designates none there.</summary>
    [MaxLength(DbEntity.ShortageAreaCounty.MaxLengthValues.RuralStatus)]
    public string? RuralStatus { get; internal set; }

    /// <summary>Primary care, mental health and dental designations the county has (the ones it lacks are not listed).</summary>
    [Required]
    public IReadOnlyList<LocationShortageModel> Shortages { get; internal set; } = [];

    /// <summary>The state's BEA price parity, all items (the country is 100); null when not published.</summary>
    public decimal? StatePriceParity { get; internal set; }

    /// <summary>The label of the profession the job maps to (<c>MarketProfessionMap</c>); null when it maps to none.</summary>
    [MaxLength(120)]
    public string? ProfessionLabel { get; internal set; }

    /// <summary>The profession key, so the website can link to the market page for it.</summary>
    [MaxLength(60)]
    public string? Profession { get; internal set; }

    /// <summary>The projection year the outlook is for.</summary>
    public int? OutlookYear { get; internal set; }

    /// <summary>HRSA's projected supply as a share of demand for the profession in the state; null when not published or not mapped.</summary>
    public decimal? StateOutlook { get; internal set; }

    [Required]
    public IReadOnlyList<MarketSourceModel> Sources { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{JobReferenceId}: {CountyName}";
}
