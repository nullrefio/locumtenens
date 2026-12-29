namespace Nullref.LocumTenens.Infrastructure;

/// <summary>One open posting reduced to what a rate cell needs: where it sits and its one pay figure.</summary>
public sealed record PostingRateFact(
    Guid DisciplineId,
    Guid SpecialtyId,
    Guid StateId,
    CompUnitConstants Unit,
    decimal Value);

/// <summary>One computed cell. A null axis means that axis is rolled up.</summary>
public sealed record RateCell(
    Guid? DisciplineId,
    Guid? SpecialtyId,
    Guid? StateId,
    CompUnitConstants Unit,
    int PostingCount,
    decimal P25,
    decimal Median,
    decimal P75);

/// <summary>
/// The arithmetic of Rate Benchmarks. Pure — no <c>DbContext</c>, no clock — so every rule is
/// testable from a list of numbers. Lives in Infrastructure (no EF dependency) so the snapshot
/// service and the demo-data seeder, which sits below the service layer, run the very same code.
/// </summary>
public static class RateStatistics
{
    /// <summary>
    /// The one figure a posting contributes: the midpoint of its band, or its single figure when it
    /// quotes no band. Rounded to cents so a band never produces a fractional cent.
    /// </summary>
    public static decimal PostingValue(decimal low, decimal? high)
        => high is { } top ? Math.Round((low + top) / 2m, 2, MidpointRounding.AwayFromZero) : low;

    /// <summary>
    /// A percentile by linear interpolation between closest ranks (the common "type 7" definition,
    /// what a spreadsheet's PERCENTILE returns). <paramref name="fraction"/> is 0 to 1; the values
    /// must already be sorted ascending and not empty.
    /// </summary>
    public static decimal Percentile(IReadOnlyList<decimal> sortedAscending, double fraction)
    {
        if (sortedAscending.Count == 0)
            throw new ArgumentException("A percentile needs at least one value.", nameof(sortedAscending));
        if (fraction is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(fraction));

        if (sortedAscending.Count == 1) return sortedAscending[0];

        var rank = fraction * (sortedAscending.Count - 1);
        var lower = (int)Math.Floor(rank);
        var upper = (int)Math.Ceiling(rank);
        if (lower == upper) return sortedAscending[lower];

        var weight = (decimal)(rank - lower);
        var value = sortedAscending[lower] + ((sortedAscending[upper] - sortedAscending[lower]) * weight);
        return Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Every cell the postings fall into, including every roll-up: each of the three axes (credential,
    /// specialty, state) is either kept or rolled up, which is eight combinations, and a cell is always
    /// one comp unit — pay is never averaged across units. A cell holding fewer than
    /// <paramref name="minimumPostings"/> postings is left out entirely (never a thin number).
    /// </summary>
    public static List<RateCell> ComputeCells(IEnumerable<PostingRateFact> facts, int minimumPostings)
    {
        var groups = new Dictionary<(Guid? Discipline, Guid? Specialty, Guid? State, CompUnitConstants Unit), List<decimal>>();

        foreach (var fact in facts)
        {
            for (var mask = 0; mask < 8; mask++)
            {
                var key = (
                    (mask & 1) != 0 ? fact.DisciplineId : (Guid?)null,
                    (mask & 2) != 0 ? fact.SpecialtyId : (Guid?)null,
                    (mask & 4) != 0 ? fact.StateId : (Guid?)null,
                    fact.Unit);

                if (!groups.TryGetValue(key, out var values))
                    groups[key] = values = [];
                values.Add(fact.Value);
            }
        }

        var cells = new List<RateCell>(groups.Count);
        foreach (var (key, values) in groups)
        {
            if (values.Count < minimumPostings) continue;

            values.Sort();
            cells.Add(new RateCell(
                key.Discipline, key.Specialty, key.State, key.Unit,
                values.Count,
                Percentile(values, 0.25),
                Percentile(values, 0.50),
                Percentile(values, 0.75)));
        }

        return cells;
    }

    /// <summary>
    /// Where a rate falls. Strictly below the 25th percentile is <see cref="RateBandConstants.Low"/>,
    /// strictly above the 75th is <see cref="RateBandConstants.High"/>; exactly on either boundary is
    /// <see cref="RateBandConstants.Typical"/>, so the answer for a boundary value never depends on
    /// rounding or on which way a comparison was written.
    /// </summary>
    public static RateBandConstants Band(decimal rate, decimal p25, decimal p75)
        => rate < p25 ? RateBandConstants.Low
            : rate > p75 ? RateBandConstants.High
            : RateBandConstants.Typical;
}
