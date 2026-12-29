# AGENTS.md

## What this is

`src/` holds a rebuild of **LocumTenens** as a two-sided job board: facilities post
assignments, clinicians search and apply. It is a full stack — schema, service layer, REST API,
seeded demo data and a React website — built as a demonstration of what the existing site could
be, so the whole thing is judged on whether a stranger can be dropped onto any page and find
their way.

**The governing reference is `C:\code\standards.md`** — the platform coding standard drawn from
risk-gauge, the therapy board and HireHub. Read it before changing anything structural. This file
does not repeat it; it records how this repo applies it and, under
[Where this deliberately deviates from standards.md](#where-this-deliberately-deviates-from-standardsmd),
every place it departs on purpose. **Anything else that differs from standards.md is a mistake, not
a decision** — fix it, or record it there with its reason.

The platform began as a mirror of the sister platform solution at `the sister platform's repository`
(same layer and project naming, same feature-slice layout, same Nullref packages), and was later
brought in line with standards.md, which goes further than the sister platform does (Domain.Types, MediatR/CQRS,
convention tests, generated API client). The product-level differences from the sister platform are still listed
under [Where this differs from the sister platform](#where-this-differs-from-the-sister-platform).

> **Only `Nullref.*` shared packages are used here.**

## Projects

| Project | Role |
|---|---|
| `Nullref.LocumTenens.Domain.Types` | No dependencies: every `…Constants` enum (`JobStatusConstants`, `JobApplicationStatusConstants`, …) and `DatabaseConstantValues.CollationName`. `global using Nullref.LocumTenens.Domain.Types;` is in every project's `GlobalUsings.cs` |
| `Nullref.LocumTenens.Infrastructure` | Cross-cutting, no EF dependency: `PasswordHasher` (PBKDF2), `PasswordPolicy`, `SecureToken`, `JwtSettings`, `GeoLocationSettings`, `HirehubSettings`, `SecretProtector` (AES-GCM for the stored HireHub token), `SeoSlug`, `JobReferenceIdGenerator`, `AutoTrimAttribute`, HTML sanitize, `Validate()` for UI models, `ModelMaxLengthValues`, `ConfigurationProviders/ConfigurationExtensions.StandardConfig` |
| `Nullref.LocumTenens.DataStorage` | EF Core data layer — entities in `Entity/`, mappings in `Configuration/`, `DataContext.cs`, `DataContextExtensions.UseLocumTenensNpgsql` |
| `Nullref.LocumTenens.Integrations.Hirehub` | The HireHub integration: maps a `Job`, `Clinician` or `JobApplication` to HireHub's Integration API shape and pushes it through the generated `Nullref.HireHub.IntegrationApi.ApiClient` package — push and sync services that never throw, a background worker that runs queued syncs, off until a site admin saves a token. References `DataStorage`; `Services.Core` references it. See [HireHub integration](#hirehub-integration) |
| `Nullref.LocumTenens.Integrations.Hirehub.Tests` | Unit tests for it — in-memory `DataContext` seeded by `MockDataSeeder`, a faked `IHireHubIntegrationClient`, plus `SecretProtector` |
| `Nullref.LocumTenens.DataStorage.Services.Core` | Feature-sliced service layer (`Features/<Feature>/{Models,Services,Utilities}`), `ServiceBase`, `DbExtensions`, taxonomy resolvers. The CQRS source generator runs here |
| `Nullref.LocumTenens.DataStorage.Services.Core.Tests` | Unit tests for the service layer — in-memory `DataContext` seeded by `MockDataSeeder` |
| `Nullref.LocumTenens.DataStorage.Migrations` | `DataMigrationContext`, the design-time factory, the migrations, and the runner (`Program`: `Database.Migrate()` then `CalcDistanceFunction.EnsureAsync`) |
| `Nullref.LocumTenens.MockData` | `MockDataSeeder` + `TaxonomyData` — the demo dataset. A **class library** only: no `OutputType`, no `appsettings*.json`, no `Main` |
| `Nullref.LocumTenens.MockData.TestHarness` | The console app (`OutputType=Exe`, own `appsettings*.json` + Serilog) that runs `MockDataSeeder` against a real PostgreSQL database |
| `Nullref.LocumTenens.WebsiteApi` | REST API (ASP.NET Core, v1, Swagger, MediatR), consumed by the website |
| `Nullref.LocumTenens.WebsiteApi.Tests` | Controller integration tests (`Microsoft.AspNetCore.Mvc.Testing`), a DI smoke test over the real `Startup`, and `ApiSpecTest` |
| `Nullref.LocumTenens.WebsiteApi.ValidatorTests` | Convention (reflection) tests, standards.md §25 — see [Testing](#testing) |
| `Nullref.LocumTenens.Website` | The React 18 + Vite front end — clinician side, facility side, and the public SEO pages |

Dependency order: Domain.Types ← Infrastructure ← DataStorage ← Integrations.Hirehub ← Services.Core ← WebsiteApi
(plus Migrations ← DataStorage, MockData ← DataStorage + Infrastructure,
MockData.TestHarness ← MockData). Infrastructure references Domain.Types, so every project sees it.

`LocumTenens.slnx` holds the **13 .NET projects**. `Website` is not in it — it is an npm project
with its own toolchain, so a solution-wide `dotnet build` proves nothing about it. The test
projects sit beside the projects they cover; the two behavioral suites also reference `MockData`
for seed data (the convention tests need only the API assembly);
every non-test project declares `InternalsVisibleTo $(AssemblyName).Tests`.

Pins: `src/global.json` fixes the SDK (10.0.100, `rollForward: latestFeature`);
`src/Directory.Packages.props` is Central Package Management with every internal package on an
exact version (from https://nuget.nullref.io; `Nullref.Docuparse.*` is not published there and
still comes from `C:\code\nullref-nuget`, see `src/nuget.config`); MediatR stays on **11.x** because the CQRS generator
emits the 11.x handler shape. The root `.gitattributes` makes everything CRLF except `*.sh`,
`*.yml`/`*.yaml`, `*.tf` and `Dockerfile*`, which are LF.

## Commands

```
dotnet build LocumTenens.slnx                          # build everything
dotnet test LocumTenens.slnx                           # run all three test projects
dotnet run --project Nullref.LocumTenens.WebsiteApi    # API at http://localhost:6244, swagger at /api/swagger
dotnet run --project Nullref.LocumTenens.DataStorage.Migrations  # apply migrations + calc_distance
dotnet run --project Nullref.LocumTenens.MockData.TestHarness   # seed a real PostgreSQL DB (DESTRUCTIVE — purges first)
```

Adding a migration — run from inside `Nullref.LocumTenens.DataStorage.Migrations`, always naming
the context (EF filters migrations by exact context type, so `DataContext` would find none):

```
dotnet ef migrations add <PascalName> -p . -s . --context DataMigrationContext
```

Then the risk-gauge workflow: copy the `[DbContext]`/`[Migration]` attributes from the generated
`.Designer.cs` onto the migration class, delete the `.Designer.cs`, make the namespace
file-scoped with `#nullable disable`, and commit the snapshot diff with it. Details in the
Migrations project's `AGENTS.md`.

**The API contract.** `WebsiteApi.Tests/ApiSpecTest` compares the running API's swagger with the
committed `Nullref.LocumTenens.Website/openapi.json`. In **Debug** it rewrites the file when they
differ; in **Release** it fails. After it rewrites, run `npm run generate:api` in the website and
commit both files. (`update-swagger.ps1` / `run-update-swagger.bat` still exist but are no longer
needed.)

Inside `Nullref.LocumTenens.Website`:

```
npm run dev            # Vite at http://localhost:5684, proxying /api to the real API on :6244
npm run verify         # check:api → typecheck → lint → test (Vitest) → build
npm run verify:smoke   # smoke + flows, against a running, seeded API
npm run generate:api   # openapi.json → src/lib/api-schema.d.ts
npm run test:e2e       # the Playwright suite — see e2e/README.md
```

There is no Node mock API any more — the front end is developed and tested against the real one.

## Searching this repo

**Never search inside any `node_modules` folder** (grep, ripgrep, `find`, an editor's
project-wide search — all of it). It is vendored dependency code, it is not part of this
codebase, and searching it wastes time and floods results with irrelevant matches. Exclude it
from every search, in `Nullref.LocumTenens.Website` and anywhere else one might appear.

## The SEO URL structure

This is the reason the platform exists, so it is the first thing to get right.

The complaint about the site being replaced is that its category pages go nowhere:
`/neurology-careers` has no jobs on it and its "search jobs" button drops you on a generic
search screen. Here, **the URL is the filter** — a landing page runs its search immediately and
shows results, and the filter it locks is removed from the sidebar rather than shown as a
removable chip that would strand the visitor if they cleared it.

| URL | Page |
|---|---|
| `/{specialty}-jobs` | every open job in that specialty |
| `/{specialty}-jobs/{state}` | narrowed to one state |
| `/{discipline}-jobs` | every open job for that credential |
| `/{discipline}-jobs/{state}` | narrowed to one state |
| `/{specialty}-jobs/{discipline}/{state}/job-{referenceId}` | the job detail page |
| `/lt/{slug}` | a clinician's public profile page — not a search landing page, the one entry
here that is not about jobs at all |

The four-segment job URL matches LocumTenens's own
(`/allergy-jobs/dnp/arkansas/job-4K9QXTA2`), so inbound links and indexed URLs survive the
rebuild. **Only the reference id is used to load the job**; the three leading segments are for
humans and search engines, and a stale or mistyped one still resolves rather than 404-ing. That
is the right trade for a URL that gets pasted into emails.

Three things have to agree on slugs exactly or these pages 404: `MockDataSeeder` writes them
into `specialty.slug` / `discipline.slug` / `state.slug`, the website resolves a route segment
back to a taxonomy row (`src/lib/lookups.tsx`, over the lists `GET data/*` serves) and sends the API
ids, and it builds its own hrefs. (The Services.Core resolvers accept the same spellings, but no
request path hands them a URL segment today.)
`Nullref.LocumTenens.Infrastructure.SeoSlug` is the single definition — use it, never a local
`.ToLower().Replace(" ", "-")`.

The website builds **every** URL through `src/lib/seo.ts`. Nothing else constructs a path.

## Geolocation

The platform knows where a posting actually is, and a clinician can search by distance from a
place rather than by whether a text box matched a city name.

- `Job.Zip`, `Job.Latitude` and `Job.Longitude` hold it. **The coordinates are never a write-request
  field** — `JobService` resolves them on every create and update from the ZIP, falling back to the
  city plus the state's abbreviation, and clears them when neither resolves. A posting's pin and its
  address cannot disagree, and a posting that moved somewhere unrecognized drops out of every radius
  search instead of keeping a stale pin.
- The lookup is `ILocationLookupService` (`Services.Core/Features/Location`), backed by the
  GeoLocation ApiGateway at `C:\code\Nullref.GeoLocation` through its generated `LocationClient`.
  Configured by `GeoLocation:BaseUrl`, default `http://localhost:5200`.
- The search's mile-radius facet pushes a great-circle distance (spherical law of cosines,
  R = 3959 mi) into SQL through
  `DataContext.CalcDistance` → `public.calc_distance`, the same function the GeoLocation service
  uses for its own radius search, so the two cannot disagree about what "within 50 miles" means.
  The in-memory provider cannot translate a mapped `DbFunction` and there is **no fallback**:
  `DataContext.CalcDistance` throws off PostgreSQL, so the radius facet works only against a real
  database — the in-memory API and the test suites cannot exercise it.
- `public.calc_distance` is **not** in a migration. `dotnet ef migrations add` cannot scaffold
  hand-written SQL; the migration runner's `Program.cs` calls `CalcDistanceFunction.EnsureAsync`
  after `Database.Migrate()` on every run. A database migrated without running that has the columns
  and not the function, and every radius search against it fails.

**Production:** `deploy-private/docker-compose.yml` sets `GeoLocation__BaseUrl` to `https://geolookup.cc` (override with
`GEOLOCATION_BASE_URL` in the server's `.env`). The `localhost:5200` default only applies to local development.

**Nothing in this repo hosts the ApiGateway.** With nothing listening, `ResolveCoordinates` returns
`null` for everything: job writes store no coordinates and the city filter degrades to the substring
match it always had. That is the intended failure mode, it never throws, and apart from one Warning
per failed lookup in the API log it is silent — which is why it is written down here rather than only in the code.

## HireHub integration

How a facility **offloads its candidate hiring pipeline** to HireHub (`C:\code\HireHub`, the applicant
tracking platform): the board's jobs, clinicians and applications are pushed to HireHub through its
Integration API, and recruiters work them there. Ported from the therapy board's integration, adapted to
this schema (a `Clinician`, not a `Candidate`; `CompValue` not `PayMin`; licenses in
`ClinicianStateLicense`). The field mapping, rules and configuration are in the project's own
[`AGENTS.md`](Nullref.LocumTenens.Integrations.Hirehub/AGENTS.md).

- **The trigger is the Admin > HireHub "Sync" button.** A site admin saves the API token and the
  on/off switch, presses **Sync**, which queues a `HirehubSyncRun` row (`409` while one is
  queued/running); `HirehubSyncWorker` (a hosted service) claims it and runs Users, then Clinicians
  (HireHub: Candidates), Jobs, Applications, writing per-stage progress back for the tab to poll.
  **Per-write pushes are wired to nothing**: no job, clinician or application write calls the
  services yet. After the first manual sync the worker also queues one every
  `Hirehub:AutoSyncIntervalMinutes` (15; 0 turns it off).
- **Off by default.** `Hirehub:Enabled` is `false` and `Hirehub:ApiToken` empty in `appsettings.json`;
  every push and sync returns `Skipped` until a token and the switch are set. The token normally comes
  from the Admin tab (stored encrypted in `hirehub_connection`, overriding configuration);
  `Hirehub__ApiToken` is the fallback — `deploy-private/docker-compose.yml` passes no `Hirehub__*` variable.
- **Site admins.** `FacilityUser.IsSiteAdmin` is the only gate: `DatabaseService.GetCallerSiteAdmin()`
  (a 403 for anyone else, checked in the database on every call, never a token claim) opens every
  method of `AdminHirehubService`, and `AdminHirehubController` (`api/v1/admin/hirehub/*`) is
  `[Authorize(Roles = FacilityRole)]` on top. The website's `/admin` route sits behind the matching guard
  (a courtesy; the API is the real gate). **Nobody is a site admin until the flag is set.** MockData makes
  `facility1@test.com` one. In a real database run
  `UPDATE facility_user SET is_site_admin = true WHERE email = '…'`; the flag is read at sign-in, so that
  person must sign in again. There is no screen to grant it (the therapy board's Admin > Team tab was not
  ported). A 403 from an `/admin/` call does not sign the website user out.
- **The token** is AES-GCM encrypted with a key derived from `Jwt:SigningKey` (`ISecretProtector`), is
  never sent to the browser (only `tokenHint`, the last four characters), and rotating the signing key
  means re-entering it. **Sync creates HireHub accounts for every active seat and HireHub emails each new
  user a set-password link**, so run it against test data deliberately.
- **Unverified against a real HireHub** (the tests fake the client). `Nullref.HireHub.IntegrationApi.ApiClient` is pinned at
  `2026.1227.2135`, from the https://nuget.nullref.io feed. That version is **batch-only for writes** (no single-item
  upsert, deactivate, withdraw, resume or delete); every push, even of one record, is a `:batch` call - see the
  integration project's AGENTS.md.
- `WebsiteApi/Startup.cs` includes the assembly (`.Include<HirehubSyncService>()`); a new assembly
  holding `[ScopedLifetime]` services or installers has to be included the same way.

## NPI registry integration

The server (never the browser) calls the open NpiData API at `NpiData:BaseUrl` (default
`https://npidata.cc`). Clinicians can check their NPI against the registry (Account page,
`POST api/v1/npi-check`); a facility sees only "Matched / Not matched / Not checked" on an applicant.
`PayPage` shows a registry supply brief (`GET api/v1/market-intel/brief`, read from stored snapshots)
and site admins get an Admin "Buyer targets" tab. A background worker (`NpiRegistryWorker`) refreshes
the snapshots; an unreachable registry never blocks a page and never marks anyone "not matched". Full
detail, the package bug that makes briefs bypass the generated client, and the limits are in
`Services.Core/AGENTS.md` ("NPI registry"). Migration
`AddNpiCheck` adds four `clinician` columns and the `npi_market_snapshot` table; like the others it
has not been applied to PostgreSQL outside the checks recorded below.

## The hiring workflow

Ported from the therapy board (`a sister project`), adapted to this schema rather than copied.
What that repo calls a candidate is a clinician here; what it splits across `Setting`/`Shift` lookup
tables this repo keeps as free text; and its separate `CandidateLicense`/`CandidateReference` tables
are folded into the parsed-resume tables this repo already had. Everything below is described in
full in the project-level `AGENTS.md` files.

**A posting has a publishing lifecycle.** `JobStatusConstants` — `Draft`, `Published`, `Paused`, `Filled`,
`Closed` — sits *on top of* `IsActive`/`IsDeleted` rather than replacing them. A public read is
`IsActive && !IsDeleted && Status == Published`; the owning facility sees everything but a deleted
row. `FilledDate` is stamped once and is half of the time-to-fill metric. Bulk status changes and
duplication are first-class, because a facility closing out a season selects forty postings at once.

**`JobTemplate`** is a reusable posting skeleton, deliberately not a `Job` in a "template" status.
Creating a posting from one goes through `IJobService.Create` like any other, so it gets the same
validation and the same geocoding.

**`Interview` / `InterviewSlot` / `Offer`** carry the pipeline past `Interviewing`. The facility
proposes two to five times and the clinician picks one; the facility extends an offer with terms and
an expiry and the clinician answers. Accepting rescinds the other live offers and moves the
application to `Hired`. A declined or cancelled round is kept, for the same reason `IsArchived`
keeps the stage an application reached. **The five application stages are unchanged** — interviews
and offers hang off an application, they do not add stages to it.

**`FacilityUserRoleConstants`** — `Admin`, `Recruiter`, `HiringManager`, `Viewer` — is what a seat may do.
It is enforced in the service layer and **is not in the bearer token**, which still carries only
`clinician` and `facility`. Seats are invited, not registered, and deactivated rather than deleted,
so everything they created stays attributed to them.

**Credentials.** `ClinicianStateLicense` and `ClinicianReference` are now both the parsed-resume
projection and the credential of record, separated by the `AutoGenerated` rule this repo already
had. A license somebody verified is a different thing from one a CV claimed, and only the verified
ones count towards profile completeness or are visible to a facility. Profile completeness is
computed, never stored, and returns the ranked list of what is missing rather than a bare number.

**Clinician public profile.** `Clinician.Slug` backs a LinkedIn-style read-only page at
`/lt/{slug}` (`ClinicianController.GetPublicProfileBySlug`, anonymous;
`src/pages/ClinicianProfilePage.tsx`) — generated once at registration the same way
`Facility.Slug` is. The facility application detail page and the facility `Messages` pane both
link out to it in a new tab, next to the clinician's name and under their initials circle
respectively. See `Nullref.LocumTenens.Website/AGENTS.md`'s "The public clinician profile page".

**Hiring analytics** (`Features/Analytics`) reports postings by status, applications over time, the
five-stage funnel, time to fill, source attribution and interview/offer conversion, all scoped to
the caller's facility from the token.

**Notifications and password reset are seams, not features.** `INotificationService` resolves
recipients and their live device tokens for real and then logs what it would have sent;
`IPasswordResetDelivery` logs the token at Warning and says so. Nothing sends a push and nothing
sends an email. `SavedSearchService.DispatchAlerts` is written and called by nothing, because there
is no scheduler in this solution. See `Services.Core/AGENTS.md`.

## Database

- **Physical names are snake_case.** `DataContext` uses `UseSnakeCaseNamingConvention()`
  (`EFCore.NamingConventions`), so `ReferenceId` is `reference_id` and keys and indexes are
  `pk_job` / `fk_job_state_state_id` / `ix_job_reference_id`. CLR names stay PascalCase.
- **Lazy loading and proxies are both off.** Every navigation a mapper touches needs an explicit
  `Include`. A null navigation in a mapper is almost always a missing `Include`, not a missing
  row.
- **Enums are `…Constants` in `Domain.Types`**, never in `DataStorage.Entity`: code writes
  `JobStatusConstants.Published`, not `DbEntity.JobStatus.Published`. Integer values are
  contractual — there is deliberately no `Unknown = 0` (see the deviations below). Every enum
  property on an entity carries `[EnumConstraint(typeof(X))]`, which is validation only; the
  package emits no `CHECK` constraint.
- Entities derive from the `Nullref.Common.ModelBases` bases and use
  `[PrimaryKeyExtended(clustered: false)]`, `[MaxLengthUnbounded]` and **`[Indexed]` for every
  index**, composites included (named `"{Entity}{Col1}{Col2}"` with `columnIndex`). Fluent
  `HasIndex` survives, with a comment, only for the `(ClinicianId, SortOrder)` index on the 13
  parsed-resume tables (both columns inherited from `ClinicianParsedItemBase`) and the three UNIQUE
  composites (`JobApplication`, `SavedJob`, `ConversationParticipant`) — see the deviations. If a
  column has its own index and is also in a composite, write both `[Indexed]`s named; a bare
  `[Indexed]` beside a named one silently wins.
- jsonb columns are mapped with `builder.PropertyJson(e => e.X)` (`PropertyJsonNeverNull` for
  `NewsArticle.Text`, which needs a type with a parameterless constructor), never
  `HasColumnType("jsonb")`.
- `DbEntity` is the alias for `Nullref.LocumTenens.DataStorage.Entity` — it is in `GlobalUsings`
  in every project that touches entities, and entity types are written `DbEntity.Job`.
- `DataContext`: DbSets are `public virtual DbSet<X> X { get; protected set; } = null!;`; the
  collation is `DatabaseConstantValues.CollationName` (`ci_collation`); in **Debug** builds
  `SaveChanges` runs `EntityDebugValidator.ValidateDates` / `ValidateGuids` over added and
  modified rows. Every host wires Npgsql through **`UseLocumTenensNpgsql(connectionString)`** — the
  migrations assembly plus a slow-query interceptor (over 1 s logs at Warning) — never its own
  `UseNpgsql`.
- **Migrations** run under `DataMigrationContext : DataContext`, whose history table is
  **`__ef_migration`**. The schema is one re-squashed `InitialCreate` (pre-production, so allowed by
  standards.md §6). Because the history table and the migration id both changed, **any database
  created before the re-squash must be dropped and recreated** — the runner would otherwise try to
  create tables that exist. `deploy-private/reset-db.bat` does that for Lightsail.
- **`rebuild-db.bat`** (`deploy-private/`, next to `deploy.bat`/`reset-db.bat`, ported from shared-host
  2026-09-27) runs `DataStorage.Migrations` and `MockData.TestHarness` locally against the
  *server* database instead — for debugging either one without going through the server's
  Docker containers. Just as destructive (the harness purges before reseeding). Its connection
  string lives in `server-connection-string.txt` at the repo root (gitignored, one line, the
  full `Host=...;Database=...;Username=...;Password=...` string, never just the bare password).
  Both projects already read `ConnectionStrings:Default` through `StandardConfig`, which ends in
  environment variables, so the script sets `ConnectionStrings__Default` for the child `dotnet`
  process rather than patching any `appsettings.development.json`.
- Timestamps are UTC `DateTime` on entities and NodaTime `LocalDateTime` on models, serialized
  offset-free. A date with no time component (an availability date, a license expiry) is
  NodaTime `LocalDate` on the model, not `LocalDateTime` truncated to midnight. **No model that
  crosses the API — request or response — carries a raw `System.DateTime`**; see
  `Services.Core/AGENTS.md` for the conversion helpers and why `[FromQuery]` binding still works.
  Every such model also implements `IModel` (response models via `AbstractValidatableModel`; a
  request-only model implements `IValidatableObject` instead, per `Services.Core/AGENTS.md`).

### The job application pipeline has five stages, and only five

```csharp
public enum JobApplicationStatusConstants { New, Reviewed, Interviewing, Offer, Hired }
```

This is a hard requirement, not a starting point. The platform being replaced has far more, and
the result is a board nobody keeps current. **Rejection and withdrawal are deliberately not
stages** — they are exits, and they live on `JobApplication` as the orthogonal `IsWithdrawn` /
`IsArchived` flags so that the stage an application actually reached survives. "We archived them
at Interviewing" is exactly the part worth knowing when the same person applies again next year.

The test projects assert the shape of this enum. If you find yourself adding a sixth stage,
that is the requirement changing, and this file and those tests change with it.

### Discipline and specialty are independent axes

The one real schema departure from the sister platform, where `Category` rolls specialties up. Here a **job
carries both** `DisciplineId` and `SpecialtyId`, because a Family Practice posting can be a
Physician job or a Nurse Practitioner job and those are different jobs at different rates.
`Specialty.DisciplineId` is only the *primary* discipline — a default and a label, never a
constraint, and never the thing a query filters on when the caller asked about a job's
credential.

Getting this wrong has a specific, visible symptom: NP postings quoted at physician rates.

## Resume upload and parsing

A clinician uploads a CV at `/clinician/resume`; the API stores the file and parses it into
structured tables in the same request. The parsing itself is not in this repo — it is
`Nullref.Docuparse.Models` (the `ResumeStandardItem` object model) and `Nullref.Docuparse.Parsing`
(the engine, registered by `services.AddDocuparse()` in `Startup`), both from the private feed at
`C:\code\nullref-nuget`. This repo owns the schema the result lands in, the mapping into it, and
the page that shows it back.

The reference implementation is **Locumfy** (`C:\code\locumfy`,
`Nullref.Locumfy.DataProvider.DataStorage` and `Nullref.Locumfy.ResumeParser`) — the same
per-section tables, the same `AutoGenerated` rule. What differs here is deliberate: a clinician is
called a clinician, not a candidate; places on parsed rows are free text rather than half-resolved
foreign keys; and there is one `ClinicianDocument` table with a `DocumentTypeConstants` enum
rather than a `Document` + `DocumentType` lookup pair.

Where each piece lives:

| Piece | Where |
|---|---|
| Blob + parse outcome | `DbEntity.ClinicianDocument`, `DocumentTypeConstants` (Domain.Types) |
| Parsed sections (19 tables) | `DbEntity.Clinician*` — see `DataStorage/AGENTS.md` |
| `ResumeStandardItem` → entities | `Services.Core/Features/ClinicianDocument/Utilities/ResumeImporter.cs` |
| Upload, re-parse, delete, read back | `Services.Core/Features/ClinicianDocument/Services/ClinicianDocumentService.cs` |
| Endpoints | `WebsiteApi/Controllers/ClinicianDocumentController.cs` |
| The page | `Website/src/pages/clinician/ResumePage.tsx` |
| Facility-side download | `ApplicationController.GetApplicationResume` (`GET application/{applicationId}/resume`) → `JobApplicationService.GetApplicationResume` |

`ClinicianDocumentController` is deliberately self-only (see its remarks) — no route there takes a
clinician id, so there is no way to fetch an arbitrary clinician's CV by guessing one. A facility
downloads an applicant's current resume through the *application* instead:
`ApplicationController.GetApplicationResume` re-derives the caller's facility and re-checks that
the application belongs to it (the same `EnsureOwnedByFacility` every other single-application
method uses) before looking up the clinician's current `DbEntity.ClinicianDocument` row. The
facility application detail page (`Website/src/pages/facility/ApplicationDetailPage.tsx`) surfaces
this as a "Download resume" button next to the applicant's profile, shown only when
`JobApplicationModel.ClinicianHasResume` is true so the button never 404s. The file name comes
back on `Content-Disposition` (set via `File(...)`'s `fileDownloadName`) rather than being carried
on the application model, the same way `downloadClinicianDocument` on the clinician side gets it
from the `ClinicianDocument` row instead.

### Docuparse's structured pass is Windows-only, and this site deploys to Linux

Verified by running the parser against a CV in a Linux container: the hrXML ("structured") pass
loads `SrpAllInOne`, which P/Invokes `kernel32.dll`, so on Linux it throws
`DllNotFoundException` and Docuparse reports it as a warning rather than failing:

> The structured (hrXML) pass could not run, so employment history, education and skills were not
> extracted. This pass requires the Windows-only SrpAllInOne library in the output directory.

Everything else still comes back — licenses, certifications, residencies, publications, awards,
memberships, languages, skills, contact details, board-certified detection — but
**`clinician_employment` and `clinician_education` come out empty on a Linux host**, which is
exactly what `deploy-private/` targets (Ubuntu on Lightsail, in Docker). The code handles it correctly:
the warning lands in `ClinicianDocument.ParseWarnings` and the CV page says the sections were not
extracted rather than claiming the clinician has no work history. But the feature is materially
weaker there than it is on a Windows dev box, and that is a deployment decision to make
deliberately — not a bug to discover in production. Nothing in this repo can fix it; it needs
either a Windows host for the API, a Wine/Windows sidecar for the parse, or a Docuparse build that
does not need `SrpAllInOne`.

Three rules run through all of it:

1. **The parser never overwrites something a person typed.** Profile scalars are filled in only
   when empty, `LicensedStateAbbrs` is only added to, and rows a clinician edited carry
   `AutoGenerated = false` and survive every re-parse.
2. **A failed parse does not fail the upload.** The document is stored either way, with the
   failure recorded as a warning on the row.
3. **An empty section is not evidence of an empty CV.** When `ParseWarnings` is non-empty, the
   section was not extracted — the page says so rather than claiming the clinician has no work
   history.

## Service layer

- One feature per folder: `Features/<Feature>/{Models,Services,Utilities}`, singular nouns.
- Every service derives from `ServiceBase` and takes `IServiceConfiguration` as its **first**
  constructor argument. `IServiceConfiguration` carries the shared dependencies, including
  `IDateService`; a service reads the clock as `_dateService.CurrentDate`, never
  `DateTime.UtcNow`, and never re-injects anything the configuration already carries.
- **Method names don't repeat the type and have no `Async` suffix**: `IJobService.GetFeatured`,
  not `GetFeaturedJobs`; `IMessageService.Send`, not `CreateMessage`. (The renames that brought the
  code in line are listed in `Services.Core/AGENTS.md`.)
- **CQRS.** Every controller-facing interface method carries `[QueryMethod]` or
  `[CommandMethod]`, and `Nullref.Analyzers.CommandQueryGenerator` — a Roslyn source generator, so
  nothing lands on disk — emits a `{Method}{Noun}Query|Command` record, its handler and its
  registration in `Features.<Folder>.Queries` / `.Commands` (Noun is the interface name minus
  `I`/`Service`): `new GetFeaturedJobQuery(…)`, `new SendMessageCommand(conversationId, model)`.
  Overloads need an alias (`[QueryMethod("Find")]` → `FindJobQuery`) or the generated names
  collide. The generated handler treats a null result as an error and only `Guid`/`Unit` results
  are exempt, so **a method returning `int` or `bool` does not compile** — wrap it in a model, as
  `GetUnreadCount` returns `UnreadCountModel { Count }`. Background and infrastructure services
  (`DispatchAlerts`, `ITokenService`, `ILocationLookupService`, `INotificationService`, the
  resolvers) are deliberately not CQRS.
- **Services never take the caller as a parameter.** The calling account is
  `_userContextService.UserId` — a `Guid` that is either a `Clinician.Id` or a
  `FacilityUser.Id`, the only two login-able types — which `UserContextMiddleware` puts there
  once per request from the validated bearer token. A caller id that travels as an argument is a
  caller id a future call site can get wrong, and every authorization check in this layer depends
  on it being right. An anonymous request leaves it at `Guid.Empty`, which matches no row.
- Registration is by attribute: `[ScopedLifetime]`, discovered by `InstallServicesAllAssemblies`.
  A missing attribute is not a compile error — it is a runtime failure on the first request that
  touches the service. `WebsiteApi.Tests/ServiceInstallerTests.cs` and the convention tests exist
  to turn that into a red build. `UserContextModel` is the one exception — Startup registers it
  itself, and an attribute on it registers it twice.
- Use the functional EF helpers rather than hand-rolling the same shapes:
  `.ThrowIfNotFoundAsync()`, `.ThrowIfExistsAsync()`, `.Mapper()`, `.ToListModel()`,
  `.ToPagedModel()`, `.ApplySort()`, `.WhereAnyMatch()`, `.WhereNotNull()`,
  `.WhereNotNullOrEmpty()`. Text search is **`.WhereContainsCi()`** — never lower-case a column,
  and never a raw `Contains` on a `ci_collation` column, which PostgreSQL rejects (`0A000`).
- Authorization failures are `ForbiddenException`; missing rows are `EntityNotFoundException`;
  bad input is `RequestValidationException`; `InvalidTokenException` is reserved for a stale or revoked token,
  but nothing throws it yet — tokens cannot be revoked (tech-docs backlog G-S2).
  The API's `ExceptionHandlerMiddleware` maps these to **403 / 404 / 422 / 423** (anything unmapped
  is a 500 JSON body), so a service never returns a status code and never returns null to mean
  "no". A **400** comes only from `[ApiController]`'s own attribute validation, before the service
  is reached; the website reads field errors out of both shapes.

## API

- Routes are `api/v{version:apiVersion}/{controller}`, v1, with the path segments as lowercase
  `internal const` fields on each controller.
- **Controllers are MediatR only.** Each derives from `AppControllerBase` through a primary
  constructor `(IMediator mediator)`, injects nothing else, and every
  action is one `_mediator.Send(new …Query/Command(...))` — no caller id, no business logic. The
  boundary checks on file uploads (empty file, size, type) are the only code an action carries.
- Every action has a `[SwaggerOperation]` summary, an explicit `[Authorize]`/`[AllowAnonymous]`
  on it or its controller, and a name whose prefix matches its verb (`Get…`, `Create…`,
  `Execute…`, `…NoReturn`), because `DefaultApiResponses` derives the documented responses from
  it. Every parameter is `[Required]` with a `[From*]`, with two deliberate exceptions (see the
  deviations): optional query values with a C# default, and `IFormFile`.
- **Enums go on the wire as names**, not integers (`"Interviewing"`, `"Week"`). The numeric
  values are contractual in the database; the JSON contract is the name, which is what makes a
  client's switch statement safe against a renumbering that will never happen anyway.
- `Startup` **throws at boot** if `Jwt:SigningKey` or `Jwt:Audience` is unset rather than signing
  with an empty key. The shipped `appsettings.json` leaves `SigningKey` empty on purpose — set it
  per environment. An empty `Audience` is worse than it looks: the library omits the `aud` claim
  entirely while `ValidateAudience` stays on, so login succeeds and every call after it 401s.
- `UseAuthentication` → `UseUserContext` → `UseAuthorization`, in that order (standards.md §7).
  The user-context middleware reads `HttpContext.User`, so it has to run after authentication has
  populated it, and before authorization so the caller is known by the time anything is decided.
- `UseDeveloperExceptionPage()` is registered **before** `ConfigureExceptionHandler()`. Middleware
  registered later runs closer to the endpoint, so the reverse order would let the developer page
  swallow `ForbiddenException` into a generic 500.
- The API keeps `WebApplication`'s default configuration chain and does **not** use
  `StandardConfig` (the migration runner and TestHarness do) — see the deviations.

## Website

React 18 + Vite 5 + React Router 6, hand-authored CSS with custom properties. No component
library, no CSS framework, no state manager — the data layer is `src/lib/api.ts` plus per-page
hooks. The full detail is in the Website's own `AGENTS.md`.

- **The API types are generated.** `openapi-typescript` turns the committed `openapi.json` into
  `src/lib/api-schema.d.ts`, and `src/lib/types.ts` aliases those schemas; `npm run check:api`
  (first step of `verify`) fails when they are stale. Generating them surfaced a real bug: the
  client sent `orderBy` while the API binds `order`, so no sort had ever reached the API. It sends
  `order` now, and `SortOrderIT` holds every sort the website sends.
- Every route is lazy-loaded behind one `Suspense` boundary. `api.ts` has one failure handler:
  401/403/423 with a token signs out.
- Tooling: ESLint 9 flat config, Prettier, Vitest; `npm run verify` runs them all.

- **The design system is `src/index.css`.** Its header comment records what was taken from the
  live site (the `--cds-*` palette, the icon and button colors) and what was deliberately not:
  type tops out at 30px, there is no full-bleed photography, section padding is 40–56px, and
  there is one radius, one border and two shadows. The brief was that the original's huge images
  and huge text are distracting and unprofessional — keep it that way.
- Dark mode is a `data-theme` attribute on the root with a token block per theme. **Never give a
  color its only definition inside the dark block.**
- `src/lib/jobSearch.ts` drives every search and landing page from the URL query string. Its
  `locked` argument carries a landing page's own filter without writing it to the URL.
- `src/lib/seo.ts` builds every URL. See [The SEO URL structure](#the-seo-url-structure).
- Nav menus, the home page lists and the footer all filter to `count > 0`. A dead
  "Certified Nurse-Midwife 0" link in a dropdown is worse than an absent one. The directory
  pages are the exception — they list everything, and say "none open right now" rather than
  showing a bare zero.

## Demo data

`MockDataSeeder` builds the whole dataset from one seeded mulberry32 generator (seed
`20260903`), so a reseeded database has the same content — **including the job reference
ids, and therefore including every job detail URL.** (Guid primary keys are not seeded; they change
on every reseed, so id-based URLs and stored tokens do not survive one.) A demo whose links change every time it is
rebuilt cannot be written down. Never introduce `Random.Shared` or `DateTime.UtcNow` into a
seeding path.

Seeded shape:

- **Taxonomy**: 34 disciplines, 257 specialties, 59 locations, 6 regions, 3 job types. The
  specialty and discipline names are the ones LocumTenens's own dropdowns offer; the states
  are a table, not an enum.
- **Accounts**: 60 facilities with 1–3 users each, 120 clinicians. Every job-location state is
  guaranteed at least one facility (a shuffled assignment in `AddFacilities`, not the old plain
  uniform pick) — otherwise a state with no facility never gets a job no matter how large the
  catalog is, since `AddJobs` reaches a state only by picking a facility already sitting in it.
  Logins are
  `clinician1@test.com` … `clinician120@test.com` and `facility1@test.com` … , password `test`
  for all of them.
- **Catalog**: demand-weighted, not a flat matrix. Each specialty's share is its `DemandWeight`
  × `jobsPerWeightUnit`, so Family Practice carries thirty times the postings of Aerospace
  Medicine. Total weight is 831, so the console app's default of 25 gives 20,775 jobs and 1 gives
  831. The test suites seed far less: `smallTest` keeps two specialties (2 jobs) and `SeedMinimal`
  seeds no jobs at all. **An equal number of jobs per (facility, specialty) pair is the tell
  that gives a demo away** the moment anyone sorts a result list.
- **Activity**: applications spread across all five stages, saved jobs, saved searches and live
  message threads. Without it a facility user lands on an empty inbox and a clinician on an empty
  dashboard, which reads as broken rather than as new.
- `RebaseTimestampsToToday` shifts everything relative to the real current date at the end, so a
  database seeded months from now still shows jobs posted "3 days ago".

Compensation is banded by discipline and then by whether the posting is locums or permanent —
see `CompensationBand` and `BuildCompensation`. **The band is drawn from the job's own
discipline, not from its specialty's primary discipline**, which is the bug that quoted NP jobs
at physician rates. Permanent salaries are drawn from the lower 60% of the band and discounted
against the locums premium; without that, permanent Child & Adolescent Psychiatry came out at
$505,000.

## Testing

```
dotnet test LocumTenens.slnx                    # all three .NET test projects
npm run verify && npm run verify:smoke          # inside Nullref.LocumTenens.Website
```

- **`Services.Core.Tests`** seed a fresh in-memory `DataContext` per test with
  `jobsPerWeightUnit: 1`. Don't hand-build fixture data that duplicates the seeder — mutate seeded
  rows instead. The service seams (location lookup, notifications, password-reset delivery) are
  faked in `TestDoubles.cs`; when a service gains a constructor dependency, `TestBase` and that
  file change with it, or every test of the service fails at construction.
- **Never assert a literal job total or a literal reference id.** The catalog is demand-weighted
  and the ids are random; assert against `context.Job.Count()` or pull a real value out of the
  context.
- **`WebsiteApi.Tests`** boot the real `Startup` per test class, each with its own in-memory
  database. Parallelization is disabled at the assembly level because concurrent boots race on
  Serilog's process-wide `Log.Logger`. `ApiSpecTest` keeps `openapi.json` honest (see
  [Commands](#commands)); `SortOrderIT` sends every sort field the website uses and fails if the
  API rejects one.
- **`WebsiteApi.ValidatorTests`** are the convention tests (standards.md §25) — reflection over
  the assemblies, no database. Among them: every action has a summary and an explicit access
  decision, parameters are `[Required]` + `[From*]`, controllers inject only `ILoggerFactory` +
  `IMediator`, no model references an entity or carries a `DateTime`, model strings have a
  `MaxLength` and enums `[EnumDataType]`, services are `[ScopedLifetime]` with
  `IServiceConfiguration` first and no `Async` suffix, enums live only in Domain.Types with the
  `Constants` suffix, and DbSets are virtual with a protected setter. When one fails, fix the code;
  if the rule genuinely does not apply, the exception belongs in the test with a comment and in
  the deviations below.
- The website's `npm run smoke` loads every route in Chromium and asserts each renders with
  exactly one `<h1>` and no page errors. The single-`h1` rule is doing double duty: it is the
  accessibility requirement, and it is the cheapest proof that the page rendered its own content
  rather than a shell or a redirect. Smoke, flows and the Playwright suite all need the real,
  seeded API running.

## Market data

Public workforce data, state level, loaded from build-time aggregates (`tools/market-data/build.py` ->
`MockData/Resources/MarketData/`) and shown at `/market`. Service: `Features/MarketData`; routes:
`api/v1/market-data/*`; details in the Services.Core, MockData, DataStorage, WebsiteApi and Website `AGENTS.md` files.
Rules: every public-data panel has a `SourceNote` (Indeed is CC BY 4.0, credit "Indeed Hiring Lab"); figures from the
seeded postings are "demo postings"; a missing value is a dash, never zero; no real hospital or nursing-home names on
public pages. `D:\npi` and `D:\geo` are read-only inputs to the build script.
(phases 0-2 done; 3 and 4 not started).

Phase 2 (counties): `Job.CountyFips` (nullable, indexed; migration `AddJobCountyFips`, which also creates
`county_profile` and `shortage_area_county`). Real job writes take the county from the ZIP through the embedded ZIP table
(`Infrastructure/ZipPlaceIndex`), because the GeoLocation client's ZIP model has coordinates and no county. The seeder
places jobs at real residential ZIPs in the job's city **without a single extra draw on the main random sequence**
(a derived generator keyed on the facility/job, like `AddRateSnapshotHistory`): any added draw would rename every
job reference id and URL. `Services.Core.Tests/.../SeededUrlStabilityTests` pins the ids. After a change to the seeder,
seed before and after at full scale and diff reference ids, facility slugs and clinician slugs. A deployed database needs a
reseed for existing jobs to get counties. County shapes are a static website asset (`Website/public/market/counties/`),
not an API response. GeoNames postal codes are CC BY 4.0 (credit geonames.org, shown on the sources list); the county
of each ZIP is from the HUD USER crosswalk. HRSA designations exclude Withdrawn and Proposed For Withdrawal; most counties
carry some primary care designation (a population group or facility counts), so the job badge is common. Wording rule (D10):
the badge states a fact about the county ("In a primary care shortage area (HRSA score N)"); the Medicare 10% bonus is for
geographic HPSAs only, NHSC loan repayment needs an NHSC-approved site and a multi-year commitment; always say to confirm with HRSA.

### Shortage badge is geographic only; pay context (phase 3)

- **A shortage area is a geographic designation.** The job badge, the `shortage` search filter, the county map shading and the
  location card count only HRSA Designated Geographic and High Needs Geographic primary-care HPSAs. Population-group and
  facility designations (FQHC, RHC, correctional...) are stored apart (`shortage_area_county.other_max_score`), shown as their
  own labelled line and a hatched map tint, and never drive the badge. Whole county (component "Single County") reads "In a
  primary care shortage area (HRSA score N)"; tracts or subdivisions only read "Parts of this county are a primary care shortage
  area (HRSA score N)". The filter includes both. Deployed databases need the `AddShortageGeographicSplit` migration and a reseed.
- **Seeded pay is scaled by state (D5b).** After the existing draws, each seeded `CompValue`/`CompValueMax` is multiplied by the
  state's BLS median hourly wage over the national one for the occupation (`OccupationMap`), clamped 0.85-1.20
  (`WageFactor`), the all-healthcare-practitioners (29-0000) ratio standing in where the state cell is suppressed, 1.0 where
  the specialty or credential has no occupation. No random draw, so reference ids, titles, cities and slugs are unchanged
  (verify with the before/after diff). Rounding stays per unit (hour $1, day $50, week $100, year $5,000).
- **`OccupationMap`** (Infrastructure) maps credential + specialty to a BLS SOC code; a coverage test pins the credentials left unmapped.
  The OEWS file carries the 25 occupations it needs (`EXTRA_WAGE_SOCS` in `tools/market-data/build.py`). The surgeons code is 29-1249.
- **Pay context** (`GET pay/context`): BLS staff hourly band (real) beside the advertised band converted to hourly (daily / 9,
  weekly / 40, annual / 2,080 (`PayHours`, one shared constant: the seeder rounding and the pay context use the same 9-hour day); the API sends the rule text), BEA price parity and the demo factor. A suppressed or top-coded cell
  is "not published", never zero. **Projection** (`GET market-data/projection`): HRSA supply and demand 2023-2038.

- **Buyers (phase 4: V5, V6, V10, D3, D9).** Two facility-level tables, `HospitalContractLabor` (latest cost report per CCN: name,
  city, state, county, rural/urban, beds, FTEs, direct-care contract labor, adjusted salaries, fiscal year) and
  `NursingHomeStaffing` (facility x quarter, 2025Q3 to 2026Q2: RN/LPN/CNA hours, employee and contract, plus resident days),
  loaded as `extraFiles` of the `cms-cost-report` and `cms-pbj` sources (migration `AddBuyerTables`; reseed). A blank
  contract-labor value is "none claimed" (null in the table, counted as zero only when shares are computed), never a stored zero.
  Public pages (`GET market-data/state-buyers`, V5 and V6 on `/market/{state}`) show counts and shares only, no names (D3), and
  publish a share or distribution only from five or more reports. `GET analytics/market` is the signed-in facility own market
  (V10): county from the facility city + state through the ZIP table (most populous ZIP), else the modal county of its jobs
  (`CountyMethod` says which); the comparison is real hospitals of the same state in the same `BedCount` band (<100, 100-299,
  300+), widened to the state under five. The demo facility is a demo account and the panel says so. `GET
  market-intel/buyer-targets` (admin Buyer targets tab, D9) names hospitals and nursing homes, merged with the NpiData employer
  list by normalised name + city + state only (`BuyerStatistics.MatchKey`; no fuzzy matching) and enforced site-admin in the
  service (`GetCallerSiteAdmin`). CMS hospital names are abbreviated, so the match rate is low by design; unmatched rows are shown.
  **Rural/urban is geography, not the cost report's field.** `RuralUrban` comes from the report's Medicare CBSA (state rural codes are
  99900 and above), else the county's own CBSA (none = outside every metro/micro area = rural). The report's "Rural Versus Urban" is a
  Medicare payment class that metro hospitals reclassify out of (42 CFR 412.103; 802 of the 2,702 it calls rural are metro), so it is kept
  apart as `MedicareRuralClass` and shown only as a note where it differs. Migration `AddHospitalMedicareRuralClass`; reseed.

## Where this differs from the sister platform

These are product differences, and all deliberate. Structure is governed by standards.md, not the sister platform.

1. **Five application stages** instead of the sister platform's larger set. See above.
2. **Discipline is an independent axis**, not a specialty roll-up. the sister platform's `Category` became
   `Discipline`, and `Job` carries both ids.
3. **`CompUnit` has a `Week` member**, because LocumTenens quotes weekly rates.
4. **The SEO URL shape** matches locumtenens.cc's four-segment job URL rather than the sister platform's.
5. **No mobile app.** the sister platform has a Flutter client; there is no equivalent here. `DeviceToken` and
   `DevicePlatformConstants` exist anyway, because the notification seam needs recipients and the
   website can register a Web Push subscription; `.Android` and `.Ios` are unused.
6. **One license table, one reference table.** the therapy board has separate `CandidateLicense` and
   `CandidateReference` tables because it has no resume parser. Here those columns were added to
   the existing parsed-resume tables, separated by `AutoGenerated` — two near-identical tables
   would mean two answers to "is this clinician licensed in Texas?".
7. **Seat roles are not in the token.** the sister platform and the therapy board both enforce them in the service
   layer too; this file says so explicitly because it is the kind of thing somebody "fixes" by
   adding a role claim.
8. **No secrets in the repo.** the sister platform has a working `Jwt:SigningKey` committed in
   `appsettings.json` and a live remote PostgreSQL connection string with its password in
   `MockData.TestHarness/appsettings.development.json`. **Neither was copied.** The signing key
   ships empty and `Startup` refuses to boot without one. Do not paste the sister platform's values in to make
   something run.

## Where this deliberately deviates from standards.md

Each of these was considered and chosen. **Do not fix any of them back** without the reason
having gone away.

1. **No `Unknown = 0` enum member.** Adding one would renumber every stored value.
2. **Two kinds of index stay fluent `HasIndex`.** The `(ClinicianId, SortOrder)` index on the
   13 parsed-resume tables, because both columns are inherited from `ClinicianParsedItemBase`
   (standards.md §3 exception (b)); and the three UNIQUE composites, because
   `IndexedAttribute(name, columnIndex, isUnique)` in Nullref.EFCore.Extensions 2026.922.700 assigns
   `IsUnique = IsUnique` and so silently builds a **non-unique** index. Revisit when the package is
   fixed.
3. **Single-column indexes are written named** (`[Indexed(name: "JobFacilityId", columnIndex: 0)]`)
   where the column is also in a composite: the package honors only a bare `[Indexed]` when a
   property carries both forms.
4. **The API does not use `StandardConfig`.** It clears the configuration sources, which would
   also discard the settings `WebApplicationFactory` injects for the integration tests.
5. **Optional query values with a C# default are not `[Required]`** (`take = 8`,
   `includeArchived`, `isArchived`): on a top-level parameter `[Required]` makes ASP.NET answer 400
   when the key is absent.
6. **`IFormFile` has no `[FromForm]`** — Swashbuckle 6 throws generating the operation.
7. **No `PermissionConstants` / `[HasPermission]`.** This platform authorizes with
   `[Authorize(Roles = …)]` plus seat roles enforced in the service layer; the convention test
   requires an explicit `[Authorize]`/`[AllowAnonymous]` instead.
8. **Single-tenant** (`ContextBase`), so standards.md §7's tenancy rules do not apply.
9. **No `ReadSecondary()`** — there is no read replica.
10. **No Hangfire / `BaseTask`** — there is no job scheduler, which is why
    `SavedSearchService.DispatchAlerts` is written and unwired. The one recurring job that does run, the
    Rate Benchmarks daily snapshot, is a `BackgroundService` (`WebsiteApi/HostedServices/RateSnapshotWorker`,
    the same pattern as `HirehubSyncWorker`), chosen over Hangfire on purpose; it runs on every API instance,
    which is safe because `ComputeSnapshot` rewrites its day idempotently.
11. **`GetUnreadCount` returns `UnreadCountModel`**, not an `int`, because the CQRS generator cannot
    handle a value-type result. `GET /message/unread-count` answers `{"count": n}`.

## Known gaps

- **Rate Benchmarks: built and tested on Linux only.** 77 service tests, `RateBenchmarkControllerIT` and the
  resolver regression test pass; the migration `AddLicensePlannerAndRateBenchmarks` (License Planner had none)
  was scaffolded and `has-pending-model-changes` is clean, but never applied to PostgreSQL. The seeded
  snapshot **history** (13 weekly points) is invented demo data, written only by `MockDataSeeder`; real
  history starts the day the worker first runs. The `pay-benchmark` rate-limit policy has no test (the shared
  factory pins the limit high). The GSA table is one fiscal year of the published file, loaded by the seeder;
  there is no refresh job (see `docs/rate-sources.md`). `standards.md` was not available when this was built.
- **Resolver bug fixed:** `Resolve(Guid? id)` on the five resolvers called itself (overload resolution picked the
  class's own overload) and overflowed the stack on any non-null id; it now calls the base `Resolve(Guid)`.
  `EveryResolver_ANullableIdThatHoldsAValue_FindsTheRow` pins it.

- **The HireHub port (Admin > HireHub, `Integrations.Hirehub`) has not been built, tested or run** — no
  .NET SDK was available when it was written. First: `dotnet build LocumTenens.slnx` and `dotnet test`
  (the new test project is `Integrations.Hirehub.Tests`; `ServiceInstallerTests` and
  `AdminHirehubControllerIT` also cover it). The migration `AddHirehubIntegration` and its snapshot
  entries were **written by hand** (copied from the therapy board's scaffold and adapted); regenerate to
  check — `dotnet ef migrations add Check -p . -s . --context DataMigrationContext` should produce an
  empty `Up()`, then `migrations remove`. `ApiSpecTest` rewrites `Website/openapi.json` in Debug and
  fails in Release while it is stale: run the API tests in Debug, then `npm run generate:api` (the
  website's `api-schema.d.ts` carries a hand-edit of the HireHub schemas until then).

- **Verified only on Linux.** Build and all four suites pass (531 Services.Core.Tests + 149
  WebsiteApi.Tests + 35 WebsiteApi.ValidatorTests + 212 Hirehub.Tests; three skips in the first two
  suites, plus the rate-limit gap skips) with .NET SDK 10.0.401 in a
  Linux container. Nothing has yet been built or tested on the Windows host, and the website's
  `node_modules` there needs a fresh `npm install` before `npm run verify` will run.
- **Two seat-management bugs — fixed 2026-10-25, not yet compiled or run** (see the
  Services.Core.Tests `AGENTS.md`): `FacilityUserService.Delete` now retires an inactive seat's
  tokens too, so revoking a pending invitation kills the link; and `UpdateRole` passes
  `seatRemains: true` to `EnsureFacilityKeepsAnAdmin`, so a sole Admin can no longer demote
  themselves. Both pinned tests were un-skipped; run them on the first real build.
- **Migrations have only been verified on a local PostgreSQL.** All nine are applied to a Windows
  PostgreSQL 17.7 database (2026-12-29); the Lightsail one has not been checked. Databases older
  than the re-squashed `InitialCreate` must be recreated first (see [Database](#database)).
- **No CI.** `npm run verify`, `dotnet test` and `ApiSpecTest`'s Release-mode staleness check exist
  but nothing runs them automatically.
- Prettier is configured but not yet applied repo-wide, and ESLint reports 36 warnings.
- Static helpers and models still read `DateTime.UtcNow` rather than `IDateService`:
  `Job/Utilities/Extensions.ToPostedDaysAgo`, `Clinician/Utilities/ProfileCompleteness`,
  `AnalyticsQueryModel`, `ProposeInterviewModel`, `CreateOfferModel` and `TokenService`.
- `Create*` actions return 200 via `Ok()` though `DefaultApiResponses` documents 201.
- An unknown sort field in `order` is a 500; it should be a 4xx.
- `[EnumConstraint]` produces no `CHECK` constraint in the database — enum values are validated
  in code only.
- `Nullref.Common.Testing` is pinned in `Directory.Packages.props` but not referenced by any project.


## Repository front page, license and deploy files (2026-12-29)

Asked by Chris Davis. `README.md` is the GitHub front page; its images are cropped copies in
`documentation/readme/` of `documentation/video/shots/`. `LICENSE` is PolyForm Noncommercial 1.0.0,
the same text as the sister projects.

- **Deploy files are in `deploy-private/` (gitignored).** They exist only on machines that have them,
  so back the folder up outside git. The history squash on 2026-12-29 removed the old copies
  from the branch; `.e2e-bundle/` (private packages, release settings) is untracked and ignored for the same reason. The scripts set `ROOT` to the parent folder; they were
  path-edited but **not run against the server** since the move.
- **Feeds.** `Nullref.*` restores from https://nuget.nullref.io. `Nullref.Docuparse.*` is private:
  **never publish it to a public feed** (Chris Davis, 2026-12-29). A machine without `C:\code\nullref-nuget` cannot restore.
- A newer generated client can add fields to a model. The HireHub candidate privacy test therefore
  checks which properties are **populated**, not which exist.
- Fixed 2026-12-29: every site on the server was serving an expired certificate. certbot had renewed them,
  but nginx had not been reloaded since 2026-10-27. A daily reload now runs from the `ubuntu` user's
  crontab (04:17 UTC, logs under the `nginx-cert-reload` syslog tag; added with Chris Davis's approval). Open:
  `npm run smoke` failed on this Windows machine waiting for `127.0.0.1:5684` while the dev server was
  answering on `localhost`; restore reports known-vulnerability warnings (HtmlSanitizer, AngleSharp,
  System.Security.Cryptography.Pkcs, Microsoft.Bcl.Cryptography).

## When you change something

Update the relevant `AGENTS.md` — this one for anything cross-cutting, the project's own for
anything local — in the same change, correcting stale statements in place rather than appending a
contradiction. A convention that lives only in the code is a convention the next person breaks. A
new deviation from standards.md goes in the list above with its reason.

The technical documentation site in `documentation/tech-docs/` explains the same system at length.
When a change alters something it describes, update its page source in `tech-docs/_src/parts/` and
rebuild (`python build.py` in `_src/`); `python build.py --stale` lists the pages whose source
files changed since it was last verified. See `documentation/tech-docs/AGENTS.md`.

When an endpoint changes, commit the regenerated `openapi.json` and `src/lib/api-schema.d.ts`
in the same change: run the API tests in Debug (`ApiSpecTest` rewrites the spec), then
`npm run generate:api`.

## Rebrand to a mock site (2026-12-29)

Asked for by Chris Davis: no reference to the company the original brand belonged to anywhere the site or repository shows
it, fictional leaders, a new logo, phone 800.555.1212 and fake email. The name LocumTenens stays.

- **Portraits are drawn, not downloaded.** Chris asked for photos from a public source; real people
  under invented names would appear to be executives they are not, so original SVGs were used instead.
- New mark (pin and cross), indigo palette in both themes, no ".com"/".cc" in the wordmark.
  `locumtenens.cc` is still the deployment's address in settings and the tour's address bars.
- Removed material, including the mailer PDFs and targets list, is copied to
  `C:\code\locumtenens-backup` on this machine. `Claude outputs/` was deleted from the repo folder
  after its backup copy was compared; it and `.dev.md5` are ignored.
- Matches on that company's name left on purpose are city, county and surname data.
- Screenshots retaken with the capture scripts. Stale video frames were deleted.

Open: the live site is not redeployed, and its walkthrough video still shows the old brand; GitHub
holds the old content until this is committed and pushed, and its pull request ref after that; the
GA4 tag `G-5XDWF8FV9Q` is unchanged because its owner is not known; `capture-demo.mjs` gets a 400
from create-from-template (`startDate` format) and falls back to duplicating a posting.
