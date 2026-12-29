using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

/// <summary>
/// What a package works out to. Gross amounts only — <b>there is no tax estimate</b>. Stipends are
/// typically non-taxable only if the clinician qualifies (it depends on their tax home), so the
/// page labels them that way and nothing here is tax advice.
/// </summary>
[ReadOnly(true)]
public class PayCalculatorResultModel : AbstractValidatableModel, IModel
{
    /// <summary>Weekly pay that is taxable: the hourly rate times the hours, or the figure entered.</summary>
    [Required]
    public decimal WeeklyTaxable { get; internal set; }

    /// <summary>Weekly housing plus meals stipends as entered. Never includes the GSA reference.</summary>
    [Required]
    public decimal WeeklyStipends { get; internal set; }

    [Required]
    public decimal WeeklyGross { get; internal set; }

    [Required]
    public decimal ContractTotal { get; internal set; }

    /// <summary>
    /// Everything paid in a week divided by the hours worked — the "blended rate" recruiters quote,
    /// which is why an hourly rate that looks low can still be a good package.
    /// </summary>
    [Required]
    public decimal BlendedHourly { get; internal set; }

    /// <summary>
    /// The federal per diem for the place asked about, shown beside the result for comparison only.
    /// Null when it was not asked for.
    /// </summary>
    public PerDiemModel? GsaReference { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{WeeklyGross}/week";
}
