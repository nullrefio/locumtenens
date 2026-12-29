# Licensing sources (License Planner, Step 1)

Checked 2026-10-24 for the license planner (decisions LP-D1 to LP-D3). Every status below comes from the compact's own official site fetched on that date, except where a line says otherwise. Nothing here is legal advice; the seed CSVs in `src/Nullref.LocumTenens.MockData/Resources/Licensing/` carry the same data.

Status values used in the CSVs: `Issuing` (the compact is actually issuing licenses or privileges there), `Implementing` (passed, build under way or partial), `Enacted` (law passed, nothing issuing), `Withdrawn` (none found).

## Summary

| Code | Compact | Kind | Disciplines in TaxonomyData | Members | Issuing | Source page date |
|---|---|---|---|---|---|---|
| IMLC | Interstate Medical Licensure Compact | ExpeditedLicense | physician | 46 | 43 | home page updated 2026-10-05; member map PDF "current as of March 2026" |
| NLC | Nurse Licensure Compact | MultistateLicense | none (RN/LPN absent) | 43 | 40 | PDF created 2026-08-05 (footer still says revised 2023-09-06) |
| APRN | APRN Compact | MultistateLicense | nurse-practitioner, crna, nurse-midwife, clinical-nurse-specialist | 4 | 0 | NCSBN releases 2021-2024; 2026-04-29 roundtable transcript |
| PA | PA Licensure Compact | PracticePrivilege | physician-assistant | 29 | 0 | newsletter 2026-08-28 |
| PSYPACT | Psychology Interjurisdictional Compact | PracticePrivilege | psyd | 44 | 42 | map page metadata 2025-04-23; news to 2026-07-01 |
| COUNSELING | Counseling Compact | PracticePrivilege | lpc, lcpc, lmhc | 40 | 3 | no date on page; footer 2026 |
| ASLP | Audiology and Speech-Language Pathology Interstate Compact | PracticePrivilege | audiologist | 37 | 4 | home page note 2026-05-28; page modified 2026-08-04 |
| PT | Physical Therapy Compact | PracticePrivilege | none (PT/PTA absent) | 41 | 38 | no date on page; footer 2026 |
| DDHC | Dentist and Dental Hygienist Compact | PracticePrivilege | dds, dmd, dental-hygienist | 13 | 0 | latest news item 2026-05-14 |
| SW | Social Work Licensure Compact | MultistateLicense | lcsw, lmsw | 33 | 0 | jurisdictions page modified 2026-09-29 |

