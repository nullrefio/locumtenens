using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;

/// <summary>Which state's buyers to summarise.</summary>
public class StateBuyersQueryModel : IValidatableObject, IModel
{
    /// <summary>A state slug or abbreviation. Required.</summary>
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? State { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>One bar of a histogram: a band's label and how many hospitals or nursing homes fall in it.</summary>
[ReadOnly(true)]
public class CountBandModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(40)]
    public string Label { get; internal set; }

    [Required]
    public int Count { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Label}: {Count}";
}

/// <summary>Hospitals of one setting (rural or urban) in the state: how many, and what they spend on contract labor.</summary>
[ReadOnly(true)]
public class HospitalSplitModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(10)]
    public string Setting { get; internal set; }

    /// <summary>Hospitals with a salary figure, the ones the share is built on.</summary>
    [Required]
    public int Hospitals { get; internal set; }

    public decimal? ContractLabor { get; internal set; }

    public decimal? Salaries { get; internal set; }

    /// <summary>Contract labor over salaries; null when fewer than the minimum number of hospitals back it.</summary>
    public decimal? Share { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Setting}: {Hospitals}";
}

/// <summary>V5: what the state's hospitals spend on contract (agency) labor. No hospital is named.</summary>
[ReadOnly(true)]
public class HospitalBuyersModel : AbstractValidatableModel, IModel
{
    /// <summary>Hospitals in the state's latest cost reports.</summary>
    [Required]
    public int HospitalCount { get; internal set; }

    /// <summary>Of those, how many report a salary figure (the share is only defined for them).</summary>
    [Required]
    public int WithSalariesCount { get; internal set; }

    /// <summary>Of those, how many claim any contract labor.</summary>
    [Required]
    public int ClaimedContractLaborCount { get; internal set; }

    /// <summary>The state's total contract labor, direct patient care, in dollars; null when no hospital reports a salary figure.</summary>
    public decimal? TotalContractLabor { get; internal set; }

    public decimal? TotalSalaries { get; internal set; }

    /// <summary>Contract labor over salaries, on hospitals with salaries; null under the minimum number of reports.</summary>
    public decimal? ContractLaborShare { get; internal set; }

    public decimal? NationalShare { get; internal set; }

    /// <summary>Hospitals by band of contract labor as a share of salaries; empty under the minimum number of reports.</summary>
    [Required]
    public IReadOnlyList<CountBandModel> Bands { get; internal set; } = [];

    [Required]
    public IReadOnlyList<HospitalSplitModel> Settings { get; internal set; } = [];
}

/// <summary>One quarter of the agency-share trend: the state's share and the country's.</summary>
[ReadOnly(true)]
public class AgencyTrendPointModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.NursingHomeStaffing.MaxLengthValues.Quarter)]
    public string Quarter { get; internal set; }

    public decimal? StateShare { get; internal set; }

    public decimal? NationalShare { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Quarter}: {StateShare}";
}

/// <summary>V6: nursing-home agency staffing in the state. No home is named.</summary>
[ReadOnly(true)]
public class NursingHomeBuyersModel : AbstractValidatableModel, IModel
{
    [MaxLength(DbEntity.NursingHomeStaffing.MaxLengthValues.Quarter)]
    public string? LatestQuarter { get; internal set; }

    /// <summary>Homes that reported direct-care hours in the latest quarter.</summary>
    [Required]
    public int HomeCount { get; internal set; }

    [Required]
    public IReadOnlyList<AgencyTrendPointModel> Trend { get; internal set; } = [];

    /// <summary>Homes by band of agency share in the latest quarter; empty under the minimum number of homes.</summary>
    [Required]
    public IReadOnlyList<CountBandModel> Bands { get; internal set; } = [];
}

/// <summary>What the state's hospitals and nursing homes spend on agency labor: the public buyer panels (V5, V6).</summary>
[ReadOnly(true)]
public class StateBuyersModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    public string StateSlug { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string StateName { get; internal set; }

    [Required]
    public HospitalBuyersModel Hospitals { get; internal set; }

    [Required]
    public NursingHomeBuyersModel NursingHomes { get; internal set; }

    [Required]
    public IReadOnlyList<MarketSourceModel> Sources { get; internal set; } = [];

    [Required]
    [MaxLength(600)]
    public string Caveat { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{StateSlug}: {Hospitals?.HospitalCount} hospitals";
}

/// <summary>Where the facility's contract-labor share sits among real hospitals of its size in its state (V10).</summary>
[ReadOnly(true)]
public class FacilityHospitalComparisonModel : AbstractValidatableModel, IModel
{
    /// <summary>The bed-size band the comparison uses ("100 to 299 beds"); null when the facility has no bed count.</summary>
    [MaxLength(40)]
    public string? BedBand { get; internal set; }

    /// <summary>True when too few hospitals sat in the band, so every hospital in the state is compared instead.</summary>
    [Required]
    public bool WidenedToState { get; internal set; }

    /// <summary>Hospitals with a salary figure in the comparison set.</summary>
    [Required]
    public int Hospitals { get; internal set; }

    public decimal? Median { get; internal set; }

    public decimal? P25 { get; internal set; }

    public decimal? P75 { get; internal set; }

    public decimal? StateShare { get; internal set; }

    public decimal? NationalShare { get; internal set; }
}

/// <summary>V10: the facility's market from public data: its county's shortage status and how its state's real hospitals and nursing homes use agency labor.</summary>
[ReadOnly(true)]
public class FacilityMarketModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string FacilityName { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string? StateAbbr { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string? StateName { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    public string? StateSlug { get; internal set; }

    public int? BedCount { get; internal set; }

    [MaxLength(DbEntity.CountyProfile.MaxLengthValues.CountyFips)]
    public string? CountyFips { get; internal set; }

    [MaxLength(DbEntity.CountyProfile.MaxLengthValues.Name)]
    public string? CountyName { get; internal set; }

    /// <summary>How the county was found: "city" (the most populous ZIP of the facility's city and state), "jobs" (the most common county of its postings) or null when neither worked.</summary>
    [MaxLength(10)]
    public string? CountyMethod { get; internal set; }

    /// <summary>The county's primary care designation, in the same fields as a job's location card; null when the county has none or is unknown.</summary>
    public LocationShortageModel? PrimaryCare { get; internal set; }

    public FacilityHospitalComparisonModel? Hospitals { get; internal set; }

    [MaxLength(DbEntity.NursingHomeStaffing.MaxLengthValues.Quarter)]
    public string? NursingHomeQuarter { get; internal set; }

    public decimal? NursingHomeStateShare { get; internal set; }

    public decimal? NursingHomeNationalShare { get; internal set; }

    [Required]
    public IReadOnlyList<MarketSourceModel> Sources { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{FacilityName}: {CountyName}";
}
