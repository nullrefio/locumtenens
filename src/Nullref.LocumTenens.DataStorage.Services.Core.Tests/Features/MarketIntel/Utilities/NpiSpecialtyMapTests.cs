using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketIntel.Utilities;

public class NpiSpecialtyMapTests : TestBase
{
    public NpiSpecialtyMapTests(ITestOutputHelper outputHelper) : base(outputHelper) { }

    /// <summary>A typo in the map would silently drop a specialty from the feature; this catches it.</summary>
    [Fact]
    public void EverySpecialtyInTheMap_IsARealSpecialtyInTheCatalog()
    {
        var slugs = context.Specialty.Select(x => x.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = NpiSpecialtyMap.All.Keys.Where(k => !slugs.Contains(k)).ToList();

        Assert.True(missing.Count == 0, "Not in the specialty catalog: " + string.Join(", ", missing));
    }

    [Fact]
    public void RegistrySlugFor_ReturnsNull_ForAnUnmappedOrMissingSpecialty()
    {
        Assert.Null(NpiSpecialtyMap.RegistrySlugFor("nursing-informatics"));
        Assert.Null(NpiSpecialtyMap.RegistrySlugFor(null));
        Assert.Equal("anesthesiology", NpiSpecialtyMap.RegistrySlugFor(" Anesthesiology "));
    }

    /// <summary>Pairings that look right by name but measure the wrong thing; they were rejected in review on 2026-11-01.</summary>
    [Theory]
    [InlineData("general-dentistry")]   // the registry group is pediatric dentistry
    [InlineData("obstetrics")]          // the registry group is all of OB/GYN
    [InlineData("gynecology")]          // likewise
    [InlineData("immunology")]          // the registry group is allergy and immunology
    [InlineData("nutrition")]           // the registry group is nutrition education, not dietetics
    [InlineData("hand-surgery")]        // three registry specialties fit
    [InlineData("spine-surgery")]       // orthopaedic and neurosurgical spine are separate
    public void ARejectedOrHeldPairing_IsNotMapped(string specialtySlug)
        => Assert.Null(NpiSpecialtyMap.RegistrySlugFor(specialtySlug));

    [Theory]
    [InlineData("vascular-surgery", "surgery-vascular-surgery")]
    [InlineData("anatomic-pathology", "pathology-anatomic-pathology")]
    [InlineData("hematology", "internal-medicine-hematology")]
    [InlineData("pediatric-cardiology", "pediatrics-pediatric-cardiology")]
    public void AReviewedPairing_ResolvesToItsRegistrySlug(string specialtySlug, string registrySlug)
        => Assert.Equal(registrySlug, NpiSpecialtyMap.RegistrySlugFor(specialtySlug));

    [Fact]
    public void EveryRegistrySlug_IsALowercaseSlug()
    {
        var bad = NpiSpecialtyMap.All.Values.Where(v => v.Length == 0 || v != v.ToLowerInvariant() || v.Contains(' ')).ToList();

        Assert.True(bad.Count == 0, "Not a registry slug: " + string.Join(", ", bad));
    }
}
