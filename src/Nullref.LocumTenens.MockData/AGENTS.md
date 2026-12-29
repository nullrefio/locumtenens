# AGENTS.md

## What this is

`MockDataSeeder` and `TaxonomyData` — the demo dataset, and the only place in the solution that
generates synthetic rows. Every other project assumes the database holds real data.

This is a **class library only**: no `OutputType`, no `appsettings*.json`, no `Main`. The console
app that points it at a real PostgreSQL database is
`Nullref.LocumTenens.MockData.TestHarness`.

## Layout

```
TaxonomyData.cs             The 34 disciplines, 257 specialties, 59 states, 6 regions, 3 job types
MockDataSeeder.cs           Seed() and everything it calls
MockDataSeeder.Content.cs   The prose: titles, summaries, requirements, highlights, message bodies,
                             and _newsArticles — the News page's press releases
MockDataSeeder.RateBenchmarks.cs AddGsaPerDiemRates (GSA CSV, idempotent upsert) and AddRateSnapshotHistory (see "Rate Benchmarks")
Resources/RateBenchmarks/*.csv  GSA per diem, FY2027 (embedded resource)
MockDataSeeder.Licensing.cs     AddLicensing: loads the licensing CSVs (see "Licensing")
MockDataSeeder.LicensingDemo.cs The hand-picked License Planner demo clinicians
LicensingCsv.cs             Small RFC 4180 CSV reader used by AddLicensing
Resources/Licensing/*.csv   Curated compact, member and state-requirement data
```

## The rules

**Everything is deterministic.** One seeded mulberry32 generator (seed `20260903`), a fixed base
date, and no `Random.Shared` or `DateTime.UtcNow` anywhere in a seeding path. A reseeded database
has the same content — **including the job reference ids, and therefore including every job
detail URL.** Guid primary keys are not seeded (`Guid.NewGuid()` in the entities) and change on every
reseed, so id-based URLs and stored tokens do not survive one. A demo whose links change every time it is rebuilt cannot be written down. If you
add a generator, thread the existing `rng` through it.

**The catalog is demand-weighted, not a flat matrix.** Each specialty's share is its
`DemandWeight` × `jobsPerWeightUnit`, so Family Practice carries roughly thirty times the
postings of Aerospace Medicine. Total weight across the 257 specialties is 831, so the console
app's default of 25 produces 20,775 jobs and 1 produces 831. The test suites seed far less:
`smallTest` keeps only two specialties (2 jobs) and `SeedMinimal` seeds no jobs. Seeding an equal number
per (facility, specialty) pair is the tell that gives a demo away the moment anyone sorts a
result list or looks at two specialty pages in a row.

**The activity layer is not decoration.** Applications spread across all five stages — and, behind
them, interview rounds with their proposed times, offers, saved jobs, saved searches and live
message threads. Without them a facility user lands on an empty inbox and a clinician on an empty
dashboard, which reads as broken rather than as new. It is bounded by a per-facility job count
rather than by a percentage of the catalog, so its cost does not scale with catalog size.

**`RebaseTimestampsToToday` runs last**, shifting everything relative to the real current date,
so a database seeded months from now still shows jobs posted "3 days ago" rather than a catalog
that is visibly stale. **Every new dated column has to be added to it.** The pass now also moves
`Job.FilledDate`, the interview rows and their slots, the offer rows, license start/expiry/verified
dates, reference request and response dates, `JobTemplate.LastUsedTimestamp`, the seat
invited/accepted/last-login stamps, `PasswordResetToken.ExpiresAt` and `DeviceToken.LastSeenTimestamp`.
A column left out of it is a column that silently drifts a day further into the past for every day
between now and the reseed: an interview proposed for "next Tuesday" becomes an invitation to a
date that has gone by, and `InterviewService`'s own upcoming query then filters it straight back
out again.

**The `~` counts below are unmeasured.** The interview, offer, template, credential and
device-token seeding was written without a .NET SDK, so every count marked `~` was worked out by
hand from the draw weights. The code has since run (the September 2026 e2e runs seeded through the
TestHarness), but nobody has recorded the real counts — seed once and check them.

## Compensation