Important: `imlcc.org` (with `.org`) is NOT the Commission. It is an unrelated casino-affiliate site. The official IMLCC site is `https://imlcc.com/` (confirmed by the Commission's own footer note). Do not link `.org`.

## IMLC

- **Kind:** ExpeditedLicense. A Letter of Qualification is issued through a state of principal license (SPL); each state still issues its own full license.
- **Disciplines:** physician (MD and DO).
- **Official URL:** https://imlcc.com/
- **Source URLs:** member map PDF https://imlcc.com/wp-content/uploads/2026/03/Map-Handout-2026-Final.pdf (marked "current as of March 2026"); home page https://imlcc.com/ ("Updated October 5, 2026, with information as of September 30, 2026"; 44 member states plus DC and Guam); https://imlcc.com/participating-states/ (map is an image, page modified 2021-08-20).
- **Members and status:**
  - Issuing, SPL (40, March 2026 map): AL AZ CO CT DC DE FL GA GU IA ID IL IN KS KY LA MD ME MI MN MO MS MT NC ND NE NH NJ NV OH OK PA SD TN TX UT WA WI WV WY.
  - Issuing, SPL from 2026-10-12: AR (home page; March map listed it as implementation in process).
  - Issuing, non-SPL licenses only: HI, VT.
  - Implementing (passed, implementation in process): AK, NM, RI.
  - Not members: CA, NY (legislation introduced), OR, PR, SC, VA, VI, MP. MA appeared as "pending" in March and is not in the October legend.
- **Practice limits:** none beyond state-by-state licensing; physicians must hold a full license in an SPL state and still receive a separate license in each state. Fees and processing are per state.
- **Open questions:**
  - The October map itself is an image on the site; the state list is the March 2026 PDF plus the October home-page deltas (AR, AK, NM, RI). Re-check the map before launch.
  - Go-live dates for AK, NM, RI are not published on the page.
  - Mixed implementation (MD board as SPL, DO board non-SPL) is a legend category, but no state was named under it.

## NLC

- **Kind:** MultistateLicense (one license from the primary state of residence, valid in all implemented member states).
- **Disciplines:** RN and LPN/VN. TaxonomyData has no RN or LPN discipline, so no rows go in `licensure_compact_disciplines.csv`.
- **Official URL:** https://www.nursecompact.com/
- **Source URL:** https://www.nursecompact.com/files/NLC_Map.pdf (home page says 43 jurisdictions; the PDF footer reads "Revised: Sept. 6, 2023" but lists implementation dates through 2025-10-01 and the PDF metadata creation date is 2026-08-05).
- **Members (43):** 40 implemented with dates (AL 2020-01-01, CT 2025-10-01, PA 2025-07-07, WA 2024-01-31, RI 2024-01-08, OH 2023-01-01, NJ 2021-11-15, VT 2022-02-01, IN 2020-07-01, KS and LA 2019-07-01, and 2018-01-19 for the original states); Guam is partial (Implementing: nurses with a compact license may practise there but none is issued); MA and VI are enacted, awaiting implementation (Enacted).
- **Not in the compact:** CA, NY, OR, MN, IL, NV, HI, AK, MI and others.
- **Practice limits:** none stated on the map; practice must follow the law of the state where the patient is.
- **Open questions:** nothing in this plan's discipline list uses the NLC, so it will not affect any route until RN/LPN are added to TaxonomyData. The PDF footer date does not match its content; treat it as current only as of its metadata date.

## APRN Compact

- **Kind:** MultistateLicense (planned one multistate APRN license). Not operating.
- **Disciplines mapped:** nurse-practitioner, crna, nurse-midwife, clinical-nurse-specialist. (`dnp` and `dnap` are degrees, not roles, and were not mapped.)
- **Official URL:** https://www.aprncompact.com/ (lists no states).
- **Source URLs:** NCSBN releases: ND signed 2021-03-09 and DE signed 2021-08-04 https://www.ncsbn.org/news/delaware-enacts-advanced-practice-registered-nurse-aprn-compact ; UT 2022-03-24 https://www.ncsbn.org/news/utah-enacts-advanced-practice-registered-nurse-aprn-compact ; SD 2024-02-05 https://www.ncsbn.org/news/south-dakota-enacts-aprn-compact . 2026 APRN Roundtable (2026-04-29) transcript: NCSBN's board has directed staff to redesign the APRN compact.
- **Members (Enacted):** ND, DE, UT, SD. It needs seven enacting states to activate; none issues anything.
- **Practice limits:** none yet defined in operation.
- **Open questions:** no official page was found that lists the current enacted states, so enactments after February 2024 would be missed. Because of the redesign the final model may differ. Treat as "coming", never as a route.

## PA Licensure Compact

- **Kind:** PracticePrivilege. **Discipline:** physician-assistant.
- **Official URL:** https://www.pacompact.org/
- **Source URL:** https://www.pacompact.org/news/ (newsletter published 2026-08-28; 29 member states). FAQ: "projected that compact privileges will be available in early 2027". Newsletter: "No states are actively issuing privileges yet." Home-page footer says 2025 and is older than the newsletter.
- **Members (29, all Enacted):** AL AK AZ AR CO CT DE IA KS ME MI MN MO MT NE NH NJ NC ND OH OK RI SD TN UT VA WA WV WI, each with its effective date (see CSV). Legislation pending in MA and PA.
- **Practice limits:** privilege per state; follow the practice state's laws; fees not yet set; jurisprudence exams where the state requires them.
- **Open questions:** privilege fee and go-live date depend on a data system the Commission projects for early 2027.

## PSYPACT

- **Kind:** PracticePrivilege. **Discipline:** psyd only. `phd` is a generic degree slug, not a psychologist role, and was not mapped.
- **Official URL:** https://psypact.gov/
- **Source URLs:** https://psypact.gov/page/psypactmap (page metadata date 2025-04-23, so it predates later changes); https://psypact.gov/news/ (2026-07-01 item: Iowa passed PSYPACT legislation, effective one year later).
- **Members:** 42 listed as enacted and effective (stored as Issuing): AL AZ AR CO MP CT DE DC FL GA ID IL IN KS KY ME MD MI MN MS MO NE NV NH NJ NC ND OH OK PA RI SC SD TN TX UT VT VA WA WV WI WY. Enacted, not yet effective: MT (HB 241, effective date TBD), IA (2026). Introduced or not participating: HI, MA, NY, CA, and others.
- **Practice limits:** telepsychology requires the Authority to Practice Interjurisdictional Telepsychology (APIT) and an E.Passport; the psychologist must be physically in the declared home state and the client in a PSYPACT state. Temporary in-person practice needs a Temporary Authorization to Practice (TAP). The annual day limit was not found on the pages fetched.
- **Open questions:** the map page is 18 months old, so MT may be effective now; the map does not say which states are currently issuing authorizations, so "effective" is stored as Issuing. The TAP day limit needs confirming.

## Counseling Compact

- **Kind:** PracticePrivilege. **Disciplines:** lpc, lcpc, lmhc (professional counselors licensed to diagnose and treat independently; LMFT is not covered; no LPCC slug exists).
- **Official URL:** https://counselingcompact.org/ ; **Source URL:** https://counselingcompact.org/map/ (no page date; footer 2026).
- **Members (40):** AL AZ AR CO CT DE DC FL GA IN IA KS KY LA ME MN MD MS MO MT NE NV NH NJ NC ND OH OK PA RI SC SD TN UT VT VA WA WV WI WY.
- **Issuing (3):** AZ, MN, OH. Only AZ-licensed LPCs living in AZ can apply for MN; MN-licensed LPCCs living in MN for AZ; OH-licensed LPCCs living in OH for AZ and MN. Privilege fee shown on the site: $55 total.
- **Practice limits:** licensee must live in the home state; recent graduates still under supervision are not eligible.
- **Open questions:** which other states go live next; the $55 total may be per privilege or per application.

## ASLP-IC

- **Kind:** PracticePrivilege. **Discipline:** audiologist (speech-language pathology is covered by the compact but has no TaxonomyData slug).
- **Official URL:** https://aslpcompact.com/ ; **Source URLs:** https://aslpcompact.com/ and https://aslpcompact.com/compact-map/ (map data embedded in the page; home page modified 2026-08-04; note on page dated 2026-05-28).
- **Members (37, 36 states and VI):** Issuing: LA OH TN WV (TN since 2026-05-28). Enacted: AL AK AZ AR CO DE FL GA ID IN IA KS KY ME MD MN MS MO MT NE NV NH NC OK RI SC UT VT VA WA WI WY VI. Active legislation: MI NJ PA; introduced in NY.
- **Practice limits:** practice occurs in the state where the client is; privilege per state; state fees and jurisprudence requirements in a PDF on the home page.
- **Open questions:** the map page is a script-built widget; its counts (33 enacted-not-issuing, 4 issuing) match the lists above.

## Physical Therapy Compact

- **Kind:** PracticePrivilege. **Disciplines:** PT and PTA. TaxonomyData has no physical therapy discipline, so no discipline rows.
- **Official URL:** https://ptcompact.org/ ; **Source URL:** https://ptcompact.org/compact-map/ (no page date; footer 2026).
- **Members:** 38 actively issuing and accepting privileges: AL AK AZ AR CO CT DE DC GA IN IA KS KY LA MD MS MO MT NE NV NH NJ NC ND OH OK OR PA SC SD TN TX UT VT VA WA WV WI. Enacted, not yet issuing: ME, MI, RI. Introduced: IL, MA.
- **Practice limits:** privileges are tied to the home-state license, bought per state, and subject to any state jurisprudence exam.
- **Open questions:** none for status; add a PT discipline before the data can be used.

## DDHC

- **Kind:** PracticePrivilege. **Disciplines:** dds, dmd, dental-hygienist.
- **Official URL:** https://ddhcompact.org/ ; **Source URL:** https://ddhcompact.org/compact-map/ (no page date; latest news item 2026-05-14: Oklahoma became the thirteenth state).
- **Members (13, Enacted):** AR CO IA KS ME MN NE OH OK TN VA WA WI. The compact has reached activation, but privileges are not issued; the Commission expects 18 to 24 months of implementation.
- **Open questions:** a lawsuit against Virginia's enactment (Archer v. Virginia Board of Dentistry) was dismissed and appealed per a March 2025 news item; outcome not checked.

## Social Work Compact

- **Kind:** MultistateLicense (the compact site refers to multistate licenses). **Disciplines:** lcsw, lmsw.
- **Official URL:** https://swcompact.org/ ; **Source URLs:** https://swcompact.org/ and https://swcompact.org/compact-jurisdictions/ (modified 2026-09-29).
- **Members (33, Enacted):** AK AL AZ AR CO CT DE GA IA KS KY LA ME MD MN MS MO NE NH NJ NC ND OH OK RI SD TN UT VT VA WA WI WV. Activation reached; multistate licenses not yet issued, with 12 to 24 months of implementation expected.
- **Open questions:** the map itself is an embedded chart; the jurisdictions page list was used.

## TaxonomyData findings

`src/Nullref.LocumTenens.MockData/TaxonomyData.cs`

- Discipline slugs (34), lines 32-67: physician, nurse-practitioner, physician-assistant, crna, anesthesiologist-assistant, dnp, nurse-midwife, clinical-nurse-specialist, dnap, psyd, phd, lcsw, lmsw, lpc, lcpc, lmhc, lmft, bcba, audiologist, dds, dmd, dental-hygienist, podiatrist, medical-physicist, dosimetrist, perfusionist, surgical-first-assistant, clinical-assistant, pathologists-assistant, edd, scd, qmp, student, other.
- No RN, LPN, DO, PT/PTA, SLP or dedicated psychologist (PhD) discipline exists. NLC and the PT Compact have no covered discipline; the other compacts map only to the slugs above.
- States, lines 87-148: 59 rows (not 60): 50 states, DC, 5 territories (AS GU MP PR VI) and 3 Armed Forces designations (AA AE AP). Slugs are hyphenated lower-case names (`new-hampshire`, `district-of-columbia`). 51 have `IsJobLocation = true`.
- Requirement-state selection: seeded job counts per state cannot be derived without running the seeder, because facilities are placed on states at random (`MockDataSeeder.cs` lines 560-580, 893-925). The ten most populous states were used instead: CA TX FL NY PA IL OH GA NC MI. Disciplines used: physician, nurse-practitioner, crna. RN was dropped because TaxonomyData has no RN discipline.

## State requirements (30 rows)

Rows exist for each of the ten states and three disciplines. Figures are filled only where a board page published them; blanks mean "not found, see the board".

| State | Physician | NP | CRNA |
|---|---|---|---|
| CA | $674 (includes $49 fingerprint fee); 59-day average to initial review | $500; temp $150 | $500; temp $150 |
| TX | $867 (includes jurisprudence exam); 51-day statutory average | not retrievable (robots.txt) | not retrievable |
| FL | $350 (+ $355 license fee) | $110 | $110 |
| NY | $735 | $85 | no separate credential found |
| PA | $35 ($85 non-accredited school) | $100 ($140 out of state) | $103 |
| IL | $500; temporary license exists | blank | blank |
| OH | about 60 days typical; fee not found | blank | blank |
| GA | $500 | $75 | $75 |
| NC | $550 from 2026-10-01; 81-day average | $100 | blank |
| MI | blank (only a 2021 figure found, not used) | blank | blank |

Open items: Texas Board of Nursing blocks automated access and has a certificate chain that did not validate, so its fees were not fetched; Ohio, Illinois and Michigan nursing fees were not found; processing times for most nursing boards are not published as a range; the three yes/no columns (temporary license, jurisprudence exam, fingerprints) are nullable. A flag a board page did not state is left blank and the row's Notes say "Not verified, left blank". Only TX physician has all three confirmed true; CA/FL/PA/OH/GA/NC physician rows confirm fingerprints; IL physician and CA NP/CRNA confirm a temporary license.

## Other checks (no code changed)

See the final report for file and line references on the clinician home state, the `licensing` slug and reserved URL segments.
