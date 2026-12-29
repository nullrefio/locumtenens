namespace Nullref.LocumTenens.MockData;

public static partial class MockDataSeeder
{
    /// <summary>
    /// Seeded pay scaled by state (market data plan D5b). The base band has no state input, so before this the
    /// difference between two states' pay was sampling noise. Each seeded rate is multiplied by the state's BLS median
    /// hourly wage over the national one for the posting's occupation (<see cref="OccupationMap"/>), clamped to
    /// <see cref="WageFactor.Floor"/>-<see cref="WageFactor.Ceiling"/>, with the all-healthcare-practitioners ratio standing in where the
    /// state's own median is not published and 1 where the occupation is unmapped. Pure arithmetic on the embedded wage
    /// file: no random draw, so no reference id, URL or slug moves.
    /// </summary>
    private static readonly Lazy<Dictionary<(string State, string Soc), decimal?>> WageMedians = new(LoadWageMedians);

    private static Dictionary<(string State, string Soc), decimal?> LoadWageMedians()
    {
        var source = ReadMarketManifest().Single(x => x.Key == "bls-oews");
        var table = ReadMarketTable(source, _wageHeader);
        var medians = new Dictionary<(string, string), decimal?>();
        foreach (var record in table.Records)
            medians[(record.Required("StateAbbr", 2), record.Required("SocCode", OccupationWage.MaxLengthValues.SocCode))]
                = record.OptionalDecimal("HourlyMedian");
        return medians;
    }

    /// <summary>The factor applied to a seeded rate for an occupation in a state, and the occupation it was based on.</summary>
    internal static (decimal Factor, bool UsedFallback, string? Soc) SeededPayFactor(string stateAbbr, string? disciplineCode, string? specialtySlug)
    {
        var soc = OccupationMap.SocFor(disciplineCode, specialtySlug);
        if (soc is null) return (1m, true, null);

        var medians = WageMedians.Value;
        medians.TryGetValue((stateAbbr, soc), out var state);
        medians.TryGetValue(("US", soc), out var national);
        medians.TryGetValue((stateAbbr, OccupationMap.AllHealthcarePractitioners), out var fallbackState);
        medians.TryGetValue(("US", OccupationMap.AllHealthcarePractitioners), out var fallbackNational);

        var (factor, usedFallback) = WageFactor.Compute(state, national, fallbackState, fallbackNational);
        return (factor, usedFallback, soc);
    }

    /// <summary>A seeded rate and its band top, scaled and kept to the unit's rounding. The top never falls to or below the rate.</summary>
    internal static (decimal Value, decimal? ValueMax) ScaleSeededPay(
        CompUnitConstants unit, decimal value, decimal? valueMax, string stateAbbr, string? disciplineCode, string? specialtySlug)
    {
        var (factor, _, _) = SeededPayFactor(stateAbbr, disciplineCode, specialtySlug);
        var step = WageFactor.StepFor(unit.ToString());
        var scaled = WageFactor.Scale(value, factor, step);
        var scaledMax = valueMax is null ? (decimal?)null : Math.Max(WageFactor.Scale(valueMax.Value, factor, step), scaled + step);
        return (scaled, scaledMax);
    }
}
