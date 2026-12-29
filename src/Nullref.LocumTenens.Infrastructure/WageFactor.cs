namespace Nullref.LocumTenens.Infrastructure;

/// <summary>
/// The state wage factor the demo seeder applies to seeded pay, and the figure the pay pages quote when they explain why
/// pay differs between states (market data plan D5b). Pure arithmetic, shared by the seeder and the service.
/// </summary>
public static class WageFactor
{
    /// <summary>The factor never moves a seeded rate by more than this: a state's ratio is real, a 40% swing in a demo band is not.</summary>
    public const decimal Floor = 0.85m;

    public const decimal Ceiling = 1.20m;

    /// <summary>
    /// The state's median hourly wage over the national one for an occupation. When the state's median is not published
    /// (suppressed or top-coded) the ratio for all healthcare practitioners (29-0000) stands in; when that is missing too,
    /// or the national median is, the factor is 1. The result is clamped to <see cref="Floor"/> to <see cref="Ceiling"/>.
    /// </summary>
    /// <returns>The factor and whether the fallback ratio was used.</returns>
    public static (decimal Factor, bool UsedFallback) Compute(
        decimal? stateMedian, decimal? nationalMedian, decimal? fallbackStateMedian, decimal? fallbackNationalMedian)
    {
        if (Ratio(stateMedian, nationalMedian) is { } own)
            return (Clamp(own), false);

        if (Ratio(fallbackStateMedian, fallbackNationalMedian) is { } fallback)
            return (Clamp(fallback), true);

        return (1m, true);
    }

    public static decimal Clamp(decimal factor) => Math.Min(Ceiling, Math.Max(Floor, factor));

    private static decimal? Ratio(decimal? state, decimal? national)
        => state is > 0 && national is > 0 ? state / national : null;

    /// <summary>
    /// A seeded rate times the factor, kept to the unit's own rounding: $1 an hour, $50 a day, $100 a week, $5,000 a year.
    /// Those are the steps the seeder draws in, so a scaled rate still looks like one a recruiter would type.
    /// </summary>
    public static decimal Scale(decimal value, decimal factor, int step)
        => Math.Max(step, Math.Round(value * factor / step, MidpointRounding.AwayFromZero) * step);

    /// <summary>The rounding step for a pay unit's name (<c>Hour</c>, <c>Day</c>, <c>Week</c>, <c>Year</c>).</summary>
    public static int StepFor(string unit) => unit switch
    {
        "Hour" => 1,
        "Day" => 50,
        "Week" => 100,
        _ => 5000,
    };
}
