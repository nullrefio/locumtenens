using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace Nullref.LocumTenens.MockData;

/// <summary>
/// The market data layer (market data plan): real public aggregates loaded from the files
/// <c>tools/market-data/build.py</c> writes under <c>Resources/MarketData</c>, which are embedded in this
/// assembly.
/// </summary>
/// <remarks>
/// <para>
/// Like the licensing and GSA reference data this is <b>not</b> synthetic: every row is a published
/// figure, so it is deliberately never touched by <c>RebaseTimestampsToToday</c> — moving a publisher's
/// "as of" date would claim a check that never happened. The files are state aggregates; no hospital or
/// nursing home is named.
/// </para>
/// <para>
/// <b>Idempotent by natural key</b>: an existing row is updated from the file, a missing one added,
/// nothing is deleted, so running it twice changes nothing. Any file may be gzipped (<c>.csv.gz</c>);
/// the build script gzips what passes 1 MB. Every row of every file is validated; a bad row throws
/// <see cref="InvalidDataException"/> naming the file and line, and a file whose row count disagrees
/// with <c>manifest.json</c> is refused, so a truncated file cannot load quietly.
/// </para>
/// <para>
/// A blank cell in a file is a figure the publisher does not publish and is stored as null. Nothing
/// here turns a blank into a zero.
/// </para>
/// </remarks>
public static partial class MockDataSeeder
{
    private const string MarketResourcePrefix = "Nullref.LocumTenens.MockData.Resources.MarketData.";
    private const string MarketManifestFile = "manifest.json";

    private static readonly string[] _projectionHeader =
        ["StateAbbr", "Profession", "Rurality", "Year", "Supply", "Demand", "Adequacy"];

    private static readonly string[] _wageHeader =
    [
        "StateAbbr", "SocCode", "Title", "Employment", "HourlyP25", "HourlyMedian", "HourlyP75",
        "AnnualP25", "AnnualMedian", "AnnualP75", "MedianNote", "Year",
    ];

    private static readonly string[] _parityHeader =
        ["StateAbbr", "Year", "AllItems", "Goods", "Housing", "Utilities", "OtherServices"];

    private static readonly string[] _contractLaborHeader =
    [
        "StateAbbr", "ReportCount", "ReportsWithSalaries", "ReportsWithContractLabor", "ContractLaborDirectCare",
        "TotalSalaries", "ContractLaborOnSalariedReports",
    ];

    private static readonly string[] _staffingHeader =
    [
        "StateAbbr", "Quarter", "HomeCount", "RnHours", "RnContractHours", "LpnHours", "LpnContractHours",
        "CnaHours", "CnaContractHours", "ResidentDays",
    ];

    private static readonly string[] _postingsHeader = ["Sector", "Series", "Date", "Index"];

    private static readonly string[] _shortageAreaHeader =
    [
        "CountyFips", "StateAbbr", "Discipline", "MaxScore", "HasGeographic", "GeographicScore", "GeographicCoverage",
        "OtherScore", "RuralStatus", "DesignationCount", "DesignatedPopulation",
    ];

    private static readonly string[] _countyProfileHeader =
    [
        "CountyFips", "Name", "StateAbbr", "Population", "Latitude", "Longitude", "CbsaCode", "MedianGrossRent",
        "MedianHouseholdIncome",
    ];

    private static readonly string[] _hospitalHeader =
    [
        "Ccn", "Name", "City", "StateAbbr", "CountyFips", "RuralUrban", "MedicareRuralClass", "Beds", "Ftes", "ContractLaborDirectCare",
        "TotalSalaries", "FiscalYearBegin", "FiscalYearEnd",
    ];

    private static readonly string[] _nursingHomeHeader =
    [
        "ProviderNumber", "Name", "City", "StateAbbr", "CountyFips", "Quarter", "RnHours", "RnContractHours", "LpnHours",
        "LpnContractHours", "CnaHours", "CnaContractHours", "ResidentDays",
    ];

    /// <summary>A second file of the same public source (the facility-level table beside the state totals).</summary>
    private sealed record MarketExtraFile(string File, int RowCount);

