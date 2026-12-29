# AGENTS.md

## What this is

Unit tests for `Nullref.LocumTenens.DataStorage.Services.Core`, plus the small
`Nullref.LocumTenens.Infrastructure` helpers, which are not worth a tenth project of their own.

`TestBase` builds the in-memory context, the resolvers and the service configuration directly.
`Nullref.Common.Testing` is pinned in `Directory.Packages.props` but not referenced yet; moving
the fixture onto it is future work, not something half-done here.

## Layout

```
TestBase.cs                     In-memory DataContext + ServiceConfiguration + resolvers + fixture lookups
TestDoubles.cs                  FakeLocationLookupService, FakeNotificationService, FakePasswordResetDelivery, FakeResumeParser
Resolvers/ResolversTests.cs     One class covering all five resolvers
Infrastructure/InfrastructureTests.cs   SeoSlug, JobReferenceIdGenerator, PasswordHasher, PasswordPolicy, TokenService
Features/<Feature>/Services/    One *ServiceTests.cs per service, mirroring the source layout
Features/<Feature>/Utilities/   Tests for pure helpers (ProfileCompleteness, GeoDistance, LicensePlannerEngine, RateStatistics, PayCalculator)
```

Rate Benchmarks: 77 tests in `Features/RateBenchmark/` (RateStatistics, PayCalculator, RateSnapshotService, RateBenchmarkService), all
passing; `RateBenchmarkTestBase` deactivates the fixture's jobs so counts are exact. The in-memory provider means aggregates are
computed in C#, so SQL translation of the snapshot job is not covered. `ResolversTests` pins the nullable-id recursion bug.

License Planner: 72 new tests, unrun (no .NET SDK where they were written), in two new classes not
included in the counts below. `Features/LicensePlanner/Utilities/LicensePlannerEngineTests` is 43
(31 facts plus 12 theory cases): the pure engine with no database, one test per path plus the
Issuing-only, home-state, preference-order, missing-requirement and AsOfDate rules.
`Features/LicensePlanner/Services/LicensePlannerServiceTests` is 29: `Evaluate`, `GetCompacts`,
`GetRequirement` and `GetMine` over the in-memory context. They build their own compacts, members and
requirement rows (the constructor first clears any a seed added) and take the real disciplines and
states from `SeedMinimal`. `LicensePathCalculator` (job and applicant hooks) has no tests yet.
When they have been run, replace the figure here with the real result.

Suite size: 25 classes, **371 pass and three are skipped** as last run. One skip is
`JobServiceTests.Get_FiltersByCity_CaseInsensitively` ("Collate does not work in tests": the
in-memory provider has no collations). The other two were **known bugs pinned as skipped tests**;
both are now fixed in code and un-skipped (2026-10-25), **but not yet run** (no .NET SDK in the
session that fixed them) — expect 373 pass and one skip once confirmed:

- `PasswordServiceTests.Reset_ARevokedInvitation_CanNoLongerBeRedeemed` — fixed:
  `FacilityUserService.Delete` no longer returns early for an inactive seat, so it always retires the
  seat's outstanding tokens and a revoked pending invitation can no longer be redeemed.
- `FacilityUserServiceTests.UpdateRole_TheOnlySeatCannotDemoteItselfOutOfAdmin` — fixed:
  `EnsureFacilityKeepsAnAdmin` takes `seatRemains: true` from `UpdateRole`, so a role change that
  would leave the facility with no active Admin is refused even when no other seat exists.

## The fixture

`TestBase` gives every test a **fresh** in-memory `DataContext` — a unique database name per
test, since xUnit constructs a new test class instance per case. The fixture seeds the real
taxonomy via `MockDataSeeder.SeedMinimal` (disciplines, regions, states, job types, specialties —
no facilities, clinicians, jobs or activity), then builds exactly one facility, one facility user,
one clinician and ten jobs for that facility. That is enough for every test to start from: no
unit test runs the full demo-scale seed.

