using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData.Utilities;

/// <summary>
/// The coverage test market data plan D8 asks for: what the map names and what the embedded files hold
/// must agree, and everything the map points at on this board must exist. Unmapped means no panel, never a guess.
/// </summary>
public class MarketProfessionMapTests : MarketDataTestBase
{
    public MarketProfessionMapTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
    }

    [Fact]
    public void Keys_AreUniqueSlugs()
    {
        var keys = MarketProfessionMap.All.Select(x => x.Key).ToList();

        Assert.Equal(keys.Count, keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(keys, k => Assert.Matches("^[a-z]+(-[a-z]+)*$", k));
    }

    [Fact]
    public void EveryMappedProfession_HasProjectionsAndAWageInTheLoadedData()
    {
        var projected = context.WorkforceProjection.Select(x => x.Profession).Distinct().ToHashSet();
        var wageCodes = context.OccupationWage.Select(x => x.SocCode).Distinct().ToHashSet();

        foreach (var profession in MarketProfessionMap.All)
        {
            Assert.True(projected.Contains(profession.HrsaProfession), $"{profession.Key}: no HRSA rows for '{profession.HrsaProfession}'.");
            Assert.True(wageCodes.Contains(profession.SocCode), $"{profession.Key}: no BLS rows for {profession.SocCode}.");
        }
    }

    [Fact]
    public void EveryProfessionInTheLoadedData_IsInTheMap()
    {
        // The build script decides what gets embedded; a profession it writes that the map does not know is a gap in the map.
        var mappedHrsa = MarketProfessionMap.All.Select(x => x.HrsaProfession).ToHashSet();
        // The wage file also carries every occupation the pay pages and the seeder map to (OccupationMap) and the all-practitioners fallback.
        var mappedSoc = MarketProfessionMap.All.Select(x => x.SocCode).Concat(Nullref.LocumTenens.Infrastructure.OccupationMap.AllSocCodes)
            .Append(Nullref.LocumTenens.Infrastructure.OccupationMap.AllHealthcarePractitioners).ToHashSet();

        Assert.Empty(context.WorkforceProjection.Select(x => x.Profession).Distinct().ToList().Where(x => !mappedHrsa.Contains(x)));
        Assert.Empty(context.OccupationWage.Select(x => x.SocCode).Distinct().ToList().Where(x => !mappedSoc.Contains(x)));
    }

    [Fact]
    public void EveryCredentialAndSpecialtyTheMapCounts_ExistsInTheTaxonomy()
    {
        var disciplines = context.Discipline.Select(x => x.Code).ToHashSet();
        var specialties = context.Specialty.Select(x => x.Slug).ToHashSet();

        foreach (var profession in MarketProfessionMap.All)
        {
            Assert.NotEmpty(profession.DisciplineCodes);
            Assert.All(profession.DisciplineCodes, c => Assert.True(disciplines.Contains(c), $"{profession.Key}: no credential '{c}'."));
            Assert.All(profession.SpecialtySlugs, s => Assert.True(specialties.Contains(s), $"{profession.Key}: no specialty '{s}'."));
        }
    }

    [Fact]
    public void Find_IsCaseInsensitive_AndNullForAnUnknownKey()
    {
        Assert.Equal("nurse-practitioners", MarketProfessionMap.Find(" Nurse-Practitioners ")!.Key);
        Assert.Null(MarketProfessionMap.Find("astrology"));
        Assert.Null(MarketProfessionMap.Find(null));
    }
}
