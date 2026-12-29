namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Utilities;

/// <summary>
/// The real great-circle distance behind the mile-radius facet.
/// </summary>
/// <remarks>
/// <c>JobService</c> pushes the exact haversine into SQL through <see cref="DataContext.CalcDistance"/>
/// — the same calculation <c>C:\code\Nullref.GeoLocation</c> uses for its own radius search — so
/// the database query is already exact and <see cref="IsWithin"/> below is a belt-and-suspenders
/// re-check on the page that comes back, not a substitute filter. It has no fallback path for a
/// database that cannot run <c>calc_distance</c>: a radius search is not something a unit test
/// exercises, so there is nothing here to keep working for one.
/// </remarks>
public static class GeoDistance
{
    private const double EarthRadiusMiles = 3958.7613d;

    /// <summary>Great-circle distance in statute miles.</summary>
    public static double Miles(double fromLatitude, double fromLongitude, double toLatitude, double toLongitude)
    {
        var latitudeDelta = ToRadians(toLatitude - fromLatitude);
        var longitudeDelta = ToRadians(toLongitude - fromLongitude);

        var a = (Math.Sin(latitudeDelta / 2d) * Math.Sin(latitudeDelta / 2d))
            + (Math.Cos(ToRadians(fromLatitude)) * Math.Cos(ToRadians(toLatitude))
                * Math.Sin(longitudeDelta / 2d) * Math.Sin(longitudeDelta / 2d));

        return EarthRadiusMiles * 2d * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1d - a));
    }

    /// <summary>
    /// True when the point is inside the radius. A row with no coordinates is outside every radius
    /// — a posting that never says where it is cannot claim to be near anything.
    /// </summary>
    public static bool IsWithin(double? latitude, double? longitude, double centerLatitude, double centerLongitude, double radiusMiles)
        => latitude is not null
            && longitude is not null
            && Miles(centerLatitude, centerLongitude, latitude.Value, longitude.Value) <= radiusMiles;

    private static double ToRadians(double degrees) => degrees * Math.PI / 180d;
}
