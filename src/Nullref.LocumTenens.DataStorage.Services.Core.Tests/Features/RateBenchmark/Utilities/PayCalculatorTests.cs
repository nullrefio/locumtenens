using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.RateBenchmark.Utilities;

public class PayCalculatorTests
{
    [Fact]
    public void Calculate_KeepsStipendsOutOfTheTaxableFigure()
    {
        var result = PayCalculator.Calculate(
            weeklyTaxable: 1200m, weeklyHousingStipend: 1000m, weeklyMealsStipend: 400m, hoursPerWeek: 36m, weeks: 13);

        Assert.Equal(1200m, result.WeeklyTaxable);
        Assert.Equal(1400m, result.WeeklyStipends);
        Assert.Equal(2600m, result.WeeklyGross);
    }

    [Fact]
    public void Calculate_TheContractTotalIsTheWeeklyGrossTimesTheWeeks()
    {
        var result = PayCalculator.Calculate(1200m, 1000m, 400m, 36m, 13);

        Assert.Equal(33_800m, result.ContractTotal);
    }

    [Fact]
    public void Calculate_TheBlendedRateIsEverythingPaidOverTheHoursWorked()
    {
        var result = PayCalculator.Calculate(1200m, 1000m, 400m, 40m, 13);

        Assert.Equal(65m, result.BlendedHourly);
    }

    [Fact]
    public void Calculate_WithNoStipends_TheBlendedRateIsTheTaxableHourlyRate()
    {
        var result = PayCalculator.Calculate(1440m, 0m, 0m, 36m, 8);

        Assert.Equal(40m, result.BlendedHourly);
        Assert.Equal(0m, result.WeeklyStipends);
    }
}
