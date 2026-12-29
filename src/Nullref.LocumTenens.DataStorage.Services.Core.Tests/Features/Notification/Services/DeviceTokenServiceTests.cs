using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.Notification.Services;

/// <summary>
/// Push-registration bookkeeping — the recipients <c>INotificationService</c> resolves.
/// </summary>
/// <remarks>
/// A token belongs to exactly one account at a time (a shared tablet re-registered by the next
/// person moves to them), unregistering deactivates rather than deletes, and an account keeps at
/// most twelve live devices.
/// </remarks>
public class DeviceTokenServiceTests : TestBase
{
    private readonly DeviceTokenService _sut;

    public DeviceTokenServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<DeviceTokenService>();
    }

    [Fact]
    public async Task RegisterDevice_ForAClinician_StoresAnActiveDevice()
    {
        SignInAs(Clinician.Id);

        var result = await _sut.RegisterDevice(NewDevice("token-abc"));
        context.ChangeTracker.Clear();

        Assert.True(result.IsActive);
        var stored = context.DeviceToken.AsNoTracking().Single();
        Assert.Equal(Clinician.Id, stored.ClinicianId);
        Assert.Null(stored.FacilityUserId);
    }

    [Fact]
    public async Task RegisterDevice_ForAFacilityUser_StoresItAgainstTheSeat()
    {
        SignInAs(FacilityUser.Id);

        await _sut.RegisterDevice(NewDevice("token-abc"));
        context.ChangeTracker.Clear();

        var stored = context.DeviceToken.AsNoTracking().Single();
        Assert.Equal(FacilityUser.Id, stored.FacilityUserId);
        Assert.Null(stored.ClinicianId);
    }

    [Fact]
    public async Task RegisterDevice_AnAnonymousCaller_IsUnauthorized()
    {
        SignOut();

        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.RegisterDevice(NewDevice("token-abc")));
    }

    /// <summary>Registering the same token twice updates the row rather than duplicating it.</summary>
    [Fact]
    public async Task RegisterDevice_TheSameTokenTwice_KeepsOneRow()
    {
        SignInAs(Clinician.Id);

        await _sut.RegisterDevice(NewDevice("token-abc", "Old name"));
        await _sut.RegisterDevice(NewDevice("token-abc", "New name"));
        context.ChangeTracker.Clear();

        var stored = context.DeviceToken.AsNoTracking().Single();
        Assert.Equal("New name", stored.DeviceName);
    }

    /// <summary>
    /// A token identifies a device, not a person. When somebody else signs in on the same device
    /// the registration moves to them, so the previous account stops receiving its pushes there.
    /// </summary>
    [Fact]
    public async Task RegisterDevice_ATokenRegisteredByAnotherAccount_MovesToTheNewCaller()
    {
        SignInAs(Clinician.Id);
        await _sut.RegisterDevice(NewDevice("shared-tablet"));

        SignInAs(FacilityUser.Id);
        await _sut.RegisterDevice(NewDevice("shared-tablet"));
        context.ChangeTracker.Clear();

        var stored = context.DeviceToken.AsNoTracking().Single();
        Assert.Equal(FacilityUser.Id, stored.FacilityUserId);
        Assert.Null(stored.ClinicianId);
    }

    [Fact]
    public async Task RegisterDevice_KeepsAtMostTwelveLiveDevices_DroppingTheOldest()
    {
        SignInAs(Clinician.Id);
        for (var i = 0; i < 13; i++)
        {
            await _sut.RegisterDevice(NewDevice($"token-{i:00}"));
            await Task.Delay(2);
        }
        context.ChangeTracker.Clear();

        var devices = context.DeviceToken.AsNoTracking().Where(x => x.ClinicianId == Clinician.Id).ToList();
        Assert.Equal(13, devices.Count);
        Assert.Equal(12, devices.Count(x => x.IsActive));
        Assert.False(devices.Single(x => x.Token == "token-00").IsActive);
    }

    [Fact]
    public async Task GetDevices_ListsOnlyTheCallersDevices()
    {
        SignInAs(Clinician.Id);
        await _sut.RegisterDevice(NewDevice("mine"));
        SignInAs(FacilityUser.Id);
        await _sut.RegisterDevice(NewDevice("theirs"));

        SignInAs(Clinician.Id);
        var result = await _sut.GetDevices();

        Assert.Single(result.Items);
    }

    /// <summary>Deactivated rather than deleted: the transport may hand the same token back later.</summary>
    [Fact]
    public async Task UnregisterDevice_DeactivatesTheRow()
    {
        SignInAs(Clinician.Id);
        await _sut.RegisterDevice(NewDevice("token-abc"));

        await _sut.UnregisterDevice("  token-abc  ");
        context.ChangeTracker.Clear();

        Assert.False(context.DeviceToken.AsNoTracking().Single().IsActive);
    }

    [Fact]
    public async Task UnregisterDevice_RefusesSomebodyElsesToken_AndAnUnknownOne()
    {
        SignInAs(Clinician.Id);
        await _sut.RegisterDevice(NewDevice("token-abc"));

        SignInAs(AddClinician().Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.UnregisterDevice("token-abc"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.UnregisterDevice("no-such-token"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.UnregisterDevice("   "));
    }

    private static RegisterDeviceTokenModel NewDevice(string token, string? name = null) => new()
    {
        Token = token,
        Platform = DevicePlatformConstants.Web,
        DeviceName = name ?? "Chrome on a laptop",
    };
}