`CompensationBand` returns an hourly band per discipline, widened by the specialty's demand
weight. Two things about it have been wrong once already and are worth not repeating:

1. **The band comes from the job's own discipline, not from its specialty's primary
   discipline.** Reading `Specialty.DisciplineId` inside the job loop quoted NP jobs in Family
   Practice at physician rates. The discipline is drawn per job; compute the band from that draw.
2. **Permanent salaries are not the hourly rate times 2,000.** They are drawn from the lower 60%
   of the band and then discounted against the locums premium (`× 0.62`), because a locums rate
   carries a premium a salary does not. Without that, permanent Child & Adolescent Psychiatry
   came out at $505,000–$595,000.

Physician bands are split on `SpecialtyFlags.AdvancedPractice` — a flat band overstated primary
care badly.

Sanity figures the current settings produce, worth re-checking after any change here: Family
Practice Physician $220–235k permanent and an NP around $105k; Hospitalist $215–245k;
Neurosurgery $260–315k; LCSW $75–95k; Anesthesiology Physician $305–390k and a CAA around $180k.

## Accounts

60 facilities with 1–3 users each (~122 seats, and four at the first facility — see "Seats"), 120
clinicians. Logins are `clinician1@test.com` …
`clinician120@test.com` and `facility1@test.com` … , password `test` for all of them. These
credentials are shown in the website's UI only behind `import.meta.env.DEV`.

