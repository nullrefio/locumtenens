using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.NpiCheck.Utilities;

public class NpiCheckRulesTests
{
    private static readonly DateTime Now = new(2026, 10, 31, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("1234567890", true)]
    [InlineData("123456789", false)]
    [InlineData("12345678901", false)]
    [InlineData("12345abcde", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsWellFormed_RequiresExactlyTenDigits(string? npi, bool expected)
        => Assert.Equal(expected, NpiCheckRules.IsWellFormed(npi));

    [Fact]
    public void IsInCooldown_IsTrueOnlyInsideTheWindow()
    {
        Assert.True(NpiCheckRules.IsInCooldown(Now.AddSeconds(-30), Now));
        Assert.False(NpiCheckRules.IsInCooldown(Now.AddMinutes(-2), Now));
        Assert.False(NpiCheckRules.IsInCooldown(null, Now));
    }

    [Fact]
    public void IsDueForRecheck_NeverForNotChecked_AndAfterThirtyDaysOtherwise()
    {
        Assert.False(NpiCheckRules.IsDueForRecheck(NpiCheckStatusConstants.NotChecked, null, Now));
        Assert.False(NpiCheckRules.IsDueForRecheck(NpiCheckStatusConstants.Matched, Now.AddDays(-29), Now));
        Assert.True(NpiCheckRules.IsDueForRecheck(NpiCheckStatusConstants.Matched, Now.AddDays(-30), Now));
        Assert.True(NpiCheckRules.IsDueForRecheck(NpiCheckStatusConstants.NotMatched, Now.AddDays(-60), Now));
    }

    [Fact]
    public void ResetIfIdentityChanged_ClearsTheResult_WhenTheNpiOrNameChanges()
    {
        var entity = new DbEntity.Clinician
        {
            FirstName = "A", LastName = "Smith", NpiNumber = "1234567890",
            NpiCheckStatus = NpiCheckStatusConstants.Matched, NpiCheckedAt = Now, NpiRegistryState = "OH",
        };

        entity.LastName = "Jones";
        NpiCheckRules.ResetIfIdentityChanged(entity, "1234567890", "Smith");

        Assert.Equal(NpiCheckStatusConstants.NotChecked, entity.NpiCheckStatus);
        Assert.Null(entity.NpiCheckedAt);
        Assert.Null(entity.NpiRegistryState);
    }

    [Fact]
    public void ResetIfIdentityChanged_KeepsTheResult_ForACasingOrWhitespaceFix()
    {
        var entity = new DbEntity.Clinician
        {
            FirstName = "A", LastName = "SMITH ", NpiNumber = " 1234567890",
            NpiCheckStatus = NpiCheckStatusConstants.Matched, NpiCheckedAt = Now,
        };

        NpiCheckRules.ResetIfIdentityChanged(entity, "1234567890", "Smith");

        Assert.Equal(NpiCheckStatusConstants.Matched, entity.NpiCheckStatus);
        Assert.Equal(Now, entity.NpiCheckedAt);
    }
}
