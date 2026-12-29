using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Models;

/// <summary>Which state's buyers to rank, and which specialty's registry employers to line them up with.</summary>
public class BuyerTargetsQueryModel : IValidatableObject, IModel
{
    public const int MaxCount = 50;

    /// <summary>A state abbreviation or slug. Required.</summary>
    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    [AutoTrim]
    public string State { get; set; } = string.Empty;

    /// <summary>The specialty whose registry employers are merged in; left out, the hospitals and homes are ranked without the registry.</summary>
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? SpecialtySlug { get; set; }

    [Required]
    [Range(1, MaxCount)]
    public int Count { get; set; } = 25;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>A hospital ranked by what it spends on contract labor, with the registry employer it lines up with, if any.</summary>
[ReadOnly(true)]
public class BuyerHospitalModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.HospitalContractLabor.MaxLengthValues.Ccn)]
    public string Ccn { get; internal set; }

    [Required]
    [MaxLength(DbEntity.HospitalContractLabor.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [MaxLength(DbEntity.HospitalContractLabor.MaxLengthValues.City)]
    public string? City { get; internal set; }

    /// <summary>Contract labor, direct patient care, in dollars; null when the report claims none.</summary>
    public decimal? ContractLabor { get; internal set; }

    /// <summary>Contract labor over salaries; null when the report has no salary figure.</summary>
    public decimal? ShareOfSalaries { get; internal set; }

    public int? Beds { get; internal set; }

    /// <summary>True for a rural hospital, false for urban, by geography (not the Medicare payment class); null when unknown.</summary>
    public bool? IsRural { get; internal set; }

    /// <summary>"Rural" or "Urban" when Medicare pays the hospital in the other class than its geography (a metro hospital reclassified rural, say); null when they agree or either is unknown.</summary>
    [MaxLength(DbEntity.HospitalContractLabor.MaxLengthValues.MedicareRuralClass)]
    public string? MedicareRuralClass { get; internal set; }

    /// <summary>The registry employer with the same normalised name, city and state; null when none matches.</summary>
    [MaxLength(DbEntity.Clinician.MaxLengthValues.NpiNumber)]
    public string? MatchedNpi { get; internal set; }

    public int? MatchedClinicianCount { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Ccn} {Name}";
}

/// <summary>A nursing home ranked by its share of direct-care hours bought from agencies in the latest quarter.</summary>
[ReadOnly(true)]
public class BuyerNursingHomeModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.NursingHomeStaffing.MaxLengthValues.ProviderNumber)]
    public string ProviderNumber { get; internal set; }

    [Required]
    [MaxLength(DbEntity.NursingHomeStaffing.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [MaxLength(DbEntity.NursingHomeStaffing.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [Required]
    public decimal AgencyShare { get; internal set; }

    [Required]
    public decimal ContractHours { get; internal set; }

    [Required]
    public decimal TotalHours { get; internal set; }

    [Required]
    public decimal ResidentDays { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{ProviderNumber} {Name}";
}

/// <summary>How the registry employer list and the hospital list line up, by normalised name, city and state only.</summary>
[ReadOnly(true)]
public class BuyerMergeModel : AbstractValidatableModel, IModel
{
    /// <summary>False when no specialty was named, it has no registry pairing, or the registry did not answer.</summary>
    [Required]
    public bool RegistryAvailable { get; internal set; }

    [Required]
    public int EmployerCount { get; internal set; }

    /// <summary>Employers that match a hospital of the state (any hospital, not only the ranked ones).</summary>
    [Required]
    public int MatchedEmployerCount { get; internal set; }

    /// <summary>Matched employers over employers; null with no employers.</summary>
    public decimal? MatchRate { get; internal set; }

    /// <summary>Of the ranked hospitals, how many line up with an employer.</summary>
    [Required]
    public int MatchedRankedHospitalCount { get; internal set; }

    /// <summary>Employers with no hospital behind them (physician groups, staffing firms, clinics, or a spelling that differs).</summary>
    [Required]
    public IReadOnlyList<MarketTargetModel> UnmatchedEmployers { get; internal set; } = [];
}

/// <summary>Site admins' ranked buyers in a state (D9): hospitals by contract labor, nursing homes by agency share, merged with the registry's employers.</summary>
[ReadOnly(true)]
public class BuyerTargetsModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string StateAbbr { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string StateName { get; internal set; }

    /// <summary>Hospitals in the state's latest cost reports, ranked or not.</summary>
    [Required]
    public int HospitalCount { get; internal set; }

    [Required]
    public IReadOnlyList<BuyerHospitalModel> Hospitals { get; internal set; } = [];

    [MaxLength(DbEntity.NursingHomeStaffing.MaxLengthValues.Quarter)]
    public string? NursingHomeQuarter { get; internal set; }

    /// <summary>Homes with enough resident-days in the quarter to rank (a home with a few residents can show any share).</summary>
    [Required]
    public int NursingHomeCount { get; internal set; }

    [Required]
    public IReadOnlyList<BuyerNursingHomeModel> NursingHomes { get; internal set; } = [];

    [Required]
    public BuyerMergeModel Merge { get; internal set; }

    [Required]
    public IReadOnlyList<MarketSourceModel> Sources { get; internal set; } = [];
}