`AddJobs` never picks a state directly — it picks a random facility and inherits that facility's
`StateId`, so a job-location state with zero facilities can never show a job, at any catalog size.
24 facilities scattered uniformly at random across the 51 job-location states routinely left a
third-plus of them empty (visible on the location directory and footer as a dead "0"), and because
the RNG is seeded it was the *same* states every reseed, not noise that would eventually average
out. `AddFacilities` now shuffles the full job-location list with the seeded RNG and assigns one
state per facility off the front of that shuffle before any facility count beyond 51 falls back to
the old uniform `Pick` — so every state is guaranteed at least one facility, and the shuffle (not
`TaxonomyData`'s declaration order) is what keeps a fixed handful of states from always being
"first in line". `FacilityCount` was raised from 24 to 60 to comfortably clear the 51-state floor
with room for a few states to carry more than one facility. If `TaxonomyData.States` ever gains
job-location states, `FacilityCount` needs to stay above that count for the guarantee to hold.

`BackfillFacilityUserParties` runs even on an already-seeded database. It heals the one thing
whose absence silently breaks messaging for every clinician — a facility user with no `Party`
row is unaddressable, so applying to their facility's job creates an application and no thread.

## Seats

`facility1@test.com` — the first seat of the first facility — is also the demo's **site admin**
(`IsSiteAdmin`), the only way into the Admin > HireHub screen in a seeded database.

Every facility's **first** seat is the `Admin` — it is the account the facility signed up with, so
it alone carries no `InvitedTimestamp`, and it is the seat `AddActivity` uses as the recruiter on
every conversation. The rest are drawn across `Recruiter`, `Recruiter`, `HiringManager`, `Viewer`
(recruiter twice because that is the role the invitation form defaults to, and a demo where
read-only viewers are as common as recruiters misrepresents these accounts). The **first facility**
carries one seat of every role, so the seat screen has a guaranteed complete example; leaving that
to the draw means the four-role case might not exist in a given dataset at all. The showcase is
skipped when there is only one facility, because the `smallTest` fixture seeds exactly one and has
to stay minimal.

~12% of invited seats are left **pending** — `IsActive = false`, `AcceptedTimestamp = null`, and a
`PasswordResetToken` with `IsInvitation = true` beside them (~7 rows at 60 facilities). Those seats
are invited 1–30 days back and their token expires seven days after that, matching
`FacilityUserService.InviteTokenLifetime`, so roughly three in four have lapsed — which is the
honest proportion, and a lapsed invitation is exactly what an admin needs to be able to see and
chase. The raw token is `seeded-invitation-<email>`; it is derivable on purpose, because an
invitation nobody can redeem demonstrates half the flow.

## Job status, coordinates and ZIPs

`DrawJobStatus` puts **88% of the catalog on `Published`** and spreads the rest across `Draft`
(~3.5%), `Paused` (~3%), `Filled` (~3.7%) and `Closed` (~1.8%). The public board has to stay the
catalog — holding a tenth of it back makes every count on every page wrong by a tenth — but a
facility board where every row says the same word, and an analytics status chart that is one bar,
demonstrate nothing. `Job.Status` **must be set explicitly on every row**: the column's own default
is `Draft`.

Filled and closed postings are dated back further (45–180 and 30–150 days) than the 0–45 day window
the live board draws from, because time-to-fill is otherwise bounded by how recently the posting
went up and the whole metric collapses toward a fortnight. `DrawTimeToFillDays` squares a uniform
draw, putting the median around five weeks with a tail past three months; a uniform draw would make
the analytics page's median and mean agree, and two identical numbers side by side is the tell that
neither came from anything real. A `Draft` posting has a `ViewCount` of zero and is never
`IsFeatured` — nobody has seen it.

**Coordinates and ZIPs are seeded approximations.** `SeededCoordinates` takes a hand-written
per-state centroid and jitters it by about a third of a degree from the generator, and builds the
ZIP from a per-state prefix plus two digits. A real posting's coordinates come from the GeoLocation
ApiGateway on every write (`JobService.ResolveJobCoordinates`, ZIP first and city plus state as the
fallback) and **the two are not expected to agree** — this project has no network and has to produce
the same database twice. All they have to get right is the thing the radius facet needs: a pin
somewhere plausible inside the right state.

## Interviews and offers

Applications that reached `Interviewing`, `Offer` or `Hired` carry interview rounds (~1,600 rounds,
~5,600 slots), and applications at `Offer` or `Hired` carry offers (~555). **LocumTenens has five
application stages and no others** — rejection and withdrawal are exits, not stages.

Rounds before the last, and every round on an application that has since reached an offer, are
`Completed`: an application does not get past a round that was declined. That leaves the last round
of an application still at `Interviewing` as the only place the other six `InterviewStatusConstants` values
can honestly appear, and `DrawInterviewStatus` covers all seven there.

Each round's times are laid out **around an anchor and its creation date read back off the earliest
of them**, forwards for an open round and backwards for one that has already happened. Laying them
out forwards from the creation date instead is how the last of five slots lands a fortnight from now
on an interview marked `Completed`. Only `Confirmed`, `Completed` and `NoShow` have a
`ScheduledStart` and a selected slot; a rescheduled round clears both, exactly as
`InterviewService.Reschedule` does.

Offers are dated **backwards from the base date** and then clamped forwards past the application,
because what a demo needs from an offer is its relationship to *now*: a live one expiring on Friday,
a lapsed one that ran out a fortnight ago. A hired application carries exactly one `Accepted` offer
(a quarter of them carry a declined first offer in front of it, which is the only way a revised
offer shows up); everything else is drawn across `Draft`/`Extended`/`Declined`/`Rescinded`/`Expired`.
`FillJobIfHired` then stamps the posting `Filled` once the accepted offers reach its
`OpenPositions`, mirroring `OfferService.FillJobIfPositionsExhausted` — a posting still collecting
applications for a job somebody has already started is a state the API cannot reach.

Two things in `AddActivity` changed shape when postings gained a status, and both matter:

- The dozen postings per facility that carry applicants are now taken **ordered by reference id and
  excluding drafts**, not oldest-first. Oldest-first stopped being a sample the moment filled and
  closed postings were dated months back — it would have handed almost the whole activity layer to
  postings nobody can be hired into. A draft has never been visible to a clinician, so an
  application to one is a row the platform cannot produce.
- An application is dated **from its posting** rather than from the base date, so it can never
  predate the job it is on.

`ViewCount` is written after the applicants are known (`views ≈ applicants × 9–34`, or the baseline
drawn in `AddJobs`, whichever is larger). The two are not independent: a posting nobody opened
cannot have eight applications on it, and a funnel that starts narrower than it ends is the first
thing anyone reading the analytics page spots.

`JobApplication.Source` is ~74% `Website`, then `JobAlert`, `Referral` and `Recruiter`.
**`Mobile` is deliberately never drawn** — this repo has no mobile app, nothing in the solution sets
it, and seeding a channel that does not exist would put a bar on the source chart for traffic nobody
can go and look at. The chart emits every member with its zero anyway, so the reader still sees the
channel exists.

## Templates, credentials and devices

**Job templates** (~82) go to about 55% of facilities, one to four each, and roughly one in twelve
is soft-deleted. Deliberately not every facility: a template list that is never empty teaches nobody
what the empty state looks like, and that is the screen a real facility sees on their first day.
`UseCount` is long-tailed — a night-cover template gets used every rotation and the rest were
written once. About one template in seven carries no state, which is what makes
`CreateJobFromTemplateModel`'s "the posting supplies the state" branch reachable.

**Credentials**: every seeded `ClinicianStateLicense` (~190) and `ClinicianReference` (~120) carries
`AutoGenerated = false`. These two tables are both the parsed-resume projection and the
clinician-maintained credential, and `AddClinicianDocuments` seeds a resume for about three in four
clinicians (~90) independently of the credential draw — deliberately unrelated, so a clinician with
a resume and no verified licenses, and the reverse, both exist. None of those documents are linked
back to a `ClinicianStateLicense` or `ClinicianReference` row: every row those two tables carry stays
`AutoGenerated = false`, so there are still no `AutoGenerated = true` rows in a seeded database —
linking one would assert a parse that produced it, which nothing here does. Profile completeness's
14-point "Current resume" check now scores for roughly three-quarters of clinicians instead of
topping out at 86 for everyone. Every one of those seeded resumes is the same fictitious,
clearly-marked sample PDF — `Resources/Sample_Locum_Physician_Resume.pdf`, embedded in this
assembly and loaded once via `MockDataSeeder.LoadSampleResumeBytes` — not a one-line placeholder
blob, so opening or downloading a seeded clinician's resume from either the facility or clinician
side shows a realistic document instead of a text stub. Replacing that file replaces every
clinician's seeded resume on the next reseed; it has to stay obviously a sample (banners,
placeholder name, "(sample)" tags throughout) since it is shown to demo audiences as if it were
real.

