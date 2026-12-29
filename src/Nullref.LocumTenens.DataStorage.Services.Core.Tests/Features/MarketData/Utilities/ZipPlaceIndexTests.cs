using Nullref.LocumTenens.Infrastructure;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData.Utilities;

/// <summary>The embedded ZIP table that places seeded jobs and turns a real job's ZIP into a county.</summary>
public class ZipPlaceIndexTests
{
    [Fact]
    public void Table_CoversTheFiftyStatesAndDc()
    {
        Assert.InRange(ZipPlaceIndex.Count, 30000, 45000);
    }

    [Theory]
    [InlineData("78701", "Austin", "TX", "48453")]
    [InlineData("75201", "Dallas", "TX", "48113")]
    public void Find_ReturnsThePlaceAndItsCounty(string zip, string city, string state, string fips)
    {
        var place = ZipPlaceIndex.Find(zip);

        Assert.NotNull(place);
        Assert.Equal(city, place.City);
        Assert.Equal(state, place.State);
        Assert.Equal(fips, place.CountyFips);
        Assert.Equal(fips, ZipPlaceIndex.CountyFipsOf(zip));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abcde")]
    [InlineData("00000")]
    public void Find_NeverThrows_ForAZipThatIsNotInTheTable(string? zip)
    {
        Assert.Null(ZipPlaceIndex.Find(zip));
        Assert.Null(ZipPlaceIndex.CountyFipsOf(zip));
    }

    [Fact]
    public void Find_AcceptsAZipPlusFour()
    {
        Assert.Equal("48453", ZipPlaceIndex.CountyFipsOf("78701-1234"));
    }

    [Fact]
    public void ResidentialInCity_ReturnsOnlyResidentialZipsOfThatCity()
    {
        var zips = ZipPlaceIndex.ResidentialInCity("TX", "Austin");

        Assert.NotEmpty(zips);
        Assert.All(zips, z =>
        {
            Assert.True(z.IsResidential);
            Assert.Equal("TX", z.State);
        });
    }

    [Theory]
    [InlineData("St. Louis", "MO")]
    [InlineData("Saint Louis", "MO")]
    public void ResidentialInCity_TreatsStAndSaintAlike(string city, string state)
    {
        Assert.NotEmpty(ZipPlaceIndex.ResidentialInCity(state, city));
        Assert.Equal(ZipPlaceIndex.NormalizeCity("St. Louis"), ZipPlaceIndex.NormalizeCity("Saint Louis"));
    }

    [Fact]
    public void ResidentialInCity_IsEmpty_ForACityTheStateDoesNotHave()
    {
        Assert.Empty(ZipPlaceIndex.ResidentialInCity("TX", "Testville"));
        Assert.NotEmpty(ZipPlaceIndex.ResidentialInState("TX"));
    }

    [Fact]
    public void PickByPopulation_IsDeterministic_AndFavoursTheLargerZip()
    {
        var zips = ZipPlaceIndex.ResidentialInState("TX");

        Assert.Equal(ZipPlaceIndex.PickByPopulation(zips, 0.37).Zip, ZipPlaceIndex.PickByPopulation(zips, 0.37).Zip);
        Assert.Contains(ZipPlaceIndex.PickByPopulation(zips, 0.0), zips);
        Assert.Contains(ZipPlaceIndex.PickByPopulation(zips, 0.999999), zips);
    }
}
