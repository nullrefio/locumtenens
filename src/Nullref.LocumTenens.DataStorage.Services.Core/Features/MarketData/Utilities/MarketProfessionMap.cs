namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;

/// <summary>
/// One profession the market pages offer: the key the URL and API use, the name HRSA publishes
/// projections under, the BLS occupation that gives its staff wage, and which of this board's
/// postings count as it.
/// </summary>
/// <param name="Key">A stable lowercase slug (<c>nurse-practitioners</c>); the wire and URL spelling.</param>
/// <param name="Label">What a person reads.</param>
/// <param name="Group">The picker's grouping.</param>
/// <param name="HrsaProfession">HRSA's <c>Profession</c> name in the projections file, exactly.</param>
/// <param name="SocCode">The BLS OEWS occupation code.</param>
/// <param name="DisciplineCodes">The <c>Discipline.Code</c> values a posting must have to count.</param>
/// <param name="SpecialtySlugs">When not empty, the posting's specialty must also be one of these (physicians are
/// counted by specialty; advanced-practice and behavioral credentials by credential alone).</param>
public sealed record MarketProfession(
    string Key,
    string Label,
    string Group,
    string HrsaProfession,
    string SocCode,
    string[] DisciplineCodes,
    string[] SpecialtySlugs);

/// <summary>
/// The code-side mapping from this board's specialties and credentials to an HRSA projection
/// profession and a BLS occupation (market data plan D8). Phase 1 holds only the professions
/// <c>/market</c> offers; a specialty not in it gets no market panel, never a guess.
/// </summary>
/// <remarks>
/// <para>
/// <b>Mapped by name, not by judgement calls hidden in a query.</b> Where the match is loose it is said
/// here: "Radiology" postings count under HRSA's "Radiology Physicians" and BLS's "Radiologists";
/// "Psychiatry" under HRSA's "Adult Psychiatry"; "Internal Medicine" under "General Internal Medicine".
/// Hospitalists, surgical subspecialties and the rest are not mapped until a person decides they should be.
/// Podiatrists are left out on purpose: HRSA publishes their projection nationally only, so a state map would be blank.
/// </para>
/// <para>
/// The build script <c>tools/market-data/build.py</c> carries the same HRSA names and SOC codes, because it
/// decides which professions go into the embedded files. <c>MarketProfessionMapTests</c> reads the loaded
/// tables and fails when the two have drifted.
/// </para>
/// </remarks>
public static class MarketProfessionMap
{
    private static readonly string[] Physician = ["Physician"];
    private static readonly string[] None = [];

    public static readonly IReadOnlyList<MarketProfession> All =
    [
        new("anesthesiology", "Anesthesiology (physicians)", "Physicians", "Anesthesiology Physicians", "29-1211", Physician, ["anesthesiology"]),
        new("cardiology", "Cardiology (physicians)", "Physicians", "Cardiology Physicians", "29-1212", Physician, ["cardiovascular-diseases"]),
        new("emergency-medicine", "Emergency medicine (physicians)", "Physicians", "Emergency Medicine Physicians", "29-1214", Physician, ["emergency-medicine"]),
        new("family-medicine", "Family medicine (physicians)", "Physicians", "Family Medicine Physicians", "29-1215", Physician, ["family-practice"]),
        new("internal-medicine", "Internal medicine (physicians)", "Physicians", "General Internal Medicine Physicians", "29-1216", Physician, ["internal-medicine"]),
        new("neurology", "Neurology (physicians)", "Physicians", "Neurology Physicians", "29-1217", Physician, ["neurology"]),
        new("obstetrics-gynecology", "Obstetrics and gynecology (physicians)", "Physicians", "Obstetrics & Gynecology Physicians", "29-1218", Physician, ["obstetrics-and-gynecology"]),
        new("orthopedic-surgery", "Orthopedic surgery (physicians)", "Physicians", "Orthopedic Surgery Physicians", "29-1242", Physician, ["orthopedic-surgery"]),
        new("pediatrics", "Pediatrics (physicians)", "Physicians", "Pediatrics Physicians", "29-1221", Physician, ["pediatrics"]),
        new("psychiatry", "Psychiatry (physicians)", "Physicians", "Adult Psychiatry", "29-1223", Physician, ["psychiatry"]),
        new("radiology", "Radiology (physicians)", "Physicians", "Radiology Physicians", "29-1224", Physician, ["radiology", "diagnostic-radiology"]),
        new("nurse-practitioners", "Nurse practitioners", "Advanced practice and other credentials", "Nurse Practitioners", "29-1171", ["NP", "DNP"], None),
        new("physician-assistants", "Physician assistants", "Advanced practice and other credentials", "Physician Assistants", "29-1071", ["PA"], None),
        new("nurse-anesthetists", "Nurse anesthetists (CRNA)", "Advanced practice and other credentials", "Nurse Anesthetists", "29-1151", ["CRNA", "DNAP"], None),
        new("nurse-midwives", "Nurse-midwives", "Advanced practice and other credentials", "Nurse Midwives", "29-1161", ["CNM"], None),
        new("psychologists", "Psychologists", "Advanced practice and other credentials", "Psychologists", "19-3033", ["PsyD", "PhD"], None),
    ];

    /// <summary>
    /// The profession a posting counts as: its credential must be one of the profession's, and when the profession is
    /// counted by specialty the posting's specialty must be one of those too. Null when it matches none, so a posting
    /// outside the mapped set gets no outlook, never a guess.
    /// </summary>
    public static MarketProfession? FindForPosting(string? disciplineCode, string? specialtySlug)
        => string.IsNullOrWhiteSpace(disciplineCode)
            ? null
            : All.FirstOrDefault(x => x.DisciplineCodes.Contains(disciplineCode)
                && (x.SpecialtySlugs.Length == 0 || (specialtySlug is not null && x.SpecialtySlugs.Contains(specialtySlug))));

    /// <summary>
    /// The BLS occupation (SOC code) a posting is paid as, where one fits; null otherwise. The definition is
    /// <see cref="OccupationMap"/>, shared with the demo seeder. <c>OccupationCoverageTests</c> lists every specialty it leaves out.
    /// </summary>
    public static string? SocCodeFor(string? disciplineCode, string? specialtySlug)
        => Nullref.LocumTenens.Infrastructure.OccupationMap.SocFor(disciplineCode, specialtySlug);

    public static MarketProfession? Find(string? key)
        => string.IsNullOrWhiteSpace(key)
            ? null
            : All.FirstOrDefault(x => string.Equals(x.Key, key.Trim(), StringComparison.OrdinalIgnoreCase));
}
