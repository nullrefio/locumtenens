namespace Nullref.LocumTenens.MockData;

/// <summary>
/// The License Planner reference data: interstate compacts, the disciplines each covers, which
/// states belong to each, and what each state's board asks for. Loaded from the four curated CSVs
/// under <c>Resources/Licensing</c>, which are embedded in this assembly.
/// </summary>
/// <remarks>
/// Unlike the rest of this project this is <b>not</b> synthetic data: every row is a researched
/// fact with a source URL and an as-of date, so it is deliberately <b>not</b> moved by
/// <c>RebaseTimestampsToToday</c> — shifting an as-of date would claim a check that never happened.
/// </remarks>
public static partial class MockDataSeeder
{
    private const string LicensingResourcePrefix = "Nullref.LocumTenens.MockData.Resources.Licensing.";

    private const string CompactsFile = "licensure_compacts.csv";
    private const string CompactDisciplinesFile = "licensure_compact_disciplines.csv";
    private const string CompactMembersFile = "licensure_compact_members.csv";
    private const string RequirementsFile = "state_licensing_requirements.csv";

    private static readonly string[] _compactsHeader =
        ["Code", "Name", "Kind", "Description", "OfficialUrl", "SourceUrl", "AsOfDate"];

    private static readonly string[] _compactDisciplinesHeader = ["CompactCode", "DisciplineSlug"];

    private static readonly string[] _compactMembersHeader =
        ["CompactCode", "StateAbbr", "Status", "EffectiveDate", "Notes", "SourceUrl", "AsOfDate"];

    private static readonly string[] _requirementsHeader =
    [
        "StateAbbr", "DisciplineSlug", "BoardName", "BoardUrl", "ApplicationFeeUsd", "ProcessingDaysLow",
        "ProcessingDaysHigh", "TemporaryLicenseAvailable", "RequiresJurisprudenceExam", "RequiresFingerprints",
        "Notes", "SourceUrl", "AsOfDate",
    ];

    /// <summary>The two compacts <c>smallTest</c> keeps: one multistate license, one expedited.</summary>
    private static readonly HashSet<string> _smallTestCompactCodes = new(StringComparer.Ordinal) { "NLC", "IMLC" };

    /// <summary>The three states <c>smallTest</c> keeps member and requirement rows for.</summary>
    private static readonly HashSet<string> _smallTestStateAbbrs = new(StringComparer.Ordinal) { "TX", "FL", "CO" };

