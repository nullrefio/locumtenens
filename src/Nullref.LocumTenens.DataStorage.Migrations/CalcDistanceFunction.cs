using Npgsql;

namespace Nullref.LocumTenens.DataStorage.Migrations;

/// <summary>
/// Creates (or replaces) the <c>public.calc_distance</c> SQL function that
/// <c>DataContext.CalcDistance</c> maps to for the job search's mile-radius facet. Mirrors
/// <c>public.calc_distance</c> from
/// <c>C:\code\Nullref.GeoLocation\src\Nullref.Geolocation.DataStorage.Migrations\CalcDistanceFunction.cs</c>
/// verbatim, so the same distance calculation the GeoLocation service uses for its own "ZIPs in a
/// radius" endpoint runs here too and the two can never disagree about what "within 50 miles"
/// means.
/// </summary>
/// <remarks>
/// Kept out of the EF migration itself because <c>dotnet ef migrations add</c> only scaffolds
/// table and column changes from the model — it has no way to know about hand-written SQL, and a
/// migration edited to carry some would be overwritten the next time one is generated. Idempotent,
/// so the migration runner calls it on every deploy.
/// </remarks>
public static class CalcDistanceFunction
{
    private const string Sql = """
        CREATE OR REPLACE FUNCTION public.calc_distance(
            lat1 double precision,
            lon1 double precision,
            lat2 double precision,
            lon2 double precision
        )
        RETURNS double precision
        LANGUAGE sql
        IMMUTABLE
        PARALLEL SAFE
        AS $$
            -- Haversine great-circle distance, in miles (earth radius = 3959 mi).
            -- The LEAST/GREATEST clamp guards against acos() domain errors from floating-point
            -- rounding when two points are (nearly) identical.
            SELECT 3959 * acos(
                LEAST(1.0, GREATEST(-1.0,
                    cos(radians(lat1)) * cos(radians(lat2)) * cos(radians(lon2) - radians(lon1)) +
                    sin(radians(lat1)) * sin(radians(lat2))
                ))
            )
        $$;
        """;

    public static async Task EnsureAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(Sql, connection);
        await command.ExecuteNonQueryAsync();
        Console.WriteLine("public.calc_distance function is up to date.");
    }
}