**Use the real taxonomy; do not hand-build fixture data that duplicates it.** Nearly every query
in this layer joins three or four taxonomy tables and then sorts or facets the result, so
`SeedMinimal` seeds the real disciplines, specialties, states and regions rather than a two-row
stand-in. Facilities, clinicians, jobs, applications, saved jobs and conversations are cheap
enough to build per test and are exactly what varies from one test to the next, so they are not
seeded up front.

**A test that needs more than the base fixture builds it itself**, with the helpers on
`TestBase`:

- `AddFacility(name)` — a second facility, for ownership tests.
- `AddFacilityUser(facilityId, email)` — a facility user (with a messaging `Party`) on a given
  facility.
- `AddClinician(email)` — another clinician.
- `AddJob(facilityId, ...)` — another job, with optional overrides for title, specialty,
  discipline, active/deleted/featured/telehealth flags. It is created `Status = Published`,
  because a `Draft` (the enum's zero value) is invisible to every public read — a test that
  needs a draft sets it on the row.
- `AddApplication(clinicianId, jobId, status, isWithdrawn, isArchived, text)` — a job application.
- `AddSavedJob(clinicianId, jobId)` — a saved-job row.

Do not add a second base fixture or grow the constructor's default dataset for one test's sake —
call the builder above instead. A test needing a particular state on an existing row (a deleted
job, a withdrawn application) still mutates it directly, the same as before —
`JobServiceTests.Get_ExcludesDeletedJobs` is the pattern.

`TestBase` clears the change tracker after building the fixture. Building it tracks every row it
creates, and leaving them tracked lets a test read a stale in-memory graph instead of what the
query actually returns — the single most misleading way for an EF test to pass.

## Conventions

- Derive from `TestBase`, take `ITestOutputHelper` in the constructor.
- Build the service under test with `GetService<T>(...)`, which passes `serviceConfiguration`
  as the first constructor argument and then whatever you pass, in order. It does **not** fill in
  the rest: when a service gains a constructor dependency, every `GetService<ThatService>(...)`
  call must pass it, or `Activator.CreateInstance` throws `MissingMethodException` at runtime —
  which is how most of the 44 tests that were failing before this fixture broke. Pass the fakes from
  `TestDoubles.cs`, never a `null`, since services `ThrowIfArgumentNull` their dependencies.

  | Service | Arguments after `serviceConfiguration` |
  |---|---|
  | `ClinicianService` | `tokenService`, `GetService<MessageService>()` |
  | `FacilityUserService` | `new FakeNotificationService()`, `tokenService`, `new FakePasswordResetDelivery()` |
  | `JobService` | `new FakeLocationLookupService()` |
  | `JobApplicationService` | `GetService<MessageService>()` |
  | `SavedSearchService` | `new FakeNotificationService()`, `GetService<JobService>(new FakeLocationLookupService())` |
  | `PasswordService` | `new FakePasswordResetDelivery()` |
  | `ClinicianDocumentService` | `new FakeResumeParser()` |
  | `InterviewService`, `OfferService` | `new FakeNotificationService()` |
  | `JobTemplateService` | `GetService<JobService>(new FakeLocationLookupService())` |
  | `FacilityService`, `MessageService`, `StaticDataService`, `ClinicianCredentialService`, `DeviceTokenService`, `NewsService`, `HiringAnalyticsService` | none |
- `serviceConfiguration`'s constructor arguments, in order: `context`, `NullLoggerFactory.Instance`,
  the user context, `new NoCacheProvider()`, `dateService`, then the five resolvers. `dateService`
  is a real `DateService`; replace its `Function` to pin "now" for a time-dependent test.
- The fakes record what they were asked to do (`FakeNotificationService.ToClinicians`,
  `FakePasswordResetDelivery.ResetTokens`/`Invitations`, `FakeLocationLookupService.Requested`)
  and `FakeLocationLookupService` resolves only what you put in `Known` — anything else is
  `null`, the same as an unreachable GeoLocation service.
- `SignInAs(userId)` / `SignOut()` set the caller. Services never take a caller as an argument;
  they read `IUserContextService.UserId`, which `UserContextMiddleware` populates in a real
  request, so this is the unit-test equivalent of arriving with that account's bearer token.
- `TestBase.tokenService` is a **real** `TokenService` over a test-only `JwtSettings`, not a mock.
  A mock would prove the call happened; the real one proves the token parses and carries the role
  claim the API's `[Authorize(Roles = …)]` filters read. The signing key must be at least 256
  bits of UTF-8 — anything shorter throws inside `SymmetricSecurityKey`'s constructor.
- `serviceConfiguration.LocalCache` is a `NoCacheProvider`. Tests touching the query-count cache
  assert the calls do not throw rather than asserting persistence, since a no-op provider never
  stores anything.
- The resolvers are protected fields, so a test can both drive assertions through them and pass
  known ids and slugs into the service under test.
- **The fixture's `FacilityUser` is a `Recruiter`**, the entity's default role, not an Admin.
  It can write jobs, interviews, offers and templates but cannot invite, re-role or remove seats.
  A test that needs an Admin or a Viewer adds a seat with `AddFacilityUser` and sets `Role`
  (the `AddSeat`/`AddAdmin` helpers in the hiring-workflow and seat tests are the pattern).
- `FakeResumeParser.Next` decides what the next parse returns (null = the parser gave up) and
  `Throw` makes it throw — the two failure modes `ClinicianDocumentService` must survive. The real
  Docuparse engine is never run in this suite.
- `CreatedTimestamp` has a protected setter on the audit base; to back-date a row write it through
  `context.Entry(row).Property(x => x.CreatedTimestamp).CurrentValue`.
- `TestBase` exposes the default fixture rows — `Facility`, `FacilityUser`, `Clinician`, `Jobs`
  (the ten default jobs) — plus the builders listed above, because building the same
  "one more facility" or "one more application" setup inline each time is how one of them ends up
  subtly wrong.

## What not to assert

- **Never a literal job total** beyond what the test itself created. Assert against
  `context.Job.Count(...)`.
- **Never a literal reference id**, and never derive a "next" one. `JobReferenceIdGenerator`
  draws random 8-character `[A-Z0-9]` codes — pull a real one out of the context or off the row you created.
- **Never assume another test's data is present.** Every test starts from the same one
  facility/user/clinician/ten-jobs fixture; anything beyond that must be created in the test that
  needs it.
- On the facility dashboard, note that `TotalApplicationCount` includes archived and withdrawn
  rows while `StatusCounts` covers only the live ones, so the five stage counts do **not** sum to
  the total. That is correct — the board shows live applications only.

## The five stages

`JobApplicationServiceTests.Pipeline_HasExactlyFiveStages_InOrder` is a guard on the requirement
itself, not on any code path. If someone adds `Rejected` or `Withdrawn` to the enum, it fails
before any UI has been built against it. Several other tests in that class exist for the same
reason — that a withdrawn application is frozen, that archiving preserves the stage, that a null
`FacilityNote` leaves the note alone and an empty one clears it. Treat them as documentation of
decisions rather than as tests of implementation details.

## Known gaps / verification status

- Green on Linux with SDK 10.0.401: 371 pass, 3 skipped (2026-09-28). Not run on the Windows host.
- Everything here is the in-memory provider, so nothing in this project proves collation-dependent
  search (`WhereContainsCi`), the `calc_distance` radius search, jsonb mapping or foreign-key
  behavior on PostgreSQL.
- Every service in Services.Core now has a test class. The two `ClinicianDocumentServiceTests`
  regression guards (edited licenses surviving a re-parse; a second upload not duplicating the
  first parse) were checked by reverting the 2026-09-27 fixes and watching them fail.
- The controllers for interviews, offers, templates, credentials, analytics, notifications and
  news still have no integration tests in `WebsiteApi.Tests`; routing, role gates and model
  binding for those endpoints are unproven.