    /// <summary>
    /// Loads the licensing CSVs. Idempotent by natural key — compact <c>Code</c>; compact + discipline;
    /// compact + state; state + discipline: an existing row is updated from the CSV, a missing one is
    /// added, and nothing is ever deleted (a row dropped from a CSV stays in an already-seeded
    /// database until it is recreated). Throws <see cref="InvalidDataException"/> naming the file and
    /// line on any unknown state abbreviation, discipline slug, compact code or enum value, a
    /// duplicate key, a blank required column or an over-long value — it never skips a row quietly.
    /// </summary>
    /// <remarks>
    /// <paramref name="smallTest"/> keeps only <see cref="_smallTestCompactCodes"/> and
    /// <see cref="_smallTestStateAbbrs"/>. Every row of every file is still validated, so a typo in a
    /// row the small fixture does not use fails the fast test run as well as the full seed.
    /// Does not call <c>SaveChanges</c>.
    /// </remarks>
    private static void AddLicensing(
        DataContext context,
        Dictionary<string, State> states,
        Dictionary<string, Discipline> disciplines,
        ILogger? logger,
        bool smallTest = false)
    {
        var statesByAbbr = states.Values.ToDictionary(x => x.Abbr, StringComparer.Ordinal);
        var disciplinesBySlug = disciplines.Values.ToDictionary(x => x.Slug, StringComparer.Ordinal);

        var compactsTable = ReadLicensingCsv(CompactsFile, _compactsHeader);
        var compactDisciplinesTable = ReadLicensingCsv(CompactDisciplinesFile, _compactDisciplinesHeader);
        var compactMembersTable = ReadLicensingCsv(CompactMembersFile, _compactMembersHeader);
        var requirementsTable = ReadLicensingCsv(RequirementsFile, _requirementsHeader);

        // ------------------------------------------------------------------------------ compacts
        var existingCompacts = context.LicensureCompact.ToDictionary(x => x.Code, StringComparer.Ordinal);
        var knownCodes = new Dictionary<string, int>(StringComparer.Ordinal);
        var compactsByCode = new Dictionary<string, LicensureCompact>(StringComparer.Ordinal);
        var compactCount = 0;

        foreach (var record in compactsTable.Records)
        {
            var code = record.Required("Code", LicensureCompact.MaxLengthValues.Code);
            if (!knownCodes.TryAdd(code, record.Line))
                throw record.Error($"duplicate compact Code '{code}' (first on line {knownCodes[code]}).");

            var name = record.Required("Name", LicensureCompact.MaxLengthValues.Name);
            var kind = record.RequiredEnum<CompactKindConstants>("Kind");
            var description = record.OptionalText("Description", LicensureCompact.MaxLengthValues.Description);
            var officialUrl = record.Required("OfficialUrl", LicensureCompact.MaxLengthValues.Url);
            var sourceUrl = record.Required("SourceUrl", LicensureCompact.MaxLengthValues.Url);
            var asOfDate = record.RequiredDate("AsOfDate");

            if (smallTest && !_smallTestCompactCodes.Contains(code)) continue;

            var isNew = !existingCompacts.TryGetValue(code, out var compact);
            compact ??= new LicensureCompact { Code = code };
            compact.Name = name;
            compact.Kind = kind;
            compact.Description = description;
            compact.OfficialUrl = officialUrl;
            compact.SourceUrl = sourceUrl;
            compact.AsOfDate = asOfDate;

            if (isNew) context.LicensureCompact.Add(compact);
            else context.LicensureCompact.Update(compact);

            compactsByCode[code] = compact;
            compactCount++;
        }

        if (smallTest)
        {
            var missing = _smallTestCompactCodes.Where(x => !knownCodes.ContainsKey(x)).ToList();
            if (missing.Count > 0)
                throw new InvalidDataException(
                    $"{CompactsFile}: smallTest needs compact(s) {string.Join(", ", missing)}, which the file does not contain.");
        }

        // ------------------------------------------------------------------ compact × discipline
        var existingJoins = context.LicensureCompactDiscipline
            .Select(x => new { x.LicensureCompactId, x.DisciplineId })
            .ToList()
            .Select(x => (x.LicensureCompactId, x.DisciplineId))
            .ToHashSet();
        var seenJoins = new Dictionary<(string, string), int>();
        var joinCount = 0;

        foreach (var record in compactDisciplinesTable.Records)
        {
            var code = record.Required("CompactCode");
            var slug = record.Required("DisciplineSlug");
            if (!knownCodes.ContainsKey(code))
                throw record.Error($"unknown CompactCode '{code}' (not in {CompactsFile}).");
            if (!disciplinesBySlug.TryGetValue(slug, out var discipline))
                throw record.Error($"unknown DisciplineSlug '{slug}' (no Discipline has that slug).");
            if (!seenJoins.TryAdd((code, slug), record.Line))
                throw record.Error($"duplicate compact/discipline '{code}'/'{slug}' (first on line {seenJoins[(code, slug)]}).");

            if (!compactsByCode.TryGetValue(code, out var compact)) continue; // smallTest filter

            if (existingJoins.Contains((compact.Id, discipline.Id))) continue;
            context.LicensureCompactDiscipline.Add(new LicensureCompactDiscipline
            {
                LicensureCompactId = compact.Id,
                DisciplineId = discipline.Id,
            });
            joinCount++;
        }

        // ---------------------------------------------------------------- compact × state member
        var existingMembers = context.LicensureCompactMember
            .ToList()
            .ToDictionary(x => (x.LicensureCompactId, x.StateId));
        var seenMembers = new Dictionary<(string, string), int>();
        var memberCount = 0;

        foreach (var record in compactMembersTable.Records)
        {
            var code = record.Required("CompactCode");
            var abbr = record.Required("StateAbbr");
            if (!knownCodes.ContainsKey(code))
                throw record.Error($"unknown CompactCode '{code}' (not in {CompactsFile}).");
            if (!statesByAbbr.TryGetValue(abbr, out var state))
                throw record.Error($"unknown StateAbbr '{abbr}' (no State has that abbreviation).");
            if (!seenMembers.TryAdd((code, abbr), record.Line))
                throw record.Error($"duplicate compact/state '{code}'/'{abbr}' (first on line {seenMembers[(code, abbr)]}).");

            var status = record.RequiredEnum<CompactMemberStatusConstants>("Status");
            var effectiveDate = record.OptionalDate("EffectiveDate");
            var notes = record.OptionalText("Notes", LicensureCompactMember.MaxLengthValues.Notes);
            var sourceUrl = record.Required("SourceUrl", LicensureCompactMember.MaxLengthValues.Url);
            var asOfDate = record.RequiredDate("AsOfDate");

            if (smallTest && !_smallTestStateAbbrs.Contains(abbr)) continue;
            if (!compactsByCode.TryGetValue(code, out var compact)) continue; // smallTest filter

            var isNew = !existingMembers.TryGetValue((compact.Id, state.Id), out var member);
            member ??= new LicensureCompactMember { LicensureCompactId = compact.Id, StateId = state.Id };
            member.Status = status;
            member.EffectiveDate = effectiveDate;
            member.Notes = notes;
            member.SourceUrl = sourceUrl;
            member.AsOfDate = asOfDate;

            if (isNew) context.LicensureCompactMember.Add(member);
            else context.LicensureCompactMember.Update(member);
            memberCount++;
        }

        // -------------------------------------------------------- state × discipline requirement
        var existingRequirements = context.StateLicensingRequirement
            .ToList()
            .ToDictionary(x => (x.StateId, x.DisciplineId));
        var seenRequirements = new Dictionary<(string, string), int>();
        var requirementCount = 0;

        foreach (var record in requirementsTable.Records)
        {
            var abbr = record.Required("StateAbbr");
            var slug = record.Required("DisciplineSlug");
            if (!statesByAbbr.TryGetValue(abbr, out var state))
                throw record.Error($"unknown StateAbbr '{abbr}' (no State has that abbreviation).");
            if (!disciplinesBySlug.TryGetValue(slug, out var discipline))
                throw record.Error($"unknown DisciplineSlug '{slug}' (no Discipline has that slug).");
            if (!seenRequirements.TryAdd((abbr, slug), record.Line))
                throw record.Error($"duplicate state/discipline '{abbr}'/'{slug}' (first on line {seenRequirements[(abbr, slug)]}).");

            var boardName = record.Required("BoardName", StateLicensingRequirement.MaxLengthValues.BoardName);
            var boardUrl = record.Required("BoardUrl", StateLicensingRequirement.MaxLengthValues.Url);
            var fee = record.OptionalDecimal("ApplicationFeeUsd");
            var daysLow = record.OptionalInt("ProcessingDaysLow");
            var daysHigh = record.OptionalInt("ProcessingDaysHigh");
            if (daysLow is { } low && daysHigh is { } high && low > high)
                throw record.Error($"ProcessingDaysLow ({low}) is greater than ProcessingDaysHigh ({high}).");
            var temporary = record.OptionalBool("TemporaryLicenseAvailable");
            var jurisprudence = record.OptionalBool("RequiresJurisprudenceExam");
            var fingerprints = record.OptionalBool("RequiresFingerprints");
            var notes = record.OptionalText("Notes", StateLicensingRequirement.MaxLengthValues.Notes);
            var sourceUrl = record.Required("SourceUrl", StateLicensingRequirement.MaxLengthValues.Url);
            var asOfDate = record.RequiredDate("AsOfDate");

            if (smallTest && !_smallTestStateAbbrs.Contains(abbr)) continue;

            var isNew = !existingRequirements.TryGetValue((state.Id, discipline.Id), out var requirement);
            requirement ??= new StateLicensingRequirement { StateId = state.Id, DisciplineId = discipline.Id };
            requirement.BoardName = boardName;
            requirement.BoardUrl = boardUrl;
            requirement.ApplicationFeeUsd = fee;
            requirement.TypicalProcessingDaysLow = daysLow;
            requirement.TypicalProcessingDaysHigh = daysHigh;
            requirement.TemporaryLicenseAvailable = temporary;
            requirement.RequiresJurisprudenceExam = jurisprudence;
            requirement.RequiresFingerprints = fingerprints;
            requirement.Notes = notes;
            requirement.SourceUrl = sourceUrl;
            requirement.AsOfDate = asOfDate;

            if (isNew) context.StateLicensingRequirement.Add(requirement);
            else context.StateLicensingRequirement.Update(requirement);
            requirementCount++;
        }

        logger?.LogInformation(
            "Licensing reference data: {Compacts} compacts, {NewDisciplineLinks} new compact/discipline links, {Members} compact members, {Requirements} state requirements{SmallTest}",
            compactCount, joinCount, memberCount, requirementCount, smallTest ? " (smallTest subset)" : string.Empty);
    }

    private static CsvTable ReadLicensingCsv(string fileName, string[] expectedHeader)
    {
        var resourceName = LicensingResourcePrefix + fileName;
        var assembly = typeof(MockDataSeeder).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{resourceName}' not found; is Resources/Licensing/{fileName} included as an EmbeddedResource in the .csproj?");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        return LicensingCsv.Parse(fileName, reader.ReadToEnd(), expectedHeader);
    }
}
