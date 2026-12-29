using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.Job.Utilities;

/// <summary>
/// The in-process great-circle distance used for the radius filter. It has to agree with
/// <c>public.calc_distance</c> in PostgreSQL to within rounding, or "within 50 miles" means two
/// different things depending on where the query ran.
/// </summary>
public class GeoDistanceTests
{
    [Fact]
    public void Miles_FromAPointToItself_IsZero()
    {
        Assert.Equal(0d, GeoDistance.Miles(40.7128, -74.0060, 40.7128, -74.0060), precision: 6);
    }

    /// <summary>New York to Los Angeles is about 2,445 great-circle miles.</summary>
    [Fact]
    public void Miles_NewYorkToLosAngeles_IsAbout2445()
    {
        var miles = GeoDistance.Miles(40.7128, -74.0060, 34.0522, -118.2437);

        Assert.InRange(miles, 2435, 2455);
    }

    /// <summary>One degree of latitude is about 69 miles anywhere on the globe.</summary>
    [Fact]
    public void Miles_OneDegreeOfLatitude_IsAbout69()
    {
        Assert.InRange(GeoDistance.Miles(10, 20, 11, 20), 68.5, 69.5);
    }

    [Fact]
    public void Miles_IsSymmetric()
    {
        var there = GeoDistance.Miles(33.749, -84.388, 41.878, -87.630);
        var back = GeoDistance.Miles(41.878, -87.630, 33.749, -84.388);

        Assert.Equal(there, back, precision: 9);
    }

    [Fact]
    public void IsWithin_IncludesTheBoundary_AndExcludesBeyondIt()
    {
        var oneDegree = GeoDistance.Miles(10, 20, 11, 20);

        Assert.True(GeoDistance.IsWithin(11, 20, 10, 20, oneDegree));
        Assert.False(GeoDistance.IsWithin(11, 20, 10, 20, oneDegree - 0.01));
    }

    /// <summary>A posting with no pin drops out of every radius search rather than matching all of them.</summary>
    [Theory]
    [InlineData(null, -84.0)]
    [InlineData(33.0, null)]
    [InlineData(null, null)]
    public void IsWithin_AnUngeocodedPosting_IsNeverWithin(double? latitude, double? longitude)
    {
        Assert.False(GeoDistance.IsWithin(latitude, longitude, 33.0, -84.0, 10_000));
    }
}
