using System.Text;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;

/// <summary>
/// Arithmetic and wording for the buyer panels (market data plan V5, V6, V10, D9): contract labor as a share of
/// hospital salaries, nursing-home agency share, the bands they are counted in, bed-size bands, quantiles, and the
/// name normalisation used to line a hospital up with a registry employer. Pure; no database.
/// </summary>
public static class BuyerStatistics
{
    /// <summary>A hospital's contract labor over its salaries. Null without a salary figure; a blank contract line is "none claimed" and counts as zero.</summary>
    public static decimal? HospitalShare(decimal? contractLabor, decimal? salaries)
        => salaries is > 0 ? Math.Max(0m, contractLabor ?? 0m) / salaries.Value : null;

    /// <summary>A nursing home's contract share of RN, LPN and nursing-assistant hours. Null when it reported no hours.</summary>
    public static decimal? AgencyShare(decimal totalHours, decimal contractHours)
        => totalHours > 0 ? contractHours / totalHours : null;

    // ------------------------------------------------------------------------------------ bands

    /// <summary>Upper edges (exclusive) of the bands above "none": a share of exactly zero is its own first band.</summary>
    private static readonly decimal[] HospitalEdges = [0.02m, 0.05m, 0.10m, 0.20m];

    public static readonly string[] HospitalBandLabels = ["None claimed", "Under 2%", "2 to 5%", "5 to 10%", "10 to 20%", "20% or more"];

    private static readonly decimal[] AgencyEdges = [0.05m, 0.10m, 0.20m, 0.35m];

    public static readonly string[] AgencyBandLabels = ["No agency hours", "Under 5%", "5 to 10%", "10 to 20%", "20 to 35%", "35% or more"];

    public static int HospitalBand(decimal share) => BandIndex(share, HospitalEdges);

    public static int AgencyBand(decimal share) => BandIndex(share, AgencyEdges);

    private static int BandIndex(decimal share, decimal[] edges)
    {
        if (share <= 0) return 0;
        for (var i = 0; i < edges.Length; i++)
            if (share < edges[i]) return i + 1;
        return edges.Length + 1;
    }

    // ------------------------------------------------------------------------------------ beds

    public static readonly string[] BedBandLabels = ["Under 100 beds", "100 to 299 beds", "300 or more beds"];

    /// <summary>The bed-size band's index, or null when the hospital reports no beds.</summary>
    public static int? BedBand(int? beds) => beds is null or <= 0 ? null : beds < 100 ? 0 : beds < 300 ? 1 : 2;

    // ------------------------------------------------------------------------------------ quantiles

    /// <summary>The p-quantile (0 to 1) by linear interpolation between the closest ranks; null for no values.</summary>
    public static decimal? Quantile(IReadOnlyCollection<decimal> values, decimal p)
    {
        if (values.Count == 0) return null;
        var sorted = values.Order().ToArray();
        if (sorted.Length == 1) return sorted[0];
        var position = p * (sorted.Length - 1);
        var lower = (int)Math.Floor(position);
        var upper = Math.Min(lower + 1, sorted.Length - 1);
        return sorted[lower] + (sorted[upper] - sorted[lower]) * (position - lower);
    }

    // ------------------------------------------------------------------------------------ matching

    /// <summary>
    /// The comparable form of a name or a city: lower case, "&amp;" as "and", everything but letters and digits dropped, and
    /// nothing else. No suffix stripping and no similarity: two names match when they are the same words.
    /// </summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.Replace("&", " and ").ToLowerInvariant())
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
        return sb.ToString();
    }

    public static string MatchKey(string? name, string? city, string? stateAbbr)
        => $"{Normalize(name)}|{Normalize(city)}|{(stateAbbr ?? string.Empty).Trim().ToUpperInvariant()}";
}