Verification is drawn **once per clinician, not once per license** (~30% of clinicians verify none
of theirs, ~25% about half, ~45% nearly all; ~88 verified licenses, ~40 responded references). That
is what spreads the completeness meter across the population: drawing per row would give nearly
every clinician one verified license and one responded reference, which is the same thing as giving
them all the same score. Licenses also draw `Expired` and `Rejected`, and an expired license gets a
past `ExpireDate` to match — `ProfileCompleteness.LoadCounts` re-applies the expiry rule on read and
will not count a license stored as `Verified` that has since lapsed.

**Device tokens** (~48): the first 20 clinicians and first 12 accepted seats get one or two each, all
`DevicePlatformConstants.Web` because this repo has no mobile app. The token is a SHA-256 digest of the
account's own email — a real one comes from the push transport, and a digest is the right shape and
length without a `Guid.NewGuid()` anywhere near a seeding path. A few are `IsActive = false`, the
state `DeviceTokenService` leaves behind when the transport reports a token gone.

## The Node mock API is gone

`Nullref.LocumTenens.Website/smoke/mock-api.mjs`, which used to mirror this seeder's RNG, banding and
prose, has been removed. The website, `smoke/`, `flows` and `e2e/` all run against the real API
seeded by this project, so there is no second implementation to keep in step.
`smoke/taxonomy.json` is still derived from `TaxonomyData.cs`.

## Prose

`MockDataSeeder.Content.cs` holds every string a human reads. Two small helpers there exist
because their absence is immediately visible: `Article()` picks "a" or "an" (the alternative
being "a ambulatory surgery center"), and the preview extraction truncates on a word boundary.

The interview, offer, reference and device-name strings added with those features are sitting at the
bottom of `MockDataSeeder.cs` instead, under a comment saying so, because `Content.cs` was outside
the change that added them. **Move them here.** `BuildDescription` also takes a nullable start date
now, so a `JobTemplate` — which has no start date, that being exactly the part of a posting that
changes between two runs of the same assignment — gets an opening sentence that names no date
rather than a placeholder somebody has to remember to replace.

## News

