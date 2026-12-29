using System.IO.Compression;
using System.Text;

namespace Nullref.LocumTenens.Infrastructure;

/// <summary>One real US ZIP code: where it is, how many people live there and which county it is in.</summary>
/// <param name="Zip">Five digits, leading zeros kept.</param>
/// <param name="City">GeoNames' place name.</param>
/// <param name="UspsCity">The USPS preferred city when it differs from <paramref name="City"/>, else null.</param>
/// <param name="State">Two-letter abbreviation (the 50 states and DC).</param>
/// <param name="Population">The ZIP's population, or null when the source has none (a PO box or a campus).</param>
/// <param name="IsResidential">False for a ZIP with no residents of its own (a PO box, a business or an institution).</param>
/// <param name="CountyFips">Five-digit state-and-county FIPS code (HUD USER's crosswalk, the county with the most addresses).</param>
public sealed record ZipPlace(
    string Zip,
    string City,
    string? UspsCity,
    string State,
    double Latitude,
    double Longitude,
    int? Population,
    bool IsResidential,
    string CountyFips);

/// <summary>
/// Every ZIP in the 50 states and DC with its place, centroid, population and county, from an embedded resource
/// the build script (<c>tools/market-data/build.py</c>) writes from GeoNames postal codes and the HUD USER ZIP-county
/// crosswalk (GeoNames data is CC BY 4.0; the attribution is on the market page's sources list).
/// </summary>
/// <remarks>
/// <para>
/// It has two users. The demo seeder places each seeded job at a real residential ZIP in the job's city. The API turns
/// the ZIP on a real job write into a county, because the generated GeoLocation client's ZIP model carries
/// coordinates and no county.
/// </para>
/// <para>
/// Loaded once, lazily, and read-only afterwards, so it is safe to share across requests. Lookups never throw: a ZIP
/// that is not in the table is simply not found.
/// </para>
/// </remarks>
public static class ZipPlaceIndex
{
    private const string ResourceName = "Nullref.LocumTenens.Infrastructure.Resources.zip_place.csv.gz";

    private static readonly string[] _header =
        ["Zip", "City", "UspsCity", "State", "Latitude", "Longitude", "Population", "IsResidential", "CountyFips"];

    // "New York City" is how the demo spells it; GeoNames says "New York".
    private static readonly Dictionary<string, string> _cityAliases = new(StringComparer.Ordinal)
    {
        ["newyorkcity"] = "newyork",
    };

    private static readonly Lazy<Data> _data = new(Load);

    /// <summary>How many ZIPs the table holds.</summary>
    public static int Count => _data.Value.ByZip.Count;

    /// <summary>The ZIP's place, or null when it is not a known ZIP (anything but five digits is never one).</summary>
    public static ZipPlace? Find(string? zip)
    {
        if (zip is null) return null;
        var trimmed = zip.Trim();
        // ZIP+4 ("30303-1234") is the same place as its five digits.
        if (trimmed.Length >= 5 && trimmed.Length != 5 && trimmed[5] == '-') trimmed = trimmed[..5];
        return _data.Value.ByZip.GetValueOrDefault(trimmed);
    }

    /// <summary>The county FIPS code of a ZIP, or null when the ZIP is not known.</summary>
    public static string? CountyFipsOf(string? zip) => Find(zip)?.CountyFips;

    /// <summary>
    /// The residential ZIPs of a city, matched on GeoNames' name or the USPS name with punctuation and case ignored
    /// ("St. George" finds "Saint George"). Empty when the city is not found.
    /// </summary>
    public static IReadOnlyList<ZipPlace> ResidentialInCity(string stateAbbr, string? city)
    {
        if (string.IsNullOrWhiteSpace(city)) return [];
        return _data.Value.ByCity.GetValueOrDefault((stateAbbr, NormalizeCity(city))) ?? [];
    }

    /// <summary>Every residential ZIP in a state, for when a city is not found.</summary>
    public static IReadOnlyList<ZipPlace> ResidentialInState(string stateAbbr) =>
        _data.Value.ByState.GetValueOrDefault(stateAbbr) ?? [];

