namespace Nullref.LocumTenens.MockData;

/// <summary>
/// One demo clinician whose licenses are hand-picked, rather than drawn, so that every License
/// Planner result type has a seeded account that shows it. <see cref="HomeAbbr"/> is the primary
/// residence state (<c>Clinician.StateId</c>).
/// </summary>
internal sealed record LicensePlannerDemo(
    string Email,
    string DisciplineCode,
    string HomeAbbr,
    string Headline,
    DemoLicense[] Licenses);

/// <summary>One license of a <see cref="LicensePlannerDemo"/>.</summary>
/// <param name="Abbr">Issuing state.</param>
/// <param name="IsCompact">Held as a multistate or compact license, not a single-state one.</param>
/// <param name="ExpiresInDays">Days after the seeder's base date; always well in the future so the license is active.</param>
/// <param name="Verified">Marked <see cref="LicenseStatusConstants.Verified"/>; otherwise Unverified.</param>
internal sealed record DemoLicense(string Abbr, bool IsCompact, int ExpiresInDays, bool Verified);

public static partial class MockDataSeeder
{
    /// <summary>
    /// The License Planner demo accounts. Each must be a non-sparse clinician (index not
    /// <c>2 mod 3</c>, see <c>AddClinicians</c>), and every state and credential named here must
    /// have rows in <c>Resources/Licensing</c> that say what the account is meant to demonstrate.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The taxonomy has no RN or LPN discipline, so the Nurse Licensure Compact (the only
    /// <c>MultistateLicense</c> with states issuing today) has no discipline in
    /// <c>licensure_compact_disciplines.csv</c> and no clinician can hold a license it covers; the
    /// seeded <c>CoveredByMultistate</c> result waits for that discipline to exist. The
    /// <c>CompactPrivilege</c> example is therefore the PSYPACT psychologist.
    /// </para>
    /// <para>
    /// Chosen from rows that exist in the CSVs: TX, FL and CO are <c>Issuing</c> members of PSYPACT
    /// and IMLC (and NLC); TX and FL have requirement rows for <c>physician</c> and
    /// <c>nurse-practitioner</c>; there is none for <c>psyd</c>, so that account also shows the
    /// "see the board" case; <c>APRN</c> has no <c>Issuing</c> state so the NP is never offered it.
    /// </para>
    /// </remarks>
    private static readonly LicensePlannerDemo[] _licensePlannerDemos =
    [
        // PsyD, home TX: a PSYPACT privilege into the other Issuing states; CO is already held as a
        // compact privilege (IsCompact), TX is the verified home-state license.
        new("clinician1@test.com", "PsyD", "TX",
            "Licensed psychologist (PsyD), PSYPACT telepsychology, locum and teletherapy",
            [new("TX", false, 700, true), new("CO", true, 520, false)]),

        // Physician, home FL: IMLC-eligible, so most member states are a CompactExpedited route
        // (still a separate license); CA is not an IMLC member, so it stays a standard application.
        new("clinician2@test.com", "Physician", "FL",
            "Hospitalist physician with a Florida license, IMLC-eligible",
            [new("FL", false, 800, true), new("TX", false, 600, false)]),

        // NP with single-state licenses only: nothing compact applies (APRN Compact is enacted but
        // not issuing anywhere), so every other state is a StandardApplication.
        new("clinician4@test.com", "NP", "TX",
            "Family nurse practitioner licensed in Texas and Florida",
            [new("TX", false, 650, false), new("FL", false, 450, false)]),
    ];

    /// <summary>
    /// Re-points a demo clinician's profile at the credential and states their licenses imply:
    /// discipline, specialty, residence state, city and the clinician-controlled
    /// <c>LicensedStateAbbrs</c> list. Tracked changes are not detected while seeding (auto-detect is
    /// off), so the row is marked modified explicitly.
    /// </summary>
    private static void ApplyLicensePlannerDemoProfile(
        DataContext context,
        Clinician clinician,
        LicensePlannerDemo demo,
        Dictionary<string, State> states,
        Dictionary<string, Discipline> disciplines,
        List<Specialty> specialties)
    {
        var discipline = disciplines[demo.DisciplineCode];
        var homeSeed = TaxonomyData.States.First(x => x.Abbr == demo.HomeAbbr);
        var specialty = specialties
            .Where(x => x.DisciplineId == discipline.Id)
            .OrderByDescending(x => x.DemandWeight)
            .ThenBy(x => x.Slug, StringComparer.Ordinal)
            .FirstOrDefault();

        clinician.DisciplineId = discipline.Id;
        clinician.SpecialtyId = specialty?.Id;
        clinician.StateId = states[demo.HomeAbbr].Id;
        clinician.City = homeSeed.Cities[0];
        clinician.Headline = demo.Headline;
        clinician.LicensedStateAbbrs = demo.Licenses.Select(x => x.Abbr).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
        context.Clinician.Update(clinician);
    }

    /// <summary>
    /// The demo clinician's license rows, in the order listed. Deterministic and draws nothing from
    /// the generator. <c>AutoGenerated = false</c> like every other seeded license; only the ones
    /// flagged <see cref="DemoLicense.Verified"/> are <c>Verified</c>, so the planner is also seen
    /// treating an unverified license as the clinician's own word.
    /// </summary>
    private static List<ClinicianStateLicense> BuildLicensePlannerDemoLicenses(
        Clinician clinician,
        LicensePlannerDemo demo,
        Dictionary<string, State> states,
        Dictionary<string, Discipline> disciplines)
    {
        var discipline = disciplines[demo.DisciplineCode];
        var rows = new List<ClinicianStateLicense>();

        for (var i = 0; i < demo.Licenses.Length; i++)
        {
            var license = demo.Licenses[i];
            var stateSeed = TaxonomyData.States.First(x => x.Abbr == license.Abbr);

            rows.Add(new ClinicianStateLicense
            {
                ClinicianId = clinician.Id,
                AutoGenerated = false,
                SortOrder = i,
                StateName = stateSeed.Name,
                StateId = states[license.Abbr].Id,
                DisciplineId = discipline.Id,
                LicenseNumber = $"{license.Abbr}{700000 + (i * 1111)}",
                StartDate = _base.AddDays(-(900 + (i * 400))),
                ExpireDate = _base.AddDays(license.ExpiresInDays),
                IsActive = true,
                IsTraining = false,
                IsCompact = license.IsCompact,
                Status = license.Verified ? LicenseStatusConstants.Verified : LicenseStatusConstants.Unverified,
                VerifiedTimestamp = license.Verified ? _base.AddDays(-60) : (DateTime?)null,
            });
        }

        return rows;
    }
}
