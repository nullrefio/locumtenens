namespace Nullref.LocumTenens.Infrastructure;

/// <summary>
/// How many hours a pay unit stands for, in one place. The demo seeder derives its daily rates from an hourly one with
/// <see cref="HoursPerDay"/>, and the pay-context read puts an advertised daily rate back on an hourly axis with the same
/// number, so a seeded day converts back to the hour it was drawn from. (A locum shift runs longer than eight hours.)
/// </summary>
public static class PayHours
{
    public const int HoursPerDay = 9;

    public const int HoursPerWeek = 40;

    public const int HoursPerYear = 2080;
}
