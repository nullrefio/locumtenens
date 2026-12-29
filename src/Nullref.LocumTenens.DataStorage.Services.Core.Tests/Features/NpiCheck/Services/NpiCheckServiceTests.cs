using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiData.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.NpiCheck.Services;

public class NpiCheckServiceTests : TestBase
{
    private readonly FakeNpiDataGateway _gateway = new();
    private readonly NpiCheckService _sut;

    public NpiCheckServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<NpiCheckService>(_gateway);
        SignInAs(Clinician.Id);
    }

    private async Task GiveNpi(string? npi)
    {
        var row = await context.Clinician.SingleAsync(x => x.Id == Clinician.Id);
        row.NpiNumber = npi;
        row.NpiCheckStatus = NpiCheckStatusConstants.NotChecked;
        row.NpiCheckedAt = null;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
    }

    private Task<DbEntity.Clinician> Reload() => context.Clinician.AsNoTracking().SingleAsync(x => x.Id == Clinician.Id);

    [Fact]
    public async Task Check_WithNoNpi_DoesNotCallTheRegistry()
    {
        await GiveNpi(null);

        var result = await _sut.Check();

        Assert.Equal(NpiCheckStatusConstants.NotChecked, result.Status);
        Assert.Empty(_gateway.Verified);
    }

    [Fact]
    public async Task Check_WhenTheRegistryMatches_StoresMatched_AndReturnsTheExclusionFlagWithoutStoringIt()
    {
        await GiveNpi("1234567890");
        _gateway.Outcome = new NpiVerifyOutcome(true, true, true);

        var result = await _sut.Check();

        Assert.Equal(NpiCheckStatusConstants.Matched, result.Status);
        Assert.True(result.IsExcluded);
        var row = await Reload();
        Assert.Equal(NpiCheckStatusConstants.Matched, row.NpiCheckStatus);
        Assert.NotNull(row.NpiCheckedAt);
        var again = await _sut.GetStatus();
        Assert.Null(again.IsExcluded);
    }

    [Fact]
    public async Task Check_WhenMatched_KeepsOnlyTheRegistryStateAndSpecialty()
    {
        await GiveNpi("1234567890");

        var result = await _sut.Check();

        Assert.Equal("OH", result.RegistryState);
        Assert.Equal("Anesthesiology", result.RegistrySpecialty);
        Assert.Equal("OH", (await Reload()).NpiRegistryState);
    }

    [Fact]
    public async Task Check_WhenMatched_AndTheProviderLookupFails_StillRecordsTheMatch()
    {
        await GiveNpi("1234567890");
        _gateway.Summary = null;

        var result = await _sut.Check();

        Assert.Equal(NpiCheckStatusConstants.Matched, result.Status);
        Assert.Null(result.RegistryState);
    }

    [Fact]
    public async Task Check_WhenTheRegistrySaysNo_StoresNotMatched()
    {
        await GiveNpi("1234567890");
        _gateway.Outcome = new NpiVerifyOutcome(true, false, false);

        var result = await _sut.Check();

        Assert.Equal(NpiCheckStatusConstants.NotMatched, result.Status);
        Assert.Equal(NpiCheckStatusConstants.NotMatched, (await Reload()).NpiCheckStatus);
    }

    /// <summary>The headline rule: not being able to ask is never recorded as a "no".</summary>
    [Fact]
    public async Task Check_WhenTheRegistryIsUnreachable_ChangesNothing_AndSaysSo()
    {
        await GiveNpi("1234567890");
        _gateway.Outcome = NpiVerifyOutcome.Unreachable;

        var result = await _sut.Check();

        Assert.False(result.RegistryReachable);
        Assert.Equal(NpiCheckStatusConstants.NotChecked, result.Status);
        var row = await Reload();
        Assert.Equal(NpiCheckStatusConstants.NotChecked, row.NpiCheckStatus);
        Assert.Null(row.NpiCheckedAt);
    }

    [Fact]
    public async Task Check_WithAMalformedNpi_IsNotMatched_WithoutANetworkCall()
    {
        await GiveNpi("12345");

        var result = await _sut.Check();

        Assert.Equal(NpiCheckStatusConstants.NotMatched, result.Status);
        Assert.Empty(_gateway.Verified);
    }

    [Fact]
    public async Task Check_TwiceInsideTheCooldown_CallsTheRegistryOnce()
    {
        await GiveNpi("1234567890");

        await _sut.Check();
        var second = await _sut.Check();

        Assert.Single(_gateway.Verified);
        Assert.Equal(NpiCheckStatusConstants.Matched, second.Status);
    }

    [Fact]
    public async Task RecheckDue_ChecksOnlyStaleResults_AndStopsWhenTheRegistryIsDown()
    {
        await GiveNpi("1234567890");
        var row = await context.Clinician.SingleAsync(x => x.Id == Clinician.Id);
        row.NpiCheckStatus = NpiCheckStatusConstants.Matched;
        row.NpiCheckedAt = DateTime.UtcNow.AddDays(-45);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        _gateway.Outcome = NpiVerifyOutcome.Unreachable;
        Assert.Equal(0, await _sut.RecheckDue(10));
        Assert.Equal(NpiCheckStatusConstants.Matched, (await Reload()).NpiCheckStatus);

        _gateway.Outcome = new NpiVerifyOutcome(true, false, false);
        Assert.Equal(1, await _sut.RecheckDue(10));
        Assert.Equal(NpiCheckStatusConstants.NotMatched, (await Reload()).NpiCheckStatus);
    }

    [Fact]
    public async Task UpdateProfile_ChangingTheNpi_ResetsTheStoredResult()
    {
        await GiveNpi("1234567890");
        await _sut.Check();
        Assert.Equal(NpiCheckStatusConstants.Matched, (await Reload()).NpiCheckStatus);

        var row = await context.Clinician.SingleAsync(x => x.Id == Clinician.Id);
        var previous = row.NpiNumber;
        row.NpiNumber = "0987654321";
        Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Utilities.NpiCheckRules
            .ResetIfIdentityChanged(row, previous, row.LastName);
        await context.SaveChangesAsync();

        Assert.Equal(NpiCheckStatusConstants.NotChecked, (await Reload()).NpiCheckStatus);
    }
}