`_newsArticles` in `MockDataSeeder.Content.cs`, seeded by `AddNewsArticles`, holds fictional
articles that name only the made-up people on the leadership page. `AddNewsArticles` follows the same idempotent
shape as the taxonomy adders (`AddDisciplines` and friends) — safe to call on an already-seeded
database — and `Seed()` also calls it from the early-return branch that runs against an already-
populated database, so an older seeded database picks up News on its next seed run without a
manual reset. The `InitialCreate` migration creates the `news_article` table only; this
seeder is the only source of its rows. `NewsArticle.Text` is a jsonb `List<string>`, one entry
per paragraph.

## Licensing

The License Planner's reference data is seeded here, from four curated CSVs embedded in this
assembly (`Resources/Licensing/*.csv`, one `EmbeddedResource` glob in the `.csproj`):

| File | Table | Natural key |
|---|---|---|
| `licensure_compacts.csv` | `licensure_compact` | `Code` |
| `licensure_compact_disciplines.csv` | `licensure_compact_discipline` | compact + discipline slug |
| `licensure_compact_members.csv` | `licensure_compact_member` | compact + state abbreviation |
| `state_licensing_requirements.csv` | `state_licensing_requirement` | state + discipline slug |

It is the one place in this project where the data is **not synthetic**: each row is a researched
fact with `SourceUrl` and `AsOfDate`, and `docs/licensing-sources.md` records where it came from.
Edit the CSVs (and that doc) to change it; never hard-code a member state in C#.

**Format.** Header row exactly as the code expects (a different header fails the seed). Kind and
Status are the enum member names (`CompactKindConstants`, `CompactMemberStatusConstants`), dates are
`yyyy-MM-dd`, booleans `true`/`false`, blank means null (not allowed for the three requirement
booleans), and a field containing a comma, quote or line break is double-quoted with `""` for a
quote. `LicensingCsv.Parse` is a small RFC 4180 reader (no NuGet CSV dependency) and is a static,
unit-testable method.

**Loading.** `AddLicensing` (`MockDataSeeder.Licensing.cs`) runs right after the taxonomy, and also
from the "already seeded" early-return branch, so an older database picks it up on its next seed.
It is an **upsert by natural key** and never deletes: re-running refreshes changed rows, a row
removed from a CSV stays in an existing database until the database is recreated. It **fails loudly**
with `file line N: ...` on an unknown state abbreviation, discipline slug, compact code or enum value,
a duplicate key, a blank required column or an over-long value. It never skips a row. If you add a
discipline-specific row, the slug must be one in `TaxonomyData.Disciplines`.

**`smallTest`** keeps compacts `NLC` and `IMLC` and member and requirement rows for TX, FL and CO
(`_smallTestCompactCodes`, `_smallTestStateAbbrs`). Every row is still validated. `SeedMinimal`
seeds no licensing data. The small fixture's one clinician gets no demo licenses.

**Not rebased.** `RebaseTimestampsToToday` deliberately leaves `AsOfDate` and `EffectiveDate`
alone: they are real dates, and shifting them would claim a check that never happened. The demo
licenses below *are* rebased with the other `ClinicianStateLicense` dates.

**Demo accounts** (`MockDataSeeder.LicensingDemo.cs`, applied inside `AddClinicianCredentials` so
there is no parallel path): the random licenses are still drawn for them, so every other clinician's
draw is unchanged, and are then replaced by a hand-picked set. They are clinicians 1, 2 and 4;
clinician 3 is a sparse profile with no licenses and must not be used.

| Account | Credential, licenses | Home state | Shows |
|---|---|---|---|
| `clinician1@test.com` | PsyD: TX (verified), CO (held as a compact privilege, unverified) | TX | `CompactPrivilege` via PSYPACT into the other issuing states, `AlreadyLicensed` TX and CO, and "see the board" (no `psyd` requirement rows) |
| `clinician2@test.com` | Physician: FL (verified), TX (unverified) | FL | `CompactExpedited` via IMLC into member states, `StandardApplication` for non-members such as CA (with fee and time) |
| `clinician4@test.com` | NP: TX, FL, both unverified single-state | TX | `StandardApplication` everywhere else; the APRN Compact is enacted, not issuing, so it is never offered |

