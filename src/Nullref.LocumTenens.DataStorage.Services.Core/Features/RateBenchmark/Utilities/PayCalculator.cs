namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Utilities;

/// <summary>The figures the pay calculator works out. Gross amounts only; there is no tax estimate.</summary>
public sealed record PayCalculation(
    decimal WeeklyTaxable,
    decimal WeeklyStipends,
    decimal WeeklyGross,
    decimal ContractTotal,
    decimal BlendedHourly);

/// <summary>
/// The weekly pay arithmetic, pure. Stipends are kept apart from taxable pay all the way through:
/// the taxable figure never includes them, and a GSA reference is never an input here at all, so
/// it cannot be added to a posting's pay by accident.
/// </summary>
public static class PayCalculator
{
    public static PayCalculation Calculate(
        decimal weeklyTaxable,
        decimal weeklyHousingStipend,
        decimal weeklyMealsStipend,
        decimal hoursPerWeek,
        int weeks)
    {
        var stipends = weeklyHousingStipend + weeklyMealsStipend;
        var gross = weeklyTaxable + stipends;

        return new PayCalculation(
            Money(weeklyTaxable),
            Money(stipends),
            Money(gross),
            Money(gross * weeks),
            // The "blended rate" recruiters quote: everything paid in a week over the hours worked.
            hoursPerWeek > 0 ? Money(gross / hoursPerWeek) : 0m);
    }

    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