    private sealed record MarketManifestEntry(
        string Key, string Name, string Publisher, string Url, string Licence, string AsOf, string File, int RowCount,
        Dictionary<string, MarketExtraFile>? ExtraFiles = null);

    /// <summary>
    /// Loads the market data layer into <paramref name="context"/> and saves it. For tests and tools that
    /// need the reference tables without the demo catalog; <see cref="Seed"/> calls the same loader.
    /// </summary>
    /// <param name="facilityLevel">False skips the two facility-level tables (about 65,000 rows), for tests that do not read them.</param>
    public static void SeedMarketData(DataContext context, ILogger? logger = null, bool facilityLevel = true)
    {
        AddMarketData(context, context.State.ToList().ToDictionary(x => x.Abbr), logger, facilityLevel);
        context.SaveChanges();
    }

    /// <summary>
    /// Loads <c>manifest.json</c> and the six aggregate files. Does not call <c>SaveChanges</c>.
    /// </summary>
    /// <exception cref="InvalidDataException">An unknown state, a bad value, a duplicate key, a blank required
    /// column or a row count that disagrees with the manifest.</exception>
    private static void AddMarketData(DataContext context, Dictionary<string, State> states, ILogger? logger, bool facilityLevel = true)
    {
        var manifest = ReadMarketManifest();
        var byKey = manifest.ToDictionary(x => x.Key, StringComparer.Ordinal);

        AddMarketSources(context, manifest);

        var counts = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["hrsa-projections"] = AddWorkforceProjections(context, states, byKey["hrsa-projections"]),
            ["bls-oews"] = AddOccupationWages(context, states, byKey["bls-oews"]),
            ["bea-rpp"] = AddPriceParities(context, states, byKey["bea-rpp"]),
            ["cms-cost-report"] = AddHospitalContractLabor(context, states, byKey["cms-cost-report"]),
            ["cms-pbj"] = AddNursingHomeStaffing(context, states, byKey["cms-pbj"]),
            ["indeed-postings"] = AddPostingsIndex(context, byKey["indeed-postings"]),
            ["hrsa-hpsa"] = AddShortageAreas(context, states, byKey["hrsa-hpsa"]),
            ["census-county"] = AddCountyProfiles(context, states, byKey["census-county"]),
        };

        if (facilityLevel)
        {
            counts["cms-cost-report/hospitals"] = AddHospitals(context, states, ExtraFile(byKey["cms-cost-report"], "hospitals"));
            counts["cms-pbj/homes"] = AddNursingHomes(context, states, ExtraFile(byKey["cms-pbj"], "homes"));
        }

        // The ZIP table is an embedded resource of Infrastructure (the API reads it too); the manifest still says how
        // many rows it should hold, so a stale or truncated copy is refused like any other file.
        var zipSource = byKey["geonames-zip"];
        if (ZipPlaceIndex.Count != zipSource.RowCount)
            throw new InvalidDataException(
                $"zip_place.csv.gz: {ZipPlaceIndex.Count} rows, but {MarketManifestFile} says {zipSource.RowCount}; rebuild it with tools/market-data/build.py.");
        counts["geonames-zip"] = ZipPlaceIndex.Count;