**`CoveredByMultistate` is not seeded for any clinician.** The taxonomy has no RN or LPN discipline,
so the Nurse Licensure Compact (the only multistate compact with issuing states) maps to no
discipline in `licensure_compact_disciplines.csv`, and the other multistate compacts (APRN, Social
Work) have no issuing state. Add the discipline to `TaxonomyData` and the NLC rows to the CSV, then
add an RN demo account here.

The sample resumes (the 75% draw) are untouched and unrelated to these licenses.

## Rate Benchmarks

`AddGsaPerDiemRates` loads `gsa_per_diem_fy2027.csv` (`StateAbbr,Destination,County,SeasonBegin,SeasonEnd,LodgingNightly,MealsDaily`;
a blank state is the Standard CONUS rate) from the real published GSA file (source URL and as-of date are in the code and in
`docs/rate-sources.md`). It runs in both the fresh and the already-seeded branches. `AddRateSnapshotHistory` runs after
`RebaseTimestampsToToday` and only when not `smallTest`: it computes today's exact snapshot with `RateStatistics`, then writes 13
weekly history points scaled by a deterministic per-cell drift. **That history is invented demo data**, not observed pay; the
site says so wherever mock data is loaded. `PurgeExistingData` deletes `PayRateSnapshot`.

## Market data

`MockDataSeeder.MarketData.cs` loads six embedded CSVs from `Resources/MarketData/` (written by
`tools/market-data/build.py` from the D:\npi downloads, with `manifest.json` carrying the counts) into the
`MarketDataSource`, `WorkforceProjection`, `OccupationWage`, `PriceParity`, `HospitalContractLaborState`,
`NursingHomeStaffingState` and `PostingsIndex` tables. Same pattern as the GSA per-diem loader: upsert by natural key,
**reference data, never rebased**, no `DateTime.UtcNow` (so no `LoadedAt`). Runs in the full seed and the
already-seeded path, not `smallTest`. Re-run the build script to refresh the aggregates; a count mismatch with the
manifest fails the loader test.

Phase 2 adds `shortage_area_county.csv` and `county_profile.csv` (ten sources in the manifest, including the GeoNames ZIP
table and the Census boundaries). **Job placement:** `PlaceAtRealZip` puts each job at a real residential ZIP in its seeded
city, population-weighted (state-wide when the city has none; the city text is never changed) and sets `CountyFips`.
It uses its own generator (`ZipPlacementSalt`), so the main sequence still sees exactly the draws it did before;
`SeededCoordinates` is still called in both places for that reason. Never add or remove a draw there without the before/after
reference-id diff described in `src/AGENTS.md`.

`MockDataSeeder.WagePay.cs` scales seeded pay by state (D5b, see `src/AGENTS.md`): pure arithmetic over the embedded `bls-oews` file, applied
right after `BuildCompensation` for jobs and templates (a multi-site template uses its facility's state). It makes no draw: never move it
before a draw or add one beside it. The pay snapshot's history is derived from today's snapshot with its own generator, so it follows the
scaled postings; its history posting counts are not stable between seeds (cell order comes from an unordered query), which predates D5b.

## Tests

No test project of its own. Both test suites seed through it — `SeedMinimal` in
`Services.Core.Tests`, `Seed(..., jobsPerWeightUnit: 1, smallTest: true)` in `WebsiteApi.Tests` —
so a seeder that throws or writes an invalid row fails them (the Debug-build
`EntityDebugValidator` in `DataContext.SaveChanges` rejects a `Guid.Empty` or unspecified-kind
`DateTime`).

## Known gaps / verification status

- Exercised only on the in-memory provider, on Linux with SDK 10.0.401, since the schema was
  re-squashed. A full seed into PostgreSQL through the TestHarness has not been re-run, and must
  follow a database recreate (see `Nullref.LocumTenens.DataStorage.Migrations/AGENTS.md`).

## Buyer tables (phase 4)
`SeedMarketData(context, logger, facilityLevel)` also loads `hospital_contract_labor.csv` (5,960 rows) and
`nursing_home_staffing.csv.gz` (57,780 rows) as `extraFiles` of their sources; `MarketDataTestBase` skips them by default. Seeder pay
uses `PayHours.HoursPerDay` (9) and `HoursPerWeek` (40): pure arithmetic, no draw, reference ids unchanged.
