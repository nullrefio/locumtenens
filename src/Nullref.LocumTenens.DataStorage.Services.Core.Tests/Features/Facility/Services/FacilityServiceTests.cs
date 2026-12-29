using Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.Facility.Services;

/// <summary>
/// The facility profile — public by id and slug, editable only by its own users.
/// </summary>
public class FacilityServiceTests : TestBase
{
    private readonly FacilityService _sut;

    public FacilityServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<FacilityService>();
    }

    [Fact]
    public async Task GetFacility_IsReadableAnonymously()
    {
        SignOut();
        var facility = context.Facility.AsNoTracking().First();

        var result = await _sut.Get(facility.Id);

        Assert.Equal(facility.Name, result.Name);
    }

    [Fact]
    public async Task GetFacilityBySlug_ResolvesTheSameFacility()
    {
        var facility = context.Facility.AsNoTracking().First();

        var byId = await _sut.Get(facility.Id);
        var bySlug = await _sut.GetBySlug(facility.Slug);

        Assert.Equal(byId.FacilityId, bySlug.FacilityId);
    }

    [Fact]
    public async Task GetFacilityBySlug_ThrowsForAnUnknownSlug()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetBySlug("no-such-facility"));
    }

    [Fact]
    public async Task GetOwn_IsRefusedForANonFacilityCaller()
    {
        SignInAs(context.Clinician.AsNoTracking().First().Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetOwn());
    }

    [Fact]
    public async Task GetOwn_ReturnsTheCallersFacility()
    {
        var user = FacilityUser;
        SignInAs(user.Id);

        var result = await _sut.GetOwn();

        Assert.Equal(user.FacilityId, result.FacilityId);
    }

    /// <summary>
    /// The slug is a public URL that search engines and saved links already point at. A facility
    /// correcting a typo in its name should not 404 every inbound link it has, so the rename does
    /// not rewrite the slug.
    /// </summary>
    [Fact]
    public async Task UpdateOwn_DoesNotRewriteTheSlugOnRename()
    {
        var user = FacilityUser;
        SignInAs(user.Id);
        var before = context.Facility.AsNoTracking().Single(x => x.Id == user.FacilityId);

        await _sut.UpdateOwn(new UpdateFacilityModel
        {
            Name = "Renamed Regional Medical Center",
            City = before.City,
            StateId = before.StateId,
        });
        context.ChangeTracker.Clear();

        var after = context.Facility.AsNoTracking().Single(x => x.Id == user.FacilityId);
        Assert.Equal("Renamed Regional Medical Center", after.Name);
        Assert.Equal(before.Slug, after.Slug);
    }

    [Fact]
    public async Task UpdateOwn_IsRefusedForANonFacilityCaller()
    {
        SignInAs(context.Clinician.AsNoTracking().First().Id);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.UpdateOwn(new UpdateFacilityModel { Name = "Nope" }));
    }
}