    /// <summary>
    /// One of <paramref name="candidates"/>, chosen by population: <paramref name="unit"/> is a number in [0, 1)
    /// from the caller's own generator, so the choice is deterministic and consumes nothing from anyone else's.
    /// </summary>
    public static ZipPlace PickByPopulation(IReadOnlyList<ZipPlace> candidates, double unit)
    {
        if (candidates.Count == 0) throw new ArgumentException("There is nothing to pick from.", nameof(candidates));

        long total = 0;
        foreach (var c in candidates) total += Math.Max(1, c.Population ?? 0);

        var target = (long)(Math.Clamp(unit, 0, 0.9999999999) * total);
        long running = 0;
        foreach (var c in candidates)
        {
            running += Math.Max(1, c.Population ?? 0);
            if (target < running) return c;
        }

        return candidates[^1];
    }

    /// <summary>Lower-cases and drops everything but letters and digits; "St." reads as "Saint".</summary>
    public static string NormalizeCity(string city)
    {
        var text = city.Trim().ToLowerInvariant();
        text = text.Replace("st. ", "saint ", StringComparison.Ordinal);
        if (text.StartsWith("st ", StringComparison.Ordinal)) text = "saint " + text[3..];
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
        var key = sb.ToString();
        return _cityAliases.GetValueOrDefault(key, key);
    }

    private sealed record Data(
        Dictionary<string, ZipPlace> ByZip,
        Dictionary<(string State, string City), List<ZipPlace>> ByCity,
        Dictionary<string, List<ZipPlace>> ByState);

    private static Data Load()
    {
        var assembly = typeof(ZipPlaceIndex).Assembly;
        using var raw = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{ResourceName}' not found; is Resources/zip_place.csv.gz an EmbeddedResource in the Infrastructure .csproj?");
        using var gzip = new GZipStream(raw, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, new UTF8Encoding(false));

        var headerLine = reader.ReadLine() ?? throw new InvalidDataException("zip_place.csv.gz is empty.");
        if (!SplitCsv(headerLine).SequenceEqual(_header))
            throw new InvalidDataException($"zip_place.csv.gz: unexpected header '{headerLine}'.");

        var byZip = new Dictionary<string, ZipPlace>(StringComparer.Ordinal);
        var byCity = new Dictionary<(string, string), List<ZipPlace>>();
        var byState = new Dictionary<string, List<ZipPlace>>(StringComparer.Ordinal);

        string? line;
        var lineNumber = 1;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            if (line.Length == 0) continue;
            var f = SplitCsv(line);
            if (f.Count != _header.Length)
                throw new InvalidDataException($"zip_place.csv.gz line {lineNumber}: {f.Count} columns, expected {_header.Length}.");

            var place = new ZipPlace(
                f[0],
                f[1],
                f[2].Length == 0 ? null : f[2],
                f[3],
                double.Parse(f[4], System.Globalization.CultureInfo.InvariantCulture),
                double.Parse(f[5], System.Globalization.CultureInfo.InvariantCulture),
                f[6].Length == 0 ? null : int.Parse(f[6], System.Globalization.CultureInfo.InvariantCulture),
                f[7] == "true",
                f[8]);

            byZip[place.Zip] = place;
            if (!place.IsResidential) continue;

            if (!byState.TryGetValue(place.State, out var inState)) byState[place.State] = inState = [];
            inState.Add(place);

            foreach (var name in new[] { place.City, place.UspsCity }.Where(x => x is not null).Select(x => NormalizeCity(x!)).Distinct())
            {
                var key = (place.State, name);
                if (!byCity.TryGetValue(key, out var inCity)) byCity[key] = inCity = [];
                inCity.Add(place);
            }
        }

        return new Data(byZip, byCity, byState);
    }

    /// <summary>Splits one CSV line, honouring double-quoted fields (the build script quotes a name with a comma in it).</summary>
    private static List<string> SplitCsv(string line)
    {
        var fields = new List<string>();
        var sb = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (ch == '"') quoted = false;
                else sb.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == ',') { fields.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(ch);
        }

        fields.Add(sb.ToString());
        return fields;
    }
}