        logger?.LogInformation(
            "Loaded market data: {Counts}.",
            string.Join(", ", counts.Select(x => $"{x.Key}={x.Value}")));
    }

    // ---------------------------------------------------------------------------------- manifest + sources

    private static List<MarketManifestEntry> ReadMarketManifest()
    {
        var text = ReadMarketResource(MarketManifestFile);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var entries = JsonSerializer.Deserialize<List<MarketManifestEntry>>(text, options)
            ?? throw new InvalidDataException($"{MarketManifestFile}: the file is empty.");

        var required = new[]
        {
            "hrsa-projections", "bls-oews", "bea-rpp", "cms-cost-report", "cms-pbj", "indeed-postings",
            "hrsa-hpsa", "census-county", "geonames-zip", "census-boundaries",
        };
        foreach (var key in required)
            if (entries.All(x => x.Key != key))
                throw new InvalidDataException($"{MarketManifestFile}: no entry for source '{key}'.");

        foreach (var entry in entries)
        {
            Check(entry.Key, nameof(entry.Key), MarketDataSource.MaxLengthValues.Key);
            Check(entry.Name, nameof(entry.Name), MarketDataSource.MaxLengthValues.Name);
            Check(entry.Publisher, nameof(entry.Publisher), MarketDataSource.MaxLengthValues.Publisher);
            Check(entry.Url, nameof(entry.Url), MarketDataSource.MaxLengthValues.Url);
            Check(entry.Licence, nameof(entry.Licence), MarketDataSource.MaxLengthValues.Licence);
            Check(entry.AsOf, nameof(entry.AsOf), MarketDataSource.MaxLengthValues.AsOf);

            void Check(string? value, string field, int max)
            {
                if (string.IsNullOrWhiteSpace(value))
                    throw new InvalidDataException($"{MarketManifestFile}: source '{entry.Key}' has no {field}.");
                if (value.Length > max)
                    throw new InvalidDataException($"{MarketManifestFile}: source '{entry.Key}' {field} is {value.Length} characters, the limit is {max}.");
            }
        }

        return entries;
    }

    private static void AddMarketSources(DataContext context, List<MarketManifestEntry> manifest)
    {
        var existing = context.MarketDataSource.ToList().ToDictionary(x => x.Key, StringComparer.Ordinal);
        foreach (var entry in manifest)
        {
            if (!existing.TryGetValue(entry.Key, out var row))
            {
                row = new MarketDataSource { Key = entry.Key };
                context.MarketDataSource.Add(row);
            }

            row.Name = entry.Name;
            row.Publisher = entry.Publisher;
            row.Url = entry.Url;
            row.Licence = entry.Licence;
            row.AsOf = entry.AsOf;
            row.RowCount = entry.RowCount;
        }
    }

    // ---------------------------------------------------------------------------------- the six files

    private static int AddWorkforceProjections(DataContext context, Dictionary<string, State> states, MarketManifestEntry source)
    {
        var table = ReadMarketTable(source, _projectionHeader);
        var existing = context.WorkforceProjection.ToList()
            .ToDictionary(x => (x.StateId, x.Profession, x.Rurality, x.Year));
        var seen = new HashSet<(Guid?, string, string, int)>();

        foreach (var record in table.Records)
        {
            var stateId = NationalOrState(record, states);
            var profession = record.Required("Profession", WorkforceProjection.MaxLengthValues.Profession);
            var rurality = record.Required("Rurality", WorkforceProjection.MaxLengthValues.Rurality);
            var year = record.OptionalInt("Year") ?? throw record.Error("column 'Year' is required but blank.");

            var key = (stateId, profession, rurality, year);
            if (!seen.Add(key))
                throw record.Error($"duplicate projection for '{profession}', {rurality}, {year}.");

            if (!existing.TryGetValue(key, out var row))
            {
                row = new WorkforceProjection { StateId = stateId, Profession = profession, Rurality = rurality, Year = year };
                context.WorkforceProjection.Add(row);
            }

            row.Supply = record.OptionalDecimal("Supply");
            row.Demand = record.OptionalDecimal("Demand");
            row.Adequacy = record.OptionalDecimal("Adequacy");
        }

        return table.Records.Count;
    }

    private static int AddOccupationWages(DataContext context, Dictionary<string, State> states, MarketManifestEntry source)
    {
        var table = ReadMarketTable(source, _wageHeader);
        var existing = context.OccupationWage.ToList().ToDictionary(x => (x.StateId, x.SocCode, x.Year));
        var seen = new HashSet<(Guid?, string, int)>();

        foreach (var record in table.Records)
        {
            var stateId = NationalOrState(record, states);
            var soc = record.Required("SocCode", OccupationWage.MaxLengthValues.SocCode);
            var year = record.OptionalInt("Year") ?? throw record.Error("column 'Year' is required but blank.");

            var key = (stateId, soc, year);
            if (!seen.Add(key))
                throw record.Error($"duplicate wage row for {soc} in {year}.");

            if (!existing.TryGetValue(key, out var row))
            {
                row = new OccupationWage { StateId = stateId, SocCode = soc, Year = year };
                context.OccupationWage.Add(row);
            }

            row.Title = record.Required("Title", OccupationWage.MaxLengthValues.Title);
            row.Employment = record.OptionalInt("Employment");
            row.HourlyP25 = record.OptionalDecimal("HourlyP25");
            row.HourlyMedian = record.OptionalDecimal("HourlyMedian");
            row.HourlyP75 = record.OptionalDecimal("HourlyP75");
            row.AnnualP25 = record.OptionalDecimal("AnnualP25");
            row.AnnualMedian = record.OptionalDecimal("AnnualMedian");
            row.AnnualP75 = record.OptionalDecimal("AnnualP75");
            row.MedianNote = record.OptionalText("MedianNote", OccupationWage.MaxLengthValues.MedianNote);
        }

        return table.Records.Count;
    }

    private static int AddPriceParities(DataContext context, Dictionary<string, State> states, MarketManifestEntry source)
    {
        var table = ReadMarketTable(source, _parityHeader);
        var existing = context.PriceParity.ToList().ToDictionary(x => (x.StateId, x.Year));
        var seen = new HashSet<(Guid?, int)>();

        foreach (var record in table.Records)
        {
            var stateId = NationalOrState(record, states);
            var year = record.OptionalInt("Year") ?? throw record.Error("column 'Year' is required but blank.");

            var key = (stateId, year);
            if (!seen.Add(key))
                throw record.Error($"duplicate price parity for {year}.");

            if (!existing.TryGetValue(key, out var row))
            {
                row = new PriceParity { StateId = stateId, Year = year };
                context.PriceParity.Add(row);
            }

            row.AllItems = record.OptionalDecimal("AllItems");
            row.Goods = record.OptionalDecimal("Goods");
            row.Housing = record.OptionalDecimal("Housing");
            row.Utilities = record.OptionalDecimal("Utilities");
            row.OtherServices = record.OptionalDecimal("OtherServices");
        }

        return table.Records.Count;
    }

    private static MarketManifestEntry ExtraFile(MarketManifestEntry source, string name)
    {
        if (source.ExtraFiles is null || !source.ExtraFiles.TryGetValue(name, out var extra))
            throw new InvalidDataException($"{MarketManifestFile}: source '{source.Key}' has no extra file '{name}'; rebuild with tools/market-data/build.py.");
        return source with { File = extra.File, RowCount = extra.RowCount };
    }

    private static int AddHospitals(DataContext context, Dictionary<string, State> states, MarketManifestEntry source)
    {
        var table = ReadMarketTable(source, _hospitalHeader);
        var existing = context.HospitalContractLabor.ToList().ToDictionary(x => x.Ccn, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var record in table.Records)
        {
            var ccn = record.Required("Ccn", HospitalContractLabor.MaxLengthValues.Ccn);
            if (!seen.Add(ccn))
                throw record.Error($"duplicate provider number {ccn}.");

            if (!existing.TryGetValue(ccn, out var row))
            {
                row = new HospitalContractLabor { Ccn = ccn };
                context.HospitalContractLabor.Add(row);
            }

            row.Name = record.Required("Name", HospitalContractLabor.MaxLengthValues.Name);
            row.City = record.OptionalText("City", HospitalContractLabor.MaxLengthValues.City);
            row.StateId = RequiredState(record, states);
            row.CountyFips = record.OptionalText("CountyFips", HospitalContractLabor.MaxLengthValues.CountyFips);
            row.RuralUrban = record.OptionalText("RuralUrban", HospitalContractLabor.MaxLengthValues.RuralUrban);
            row.MedicareRuralClass = record.OptionalText("MedicareRuralClass", HospitalContractLabor.MaxLengthValues.MedicareRuralClass);
            row.Beds = record.OptionalInt("Beds");
            row.Ftes = record.OptionalDecimal("Ftes");
            row.ContractLaborDirectCare = record.OptionalDecimal("ContractLaborDirectCare");
            row.TotalSalaries = record.OptionalDecimal("TotalSalaries");
            row.FiscalYearBegin = record.OptionalDate("FiscalYearBegin");
            row.FiscalYearEnd = record.OptionalDate("FiscalYearEnd");
        }

        return table.Records.Count;
    }

    private static int AddNursingHomes(DataContext context, Dictionary<string, State> states, MarketManifestEntry source)
    {
        var table = ReadMarketTable(source, _nursingHomeHeader);
        var existing = context.NursingHomeStaffing.ToList().ToDictionary(x => (x.ProviderNumber, x.Quarter));
        var seen = new HashSet<(string, string)>();

        foreach (var record in table.Records)
        {
            var provider = record.Required("ProviderNumber", NursingHomeStaffing.MaxLengthValues.ProviderNumber);
            var quarter = record.Required("Quarter", NursingHomeStaffing.MaxLengthValues.Quarter);
            if (!seen.Add((provider, quarter)))
                throw record.Error($"duplicate staffing row for {provider} in {quarter}.");

            if (!existing.TryGetValue((provider, quarter), out var row))
            {
                row = new NursingHomeStaffing { ProviderNumber = provider, Quarter = quarter };
                context.NursingHomeStaffing.Add(row);
            }

            row.Name = record.Required("Name", NursingHomeStaffing.MaxLengthValues.Name);
            row.City = record.OptionalText("City", NursingHomeStaffing.MaxLengthValues.City);
            row.StateId = RequiredState(record, states);
            row.CountyFips = record.OptionalText("CountyFips", NursingHomeStaffing.MaxLengthValues.CountyFips);
            row.RnHours = RequiredDecimal(record, "RnHours");
            row.RnContractHours = RequiredDecimal(record, "RnContractHours");
            row.LpnHours = RequiredDecimal(record, "LpnHours");
            row.LpnContractHours = RequiredDecimal(record, "LpnContractHours");
            row.CnaHours = RequiredDecimal(record, "CnaHours");
            row.CnaContractHours = RequiredDecimal(record, "CnaContractHours");
            row.ResidentDays = RequiredDecimal(record, "ResidentDays");
        }

        return table.Records.Count;
    }

    private static int AddHospitalContractLabor(DataContext context, Dictionary<string, State> states, MarketManifestEntry source)
    {
        var table = ReadMarketTable(source, _contractLaborHeader);
        var existing = context.HospitalContractLaborState.ToList().ToDictionary(x => x.StateId);
        var seen = new HashSet<Guid>();

        foreach (var record in table.Records)
        {
            var stateId = RequiredState(record, states);
            if (!seen.Add(stateId))
                throw record.Error("duplicate state.");

            if (!existing.TryGetValue(stateId, out var row))
            {
                row = new HospitalContractLaborState { StateId = stateId };
                context.HospitalContractLaborState.Add(row);
            }

            row.ReportCount = RequiredInt(record, "ReportCount");
            row.ReportsWithSalaries = RequiredInt(record, "ReportsWithSalaries");
            row.ReportsWithContractLabor = RequiredInt(record, "ReportsWithContractLabor");
            row.ContractLaborDirectCare = RequiredDecimal(record, "ContractLaborDirectCare");
            row.TotalSalaries = RequiredDecimal(record, "TotalSalaries");
            row.ContractLaborOnSalariedReports = RequiredDecimal(record, "ContractLaborOnSalariedReports");
        }

        return table.Records.Count;
    }

    private static int AddNursingHomeStaffing(DataContext context, Dictionary<string, State> states, MarketManifestEntry source)
    {
        var table = ReadMarketTable(source, _staffingHeader);
        var existing = context.NursingHomeStaffingState.ToList().ToDictionary(x => (x.StateId, x.Quarter));
        var seen = new HashSet<(Guid, string)>();

        foreach (var record in table.Records)
        {
            var stateId = RequiredState(record, states);
            var quarter = record.Required("Quarter", NursingHomeStaffingState.MaxLengthValues.Quarter);

            var key = (stateId, quarter);
            if (!seen.Add(key))
                throw record.Error($"duplicate staffing row for {quarter}.");

            if (!existing.TryGetValue(key, out var row))
            {
                row = new NursingHomeStaffingState { StateId = stateId, Quarter = quarter };
                context.NursingHomeStaffingState.Add(row);
            }

            row.HomeCount = RequiredInt(record, "HomeCount");
            row.RnHours = RequiredDecimal(record, "RnHours");
            row.RnContractHours = RequiredDecimal(record, "RnContractHours");
            row.LpnHours = RequiredDecimal(record, "LpnHours");
            row.LpnContractHours = RequiredDecimal(record, "LpnContractHours");
            row.CnaHours = RequiredDecimal(record, "CnaHours");
            row.CnaContractHours = RequiredDecimal(record, "CnaContractHours");
            row.ResidentDays = RequiredDecimal(record, "ResidentDays");
        }

        return table.Records.Count;
    }

    private static int AddPostingsIndex(DataContext context, MarketManifestEntry source)
    {
        var table = ReadMarketTable(source, _postingsHeader);
        var existing = context.PostingsIndex.ToList().ToDictionary(x => (x.Sector, x.Series, x.Date));
        var seen = new HashSet<(string, string, DateTime)>();

        foreach (var record in table.Records)
        {
            var sector = record.Required("Sector", PostingsIndex.MaxLengthValues.Sector);
            var series = record.Required("Series", PostingsIndex.MaxLengthValues.Series);
            var date = record.RequiredDate("Date");

            var key = (sector, series, date);
            if (!seen.Add(key))
                throw record.Error($"duplicate index point for {sector} on {date:yyyy-MM-dd}.");

            if (!existing.TryGetValue(key, out var row))
            {
                row = new PostingsIndex { Sector = sector, Series = series, Date = date };
                context.PostingsIndex.Add(row);
            }

            row.IndexValue = RequiredDecimal(record, "Index");
        }

        return table.Records.Count;
    }

    private static int AddShortageAreas(DataContext context, Dictionary<string, State> states, MarketManifestEntry source)
    {
        var table = ReadMarketTable(source, _shortageAreaHeader);
        var existing = context.ShortageAreaCounty.ToList().ToDictionary(x => (x.CountyFips, x.Discipline));
        var seen = new HashSet<(string, ShortageDisciplineConstants)>();

        foreach (var record in table.Records)
        {
            var fips = RequiredFips(record, "CountyFips");
            var stateId = RequiredState(record, states);
            var discipline = record.Required("Discipline") switch
            {
                "Primary" => ShortageDisciplineConstants.Primary,
                "Dental" => ShortageDisciplineConstants.Dental,
                "Mental" => ShortageDisciplineConstants.Mental,
                var other => throw record.Error($"unknown discipline '{other}'."),
            };

            var key = (fips, discipline);
            if (!seen.Add(key))
                throw record.Error($"duplicate designation for county {fips}, {discipline}.");

            if (!existing.TryGetValue(key, out var row))
            {
                row = new ShortageAreaCounty { CountyFips = fips, Discipline = discipline };
                context.ShortageAreaCounty.Add(row);
            }

            row.StateId = stateId;
            row.MaxScore = record.OptionalInt("MaxScore");
            row.HasGeographic = record.Required("HasGeographic") switch
            {
                "true" => true,
                "false" => false,
                var other => throw record.Error($"HasGeographic must be true or false, not '{other}'."),
            };
            row.GeographicMaxScore = record.OptionalInt("GeographicScore");
            row.GeographicCoverage = record.OptionalText("GeographicCoverage", 10) switch
            {
                null or "" => null,
                "Whole" => ShortageCoverageConstants.Whole,
                "Partial" => ShortageCoverageConstants.Partial,
                var other => throw record.Error($"GeographicCoverage must be Whole or Partial, not '{other}'."),
            };
            if (row.HasGeographic != (row.GeographicCoverage is not null))
                throw record.Error("HasGeographic and GeographicCoverage disagree.");
            row.OtherMaxScore = record.OptionalInt("OtherScore");
            row.RuralStatus = record.OptionalText("RuralStatus", ShortageAreaCounty.MaxLengthValues.RuralStatus);
            row.DesignationCount = RequiredInt(record, "DesignationCount");
            row.DesignatedPopulation = record.OptionalInt("DesignatedPopulation");
        }

        return table.Records.Count;
    }

    private static int AddCountyProfiles(DataContext context, Dictionary<string, State> states, MarketManifestEntry source)
    {
        var table = ReadMarketTable(source, _countyProfileHeader);
        var existing = context.CountyProfile.ToList().ToDictionary(x => x.CountyFips);
        var seen = new HashSet<string>();

        foreach (var record in table.Records)
        {
            var fips = RequiredFips(record, "CountyFips");
            if (!seen.Add(fips))
                throw record.Error($"duplicate county {fips}.");

            if (!existing.TryGetValue(fips, out var row))
            {
                row = new CountyProfile { CountyFips = fips };
                context.CountyProfile.Add(row);
            }

            row.StateId = RequiredState(record, states);
            row.Name = record.Required("Name", CountyProfile.MaxLengthValues.Name);
            row.Population = record.OptionalInt("Population");
            row.Latitude = record.OptionalCoordinate("Latitude");
            row.Longitude = record.OptionalCoordinate("Longitude");
            row.CbsaCode = record.OptionalText("CbsaCode", CountyProfile.MaxLengthValues.CbsaCode);
            row.MedianGrossRent = record.OptionalInt("MedianGrossRent");
            row.MedianHouseholdIncome = record.OptionalInt("MedianHouseholdIncome");
        }

        return table.Records.Count;
    }

    // ---------------------------------------------------------------------------------- helpers

    /// <summary>A five-digit county FIPS code; the leading zero of "01001" is part of it.</summary>
    private static string RequiredFips(CsvRecord record, string column)
    {
        var value = record.Required(column, 5);
        if (value.Length != 5 || !value.All(char.IsAsciiDigit))
            throw record.Error($"column '{column}' must be five digits, not '{value}'.");
        return value;
    }

    /// <summary><c>US</c> is the national row (stored with a null state); anything else must be a known abbreviation.</summary>
    private static Guid? NationalOrState(CsvRecord record, Dictionary<string, State> states)
    {
        var abbr = record.Required("StateAbbr");
        if (abbr == "US") return null;
        if (!states.TryGetValue(abbr, out var state))
            throw record.Error($"unknown state abbreviation '{abbr}'.");
        return state.Id;
    }

    private static Guid RequiredState(CsvRecord record, Dictionary<string, State> states)
        => NationalOrState(record, states) ?? throw record.Error("a national row is not allowed in this file.");

    private static int RequiredInt(CsvRecord record, string column)
        => record.OptionalInt(column) ?? throw record.Error($"column '{column}' is required but blank.");

    private static decimal RequiredDecimal(CsvRecord record, string column)
        => record.OptionalDecimal(column) ?? throw record.Error($"column '{column}' is required but blank.");

    /// <summary>Reads one aggregate file, checks its header, and refuses it when its row count disagrees with the manifest.</summary>
    private static CsvTable ReadMarketTable(MarketManifestEntry source, string[] expectedHeader)
    {
        var table = LicensingCsv.Parse(source.File, ReadMarketResource(source.File), expectedHeader);
        if (table.Records.Count != source.RowCount)
            throw new InvalidDataException(
                $"{source.File}: {table.Records.Count} rows, but {MarketManifestFile} says {source.RowCount}; rebuild it with tools/market-data/build.py.");
        return table;
    }

    /// <summary>The text of an embedded market data file; a name ending in <c>.gz</c> is decompressed.</summary>
    private static string ReadMarketResource(string fileName)
    {
        var assembly = typeof(MockDataSeeder).Assembly;
        using var stream = assembly.GetManifestResourceStream(MarketResourcePrefix + fileName)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{MarketResourcePrefix}{fileName}' not found; is Resources/MarketData/{fileName} an EmbeddedResource in the .csproj?");

        Stream readable = fileName.EndsWith(".gz", StringComparison.Ordinal)
            ? new GZipStream(stream, CompressionMode.Decompress)
            : stream;
        using (readable)
        using (var reader = new StreamReader(readable, new UTF8Encoding(false)))
            return reader.ReadToEnd();
    }
}
