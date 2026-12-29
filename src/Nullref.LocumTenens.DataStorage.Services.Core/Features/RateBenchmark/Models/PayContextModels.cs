using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

/// <summary>
/// The pay context of a market: the BLS staff wage for the occupation beside the pay advertised on this board for the
/// same specialty and state (a demo figure), on one hourly axis, with what the state's prices make of it
/// (market data plan V4).
/// </summary>
[ReadOnly(true)]
public class PayContextModel : AbstractValidatableModel, IModel
{
    /// <summary>The conversion to an hourly figure, in words, printed with the chart.</summary>
    public const string ConversionRuleText = "Advertised pay is converted to an hourly figure: daily rates are divided by 9, weekly by 40 and annual by 2,080.";

    /// <summary>False when this specialty or credential has no matching BLS occupation; every BLS figure is then null.</summary>
    [Required]
    public bool HasOccupation { get; internal set; }

    [MaxLength(DbEntity.OccupationWage.MaxLengthValues.SocCode)]
    public string? SocCode { get; internal set; }

    [MaxLength(DbEntity.OccupationWage.MaxLengthValues.Title)]
    public string? OccupationTitle { get; internal set; }

    /// <summary>The market profession key (for the projection chart) when the specialty is one of the offered ones.</summary>
    [MaxLength(60)]
    public string? ProfessionKey { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    public string? StateSlug { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string? StateName { get; internal set; }

    /// <summary>BLS staff wage, hourly, for the state asked (national when no state was asked). Null where BLS does not publish it.</summary>
    public decimal? StaffHourlyP25 { get; internal set; }
    public decimal? StaffHourlyMedian { get; internal set; }
    public decimal? StaffHourlyP75 { get; internal set; }

    /// <summary>"top-coded" or "not available" when BLS withholds the state's figure; null otherwise.</summary>
    [MaxLength(DbEntity.OccupationWage.MaxLengthValues.MedianNote)]
    public string? StaffNote { get; internal set; }

    /// <summary>The same band for the whole country, so a state with no published wage still has a reference.</summary>
    public decimal? NationalStaffHourlyP25 { get; internal set; }
    public decimal? NationalStaffHourlyMedian { get; internal set; }
    public decimal? NationalStaffHourlyP75 { get; internal set; }

    public int? StaffYear { get; internal set; }

    /// <summary>True when the board has enough postings of this kind to say what it advertises. Demo data.</summary>
    [Required]
    public bool HasAdvertised { get; internal set; }

    /// <summary>The unit the advertised pay is quoted in before conversion.</summary>
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants? AdvertisedUnit { get; internal set; }

    [EnumDataType(typeof(RateBenchmarkLevelConstants))]
    public RateBenchmarkLevelConstants? AdvertisedLevel { get; internal set; }

    /// <summary>When the advertised band is of a wider market than the one asked for, which one ("all Physician postings in Texas"); null when it is the market asked for.</summary>
    [MaxLength(200)]
    public string? AdvertisedMarket { get; internal set; }

    public int? AdvertisedPostingCount { get; internal set; }
    public decimal? AdvertisedHourlyP25 { get; internal set; }
    public decimal? AdvertisedHourlyMedian { get; internal set; }
    public decimal? AdvertisedHourlyP75 { get; internal set; }

    [Required]
    [MaxLength(200)]
    public string ConversionRule { get; internal set; } = ConversionRuleText;

    /// <summary>BEA regional price parity for the state, all items (100 is the national average); null when no state was asked.</summary>
    public decimal? StatePriceParity { get; internal set; }

    /// <summary>The advertised median, in what it buys at national-average prices: median / (parity / 100).</summary>
    public decimal? AdvertisedMedianAtNationalPrices { get; internal set; }

    /// <summary>The factor the demo seeder applied to pay in this state (state over national BLS median for the occupation), clamped; null when no state was asked.</summary>
    public decimal? DemoPayFactor { get; internal set; }

    /// <summary>True when the occupation's own state median was not published and the all-healthcare-practitioners ratio stood in (or 1).</summary>
    [Required]
    public bool DemoPayFactorIsFallback { get; internal set; }

    [Required]
    public IReadOnlyList<MarketSourceModel> Sources { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{SocCode} {StateSlug ?? "US"}: staff {StaffHourlyMedian}, advertised {AdvertisedHourlyMedian}";
}
