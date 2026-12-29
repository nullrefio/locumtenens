# AGENTS.md

## What this is

The service layer — all the business logic, all the authorization. The API above it passes route
values and bodies through, as MediatR requests generated from these interfaces, and nothing else;
the data layer below it holds no rules. If a behavior is worth arguing about, it is implemented
here.

## Layout

```
ServiceBase.cs        IServiceConfiguration, ServiceConfiguration, ServiceBase, UserContextModel
DbExtensions.cs       Query count caching
Resolvers/            Per-request memo of each taxonomy table
Features/<Feature>/
  Models/             Request and response models. Never entities.
  Services/           <Feature>Service.cs - the I<Feature>Service interface and its class
  Utilities/          Extensions.cs — the entity → model mappers
```

Features: `Analytics`, `Auth`, `Clinician`, `ClinicianCredential`, `ClinicianDocument`,
`Facility`, `FacilityUser`, `AdminHirehub`, `Interview`, `Job`, `JobApplication`, `JobTemplate`, `Location`,
`LicensePlanner`, `Message`, `News`, `Notification`, `Offer`, `RateBenchmark`, `SavedSearch`, `StaticData`.

`Location` is the odd one out: no models, no mappers, one interface. See **Geocoding** below.

`ClinicianDocument` is the resume upload: it stores the file, runs it through
`Nullref.Docuparse.Parsing` and writes the result into the parsed-resume tables. Two pieces are
worth knowing before touching it:

- `Utilities/ResumeImporter.cs` is the whole entity mapping, and it **saves nothing** — the
  caller owns the transaction, so a parse lands whole or not at all. It fills profile scalars
  only when they are empty and only ever adds to `LicensedStateAbbrs`: the parser never
  overwrites something a person typed. Every string is truncated to its column width rather than
  validated, because a 900-character "employer" is a parse artifact and failing the upload over
  one is the wrong trade when the other forty rows are fine.
- **The parse runs inline, in the upload request.** Docuparse takes a second or two and the
  clinician is waiting on the page, so a background worker would buy a spinner and a polling
  endpoint and nothing else — and there is no worker host here to run it in (same call
  `SavedSearchService` makes about alerts). **A parse that throws does not fail the upload**: the
  document is what the clinician asked to store, the failure is recorded as a warning on the row,
  and the response comes back with empty sections and something honest to show for it.
- **On Linux, work history and education come back empty.** Docuparse's structured pass needs the
  Windows-only `SrpAllInOne` native library; on Linux it reports a warning and skips those
  sections. Everything else still parses. See "Docuparse's structured pass is Windows-only" in
  `src/AGENTS.md` — an empty `Employment` list in a test run on Linux is that, not a mapping bug.

`RateBenchmark` answers "what does this job type pay": `RateSnapshotService.ComputeSnapshot(day)` (idempotent, rewrites the
day; `PruneOld`) writes `PayRateSnapshot` rows for eight axis combinations (discipline, specialty, state each kept or rolled
up) per comp unit; each open posting contributes the midpoint of its band; P25/median/P75 use `RateStatistics.Percentile`
(type-7 interpolation, in `Infrastructure` so the seeder shares it); a cell under `RateBenchmarkSettings.MinimumPostings` (5)
is never written. `RateBenchmarkService` has `Get` (fallback chain Requested → DisciplineInState → SpecialtyNationally, the
level is reported, units are never mixed), `GetTrend`, `Calculate` (`Utilities/PayCalculator`, gross only), `GetPerDiem`
(GSA fiscal year from Oct 1, falls back to the latest loaded year; AK/HI/PR/GU/VI/AS/MP have none), and the facility-only
`CheckRate` and `GetUnderpriced` (a job is compared like for like: its own discipline+specialty+state cell first).
The GSA figure is a reference and is never added to pay. The generated queries are `{Method}RateBenchmarkQuery`;
`IRateSnapshotService` has no `[QueryMethod]` (the hosted worker calls it directly).

`LicensePlanner` is the rules engine behind the license planner. `Utilities/LicensePlannerEngine.cs` is a pure function (no
`DbContext`, the caller passes the clock); `LicensePlannerService` loads rows and maps results. Its four reads are `[QueryMethod]`s
(`Evaluate`, `GetMine`, `GetCompacts`, `GetRequirement`; generated as `EvaluateLicensePlannerQuery` etc.).
`Utilities/LicensePathCalculator.cs` is the shared, **batched** entry point other features use when they only need the path
for a known (clinician, credential, state): it loads states, the compacts for the credentials asked about, the clinicians'
home states and profile abbreviations, and their license rows once, then calls the engine in memory with just the target state.
It mirrors `GetMine`'s inputs (license rows, else `LicensedStateAbbrs`; home state is `Clinician.StateId`) and returns no entry for
a caller that is not a clinician. Two consumers, deliberately not the service (which would evaluate all 60 states to read one):

- `JobModel.LicensePathForCaller` is set on the two public detail reads only (`JobService.Get(Guid)` and `GetByReferenceId`). Null
  when signed out or not a clinician. List and search reads never compute it, to avoid an N+1; `JobListModel` has no such field.
- `JobApplicationService.Get` stamps `JobApplicationListModel.LicensePathForJob` on each card of the page (one query for the page's
  job disciplines/states, then one batched calculation) and honours `JobApplicationListQueryModel.CompactEligible` (LP-D8, a filter
  separate from the client-side "licensed in this state" and never merged with it). `true` keeps applicants whose path is
  `AlreadyLicensed`, `CoveredByMultistate`, `CompactPrivilege` or `CompactExpedited`; `false` keeps the rest. The path is not a SQL
  column, so the filter first evaluates every application the other filters leave, then narrows the real query to the matching ids.
  That is fine for one facility's inbox; revisit if an inbox ever reaches tens of thousands of rows.

`News` is the simplest feature in the layer — one entity, no foreign keys, anonymous reads only
(`NewsService`, gated the same way `StaticDataService` is). It backs the public News page: fictional
articles written for this mock site and seeded by MockData.

## Market data (`Features/MarketData`)

`MarketDataService` reads the reference tables the seeder loads and answers `GetSources`, `GetProfessions`,
`GetStateMetric`, `GetPostingsIndex`, `GetShortagePay`. Every response carries the `MarketSourceModel`s its figures came
from. `MarketProfessionMap` maps the 16 offered professions to HRSA's profession name, the BLS SOC code and the board's
discipline and specialty codes (the demo-postings count for the scatter). Rules: a missing value stays `null`
(never zero); BLS `#` (top-coded) is `MedianNote`, not a number; hospital contract labor is
`ContractLaborOnSalariedReports / TotalSalaries` with at least 5 reports; nursing-home share is direct-care hours only;
`StateId` null means national. Podiatrists are not offered (no state values). Tests in
`Services.Core.Tests/Features/MarketData`.

Phase 2 (`MarketDataService.Counties.cs`): `GetCountyShortage(state, discipline)` lists every county of a state with its
designation (`IsDesignated` false means no live designation, never a zero score) and the demo-posting count;
`GetLocationInsight(jobReferenceId)` explains one posting's county (three shortage kinds, rent and income, state price
parity, the state's 2038 outlook for `MarketProfessionMap.FindForPosting`). `JobService.AttachShortageAreas` fills the
primary care badge fields on list and detail models; the `ShortageArea` filter keeps jobs whose county has a primary care
designation. `JobService` sets `CountyFips` from the ZIP on create, update and duplicate (`ZipPlaceIndex.CountyFipsOf`).

### Geographic split, projection and pay context

- `CountyShortageModel` and `LocationShortageModel` carry `IsGeographic`/`HasGeographic`, `GeographicScore`, `Coverage` (Whole or
  Partial) and `OtherScore`; the counts are `GeographicCount`, `GeographicWholeCount`, `OtherOnlyCount`. `JobService.AttachShortageAreas`
  and the `ShortageArea` filter use only `HasGeographic` rows; `JobListModel.PrimaryCareShortageCoverage` replaced the old geographic flag.
- `MarketDataService.GetProjection` (`Services/MarketDataService.Projection.cs`): profession key plus optional state slug or abbreviation
  (422 when unknown); rows with neither supply nor demand are dropped, so a state HRSA does not cover has `HasData = false`.
- `RateBenchmarkService.GetPayContext` (`Services/RateBenchmarkService.PayContext.cs`, the service is `partial`): `OccupationMap` for the
  SOC, the BLS state and national rows, the advertised snapshot (same fallback levels as `Get`) converted to hourly, BEA parity,
  and `DemoPayFactor` from `WageFactor.Compute` (the factor the seeder applied; `DemoPayFactorIsFallback` when 29-0000 or 1.0 stood in).

## Geocoding, and what happens when it is not there

`Features/Location/Services/ILocationLookupService.cs` turns a place — a ZIP or a "city, state" pair —
into a coordinate. Only a term that is all digits/hyphens (a ZIP) or contains exactly one comma is
sent; a bare city name returns `null` without a call, and the search falls back to the substring
match. The real implementation calls the GeoLocation ApiGateway
(`C:\code\Nullref.GeoLocation`) at `GeoLocation:BaseUrl`, default `http://localhost:5200`, through
its generated `LocationClient`. The ZIP-versus-city-versus-fuzzy decision is delegated to that
service rather than reimplemented here: it already makes exactly that decision for its own
endpoints, and two parsers would be two parsers to keep in step.

Two callers:

- **`JobService.Create`/`Update`** resolve `Job.Latitude`/`Longitude` on every save, from `Zip`
  first and then `City` + the state abbreviation. There is no coordinate field on any write model.
- **`JobService.ResolveCityToRadius`** turns the search page's free-text city box into a radius
  search around the resolved point, and clears `query.City` when it succeeds so the two filters are
  never both applied. Someone searching "62701" wants jobs *near* Springfield, not jobs whose city
  column contains those digits.

**`ResolveCoordinates` never throws.** A 404 from the ApiGateway, a timeout, or nothing listening
on the address at all all return `null`, and both callers have a fallback: a job write stores no
coordinates (and so never matches a radius search), and a job search falls back to the substring
match on the city column it always had.

**Production:** `deploy-private/docker-compose.yml` sets `GeoLocation__BaseUrl` to `https://geolookup.cc` (override with
`GEOLOCATION_BASE_URL` in the server's `.env`). The `localhost:5200` default only applies to local development.

**Nothing in this repo hosts that service.** With nothing on `GeoLocation:BaseUrl` the platform
keeps working with the radius facet quietly inert and every job write geocoding to `null`. That is
the intended failure mode and also the hardest one to notice, which is why it is written down here
as well as in `GeoLocationSettings` — do not rely on the radius search in an environment where you
have not checked that the ApiGateway is actually running.

## NPI registry (npidata.cc)

Three feature slices in `Services.Core` use the open NpiData API (`https://npidata.cc`, source in
`C:\code\npi`). **Only the server calls it; the browser never does.** Settings: `NpiData` section,
`Infrastructure/NpiDataSettings` (`BaseUrl` default `https://npidata.cc`, timeouts, worker switches).

- `Features/NpiData` - `INpiDataGateway`, the only door. Never throws: an outage returns
  `NpiVerifyOutcome.Unreachable` / `null`. Uses `ProviderClient` from `Nullref.NpiData.ApiClient`
  for verify and provider lookup, and `MarketClient` for employers.
  **Market briefs are read as raw JSON on purpose.** The published client package wires NodaTime
  date handling into only the Provider, Taxonomy, ImportRun and Facility clients, so the generated
  `MarketClient` cannot deserialize any brief (each has `asOf` dates). Found against the live API;
  fix it in the package (`ClientBase.cs`) and the raw read can go.
- `Features/NpiCheck` - `INpiCheckService`: the clinician's NPI + last name checked against the
  registry (`POST api/v1/npi-check`). Stored on `Clinician.NpiCheckStatus` (`NotChecked`/`Matched`/
  `NotMatched`), `NpiCheckedAt`, and the registry's practice state and primary specialty (nothing
  else is read in). **An unreachable registry changes nothing** and is reported as
  `RegistryReachable = false`; it is never stored as "not matched". The exclusion flag is returned to
  the clinician once and never stored or shown to a facility; a facility sees only the status on an
  applicant (`JobApplicationModel.ClinicianNpiStatus`). Changing the NPI or last name resets the result
  (`NpiCheckRules.ResetIfIdentityChanged`, called from `ClinicianService.UpdateProfile`). A second
  check inside one minute returns the stored result; the background job re-checks results older than
  30 days. Matching is exact, no fuzzy matching.
- `Features/MarketIntel` - `IMarketIntelService`: the registry supply brief for a specialty and state
  beside our open postings (`GET api/v1/market-intel/brief`, anonymous) and the largest employers
  (`GET api/v1/market-intel/targets`, **site admins only**, enforced in the service). A brief is read
  from `NpiMarketSnapshot` and never waits on the registry: upstream state briefs take 9-17 s and a
  national one about 28 s. `WebsiteApi/HostedServices/NpiRegistryWorker` refreshes them (most
  demanded first, `MaxBriefsPerRun`) and re-checks NPIs, first run two minutes after startup and then
  every `WorkerIntervalHours`. Employers are live and took about 12 s in testing.
- `MarketIntel/Utilities/NpiSpecialtyMap` pairs 123 specialties with a registry specialty: 28 matched by
  name originally, plus 95 reviewed on 2026-11-01 (each checked against the live registry list and answered
  by `market/{slug}`). The rest have **no brief** (the model says so) rather than a guess.
  `docs/npi-specialty-map.draft.csv` records the review: `mapped`, `rejected` (7, wrong thing measured),
  `hold` (7, two registry specialties fit) and `ambiguous`/`none` untouched, each with a `review_note`.
  Where two registry rows fit, nothing is summed; the specialty gets no brief. Note: only 12 briefs are
  refreshed per pass (`MaxBriefsPerRun`), busiest postings first, so rarely posted specialties fill in
  over several days or when `MaxBriefsPerRun` is raised. `general-surgery` maps to the
  registry's broad `surgery` group, the loosest pairing. Known upstream problem: `market/family-medicine`
  returns HTTP 500, so `family-practice` stays "not loaded yet" until that is fixed.
- Honest limits: registry data is public NPPES data, graduation years are known for about two thirds
  of physicians (the brief carries `KnownGraduationShare` so the retirement figure is read with it),
  and an NPI match means "an active provider with this NPI and last name exists", not that this person
  is the one typing.

## Seat roles are enforced here, not on the route

`FacilityUser.Role` is not in the bearer token, so the API cannot gate on it and does not try. Every
facility write resolves the caller's seat and refuses a deactivated one and a
`FacilityUserRoleConstants.Viewer` — `JobService.GetCallerJobWriter` is the pattern, and `JobTemplateService`,
`InterviewService`, `OfferService`, `JobApplicationService`
(`GetCallerApplicationWriter`, guarding `UpdateApplicationStatus`/`UpdateApplicationArchived`) and
`FacilityService` (`GetCallerFacilityWriter`, guarding `UpdateOwn`) all follow it (tech-docs backlog
G-S3, closed). Seat management itself is `Admin` only, and
`FacilityUserService` additionally refuses anything that would leave a facility with no active
admin.

A client hiding a button is a courtesy. The API refusing the write is the rule.

## Site admins and the HireHub admin facade

`DatabaseService.GetCallerSiteAdmin()` is the gate for everything in the Admin section: the caller's
seat must exist, be active and have `IsSiteAdmin` (else `ForbiddenException`). It reads the database
on every call instead of trusting a token claim, so revoking the flag or deactivating the seat takes
effect immediately. `AdminHirehubService` is a thin facade over `IHirehubConnectionService` and
`IHirehubSyncRunService` (in `Integrations.Hirehub`, which this project references); it only records a
sync request — the background worker does the sending.

## The seams: written, and wired to nothing

Two interfaces exist so the platform can be finished without pretending it already is. Replacing
either means adding `[ScopedLifetime]` to the new class and **removing it from the old one in the
same commit** — two `[ScopedLifetime]` implementations of one interface is a silent last-one-wins
rather than an error.

| Seam | Default | What is missing |
|---|---|---|
| `INotificationService` (`Features/Notification`) | `LoggingNotificationService` — resolves recipients and their live `DeviceToken` rows for real, then logs what it would have sent | Nothing turns a `NotificationMessage` into an FCM, APNs or Web Push request. There are no push credentials in this solution |
| `IPasswordResetDelivery` (same slice) | `LoggingPasswordResetDelivery` — logs the token at **Warning**, saying so | Nothing emails it. A reset token in a log file is a reset token anyone with log access can redeem. The same seam carries facility seat invitations |

`LoggingNotificationService` **never throws**. A notification is a side effect of an operation the
caller already committed, so failing a status change because a push could not be delivered would be
the wrong trade every time.

`SavedSearchService.DispatchAlerts` is the job-alert sweep. It is written, and **nothing calls it**
— there is no scheduler, no Hangfire and no hosted service here. It is deliberately a plain service
method rather than an endpoint, because a scheduled job calling a public endpoint is a scheduled
job with a credential to leak, and because "the system" is not a caller this layer has any way to
authorize.

## The caller

**Services never take the caller as a parameter.** The calling account is
`_userContextService.UserId` — a `Guid` that is either a `Clinician.Id` or a `FacilityUser.Id`,
the only two login-able types — which `UserContextMiddleware` puts there once per request from
the validated bearer token. That is why a service can trust it without the controller passing
anything.

A caller id that travels as an argument is a caller id that a future call site can get wrong,
and every authorization check in this layer depends on it being right. An anonymous request
leaves it at `Guid.Empty`, which matches no account row; the routes that need a caller are gated
by `[Authorize]` above.

The pattern for resolving it is a private helper per service — `GetCallerFacilityId()`,
`GetCallerPartyId()` — that throws `ForbiddenException` when the caller is not the type the
service serves. A clinician's token on a facility endpoint gets a 403, not an empty result.

## Registration

`[ScopedLifetime]`, discovered by `InstallServicesAllAssemblies`. There is no installer list to
add to, which is convenient right up until someone forgets the attribute: that is not a compile
error, it is a runtime failure on the first request that touches the service.
`WebsiteApi.Tests/ServiceInstallerTests.cs` resolves every service in this layer for exactly
that reason, and `WebsiteApi.ValidatorTests` fails any service class without the attribute.

**`UserContextModel` deliberately has no `[ScopedLifetime]`.** `Startup` registers it scoped and
forwards `IUserContextService` to the same instance; the attribute registered it a second time, so
the middleware wrote the caller into one instance and the services read the other. Do not add it
back — `ServiceConventionTests.UserContextModel_IsNotAttributeRegistered` in
`WebsiteApi.ValidatorTests` fails if you do, and so does the runtime check
`ServiceInstallerTests.TheUserContextIsOneInstancePerScope_UnderBothShapes` in `WebsiteApi.Tests`.

## `IServiceConfiguration`

Every service's first constructor argument, and the only way it reaches shared infrastructure.
`ServiceBase` unpacks it into `_context`, `_userContextService`, `_logger`, `_localCache` and
`_dateService`; the resolvers are reached through `_serviceConfiguration`.

| Member | Type |
|---|---|
| `Context` | `DataContext` |
| `LoggerFactory` | `ILoggerFactory` |
| `UserContextService` | `IUserContextService` |
| `LocalCache` | `ICacheProvider` |
| `DateService` | `IDateService` |
| `DisciplineResolver`, `SpecialtyResolver`, `StateResolver`, `RegionResolver`, `JobTypeResolver` | the taxonomy resolvers |

`ServiceConfiguration`'s constructor takes them in that order. A service must not inject any of
these a second time alongside `IServiceConfiguration` (a validator test enforces it). Anything
else a service needs — `ILocationLookupService`, `INotificationService`, `IPasswordResetDelivery`,
`ITokenService` — is a further constructor argument after it, and adding one means updating
`TestBase` and the construction calls in `Services.Core.Tests` in the same change.

**The clock is `_dateService.CurrentDate`, never `DateTime.UtcNow`.** `Startup` registers
`IDateService` as a singleton `DateService`; `TestBase` passes its own `DateService`, whose
`Function` a test can replace to pin "now". See Known gaps for the places that still read the
system clock.

## CQRS: the interfaces generate the API's requests

Every controller-facing interface method carries `[QueryMethod]` (a `Get...` read) or
`[CommandMethod]`. `Nullref.Analyzers.CommandQueryGenerator`, a Roslyn source generator, turns
each into a `{MethodOrAlias}{Noun}Query` or `...Command` record in `Features.<Folder>.Queries` /
`.Commands`, plus its handler and registration — nothing is written to disk, so do not look for
the files. Noun is the interface name minus `I`/`Service`. So `IJobService.Get(JobListQueryModel)`
is `new GetJobQuery(query)`, `IMessageService.Send` is `new SendMessageCommand(conversationId,
model)`, `IOfferService.GetForClinician` is `new GetForClinicianOfferQuery()`.

What that means when adding or changing a method:

- **Overloads need an alias** or their generated types collide: `[QueryMethod("Find")]` on
  `Get(Guid)` gives `FindJobQuery`, `[QueryMethod("FindMine")]` on `GetMine(Guid)` gives
  `FindMineJobQuery`.
- **Method names do not repeat the type** (standards §8): `IFacilityService.Get`, not
  `GetFacility`; `IPasswordService.RequestReset`/`Reset`; `ITokenService.Create`. The generated
  name already carries the noun.
- The generated request's constructor calls `.Validate()` on any `IValidatableObject` argument and
  throws `ArgumentNullException` for a null reference argument. The handler throws
  `NullReferenceException` on a null result, and only `Guid`/`Unit` results are exempt, so **a
  value-type result (`int`, `bool`) does not compile**. That is why
  `IMessageService.GetUnreadCount` returns `UnreadCountModel { Count }` rather than an `int` — do
  not unwrap it; the wire shape `{"count": n}` is what the website reads.
- Not CQRS, on purpose: `ISavedSearchService.DispatchAlerts` (background, no caller),
  `ITokenService`, `ILocationLookupService`, `INotificationService`, `IPasswordResetDelivery` and
  the resolvers. They are called by other services, not by a controller.

## Resolvers

A resolver is a per-request memo turning a key — an id, a URL slug, a credential code — into a
taxonomy row. In practice they are keyed by id: the website resolves SEO URL segments to ids
itself (`src/lib/lookups.tsx`) and the job search receives GUIDs, so the string overloads below are
used today only to match state names read off a parsed resume. The taxonomy is 257 specialties, 34
disciplines and 59 states; reading it once per request and answering from memory is the difference
between one round trip and several.

Two accept more than one spelling, deliberately:

- `SpecialtyResolver.Resolve(string)` takes the stored slug *and* the public `-jobs` suffixed
  form, because the URL carries the suffix and the column does not.
- `DisciplineResolver.Resolve(string)` tries the slug and then falls back to the credential
  code, because a job detail URL's second segment is the code (`/allergy-jobs/dnp/…`).
- `StateResolver.Resolve(string)` takes the slug *or* the two-letter abbreviation — the
  landing-page routes pass slugs, the search filter passes abbreviations.

All of them return `null` rather than throwing for an unknown segment; the page 404s.

## Conventions

- Models are one-way: request models have public setters and `IValidatableObject`; response
  models have `internal set` and are built only by the mappers in `Utilities/Extensions.cs`.
  **An entity never leaves this layer.**
- **No `System.DateTime` on any model that crosses the API — request or response.** Entities keep
  UTC `DateTime`; every model property uses NodaTime instead — `LocalDateTime` for a timestamp,
  `LocalDate` for a date with no time component (availability dates, license/education/employment
  date ranges). The mappers in `Utilities/Extensions.cs` convert at the boundary with
  `.ToLocalDateTime()` / `.ToLocalDate()` going out. `Startup` already calls
  `ConfigureForNodaTime()` on the API's JSON options, and NodaTime's `LocalDate`/`LocalDateTime`
  structs carry their own `TypeConverter`, so `[FromQuery]` binding (see `JobListQueryModel`)
  works with no extra plumbing. Every model — request and response — implements `IModel`
  (response models via `AbstractValidatableModel`), and no model references an entity type.
- Model attributes are complete, because the validator tests check each one: `[MaxLength]` on
  every string, taken from the entity's `MaxLengthValues` or a nested `MaxLengthValues` on the
  model rather than a magic number (`ModelMaxLengthValues.UnboundedText` from Infrastructure for a
  string fed from a `[MaxLengthUnbounded]` column; `PasswordPolicy.MaximumLength` for passwords);
  `[EnumDataType]` on every enum property; `[LocalDateRange]`/`[LocalDateTimeRange]` on every
  NodaTime property; `[Required]` on every non-nullable value type of an input model; `[AutoTrim]`
  only on an `IValidatableObject`; a `[ReadOnly(true)]` model is never an input and has no public
  setters. A resolved `DateTime` a model needs internally stays `internal`
  (`AnalyticsQueryModel.ResolvedFrom`/`ResolvedTo`) so it never reaches the wire.
- **Never use `.ToDateTimeUnspecified()` to go back onto an entity.** It drops the `Kind` to
  `Unspecified`, and Npgsql then rejects the value against a `timestamp with time zone` column
  (or silently mishandles it) instead of failing loudly at the point the bug was introduced. Convert
  the incoming NodaTime value to UTC explicitly instead — e.g. `.InUtc().ToDateTimeUtc()` (for a
  `LocalDate`, via `.AtMidnight()` first) — so the entity gets a proper UTC `DateTime`.
- Call `model.Validate()` as the first line of any method taking a request model. It throws
  `RequestValidationException`, which the API maps to a **422** `UnprocessableEntityResponseModel`
  with field errors. (A 400 is ASP.NET's own attribute validation, before the service runs.)
- Use the functional EF helpers instead of hand-rolling the same shapes:
  `.ThrowIfNotFoundAsync()`, `.ThrowIfExistsAsync()`, `.Mapper()`, `.ToListModel()`,
  `.ToPagedModel()`, `.ApplySort()`, `.WhereAnyMatch()`, `.WhereNotNull()`,
  `.WhereNotNullOrEmpty()`. Text search is `WhereContainsCi` (in `DbExtensions.cs`;
  `ApplySearch()` exists but nothing calls it) — never `.ToLower().Contains(...)` on a column, and never a raw `Contains`:
  every string column has the non-deterministic `ci_collation`, and PostgreSQL throws `0A000` for
  `LIKE` against it.
- Exceptions, not status codes and not null: `ForbiddenException` (403),
  `EntityNotFoundException` (404), `RequestValidationException` (422), `EntityExistsException`
  and `EntityInUseException` (409).
- Lazy loading is off, so every navigation a mapper touches needs an explicit `Include`. The
  shared include sets live as extensions — `WithCardIncludes()`, `WithDetailIncludes()` — so a
  new call site cannot forget one.
- A dashboard is **one** request. `GetClinicianDashboard` and `GetFacilityDashboard` assemble
  counts, recent rows and recommendations server-side rather than letting the page make six
  calls and visibly assemble itself over the first second. Both project once and count in memory
  rather than issuing five `COUNT`s over the same rows.

## Rules worth not rediscovering

- **A null `FacilityNote` means "leave it alone"; an empty string means "clear it".** The board
  sends a status change on every card drag, and an empty string there would quietly wipe whatever
  the recruiter had typed — the kind of data loss nobody notices until it matters.
- **A withdrawn application is frozen.** Withdrawal is the clinician's statement about their own
  availability, and the facility does not get to overrule it by dragging the card. Status
  changes on a withdrawn row are a 403.
- **Opening an application promotes `New` → `Reviewed`, once.** A recruiter who has read
  something has reviewed it; making them also drag the card is busywork that guarantees the board
  drifts. Re-opening something already at `Offer` must not rewind it.
- **Archiving preserves the stage.** See `src/AGENTS.md`.
- **A facility rename does not rewrite its slug.** The slug is a public URL that search engines
  and saved links already point at; correcting a typo in a name should not 404 every inbound link.
- **Applying opens the message thread at the same time.** A facility that can see an applicant
  but cannot reply to them is the most common complaint about boards of this kind.
- **`IJobService.GetMine` scopes from the token, never from the query string.** A client-supplied
  `FacilityFilter` can only narrow the caller's own results to nothing — it can never widen them.
- **Saved-search results clear the badge; an equivalent job search does not.** The count drops
  only because the clinician actually opened them.
- **Login's failure message is identical for an unknown address and a wrong password**, so the
  endpoint cannot be used to enumerate who has an account. `PasswordService.RequestReset` answers
  a known and an unknown address identically for the same reason, and `Reset` gives one
  failure for a token that is unknown, expired, spent or issued to somebody else — each
  distinguishable failure is an oracle somebody can query.
- **A posting's coordinates are derived, never submitted.** See **Geocoding** above. A facility
  that could type a latitude could put a posting somewhere it is not.
- **`Job.FilledDate` is stamped once and never overwritten.** A posting reopened and refilled keeps
  the date it first filled, because the alternative reports a two-day time-to-fill for something
  that took four months.
- **A job status change is legal unless the assignment has already ended.** Reopening a closed
  posting and un-filling one filled by mistake are a facility correcting itself; refusing those
  pushes people into recreating postings and losing reference ids that are already in inboxes.
- **Accepting an offer rescinds the others and moves the application to `Hired`.** Rescinded, not
  expired — the facility's acceptance ended them, not a date.
- **Only the clinician selects an interview slot; only the facility proposes, reschedules, cancels
  or records an outcome.** A facility that could confirm on the clinician's behalf is a facility
  that will.
- **`FacilityNote` on an interview is never mapped onto a clinician-facing model.** That decision
  lives in the mappers in `Features/Interview/Utilities/Extensions.cs` and nowhere else, so there
  is one place to check rather than one per call site.
- **Only verified licenses and responded references count.** Profile completeness counts them, a
  facility reading an applicant sees them, and a row the resume parser produced is neither. That is
  the entire reason `LicenseStatusConstants` and `ReferenceStatusConstants` exist.
- **Profile completeness returns what is missing, ranked, not just a number.** A meter showing 62%
  and nothing else tells a clinician nothing they can act on.
- **`DispatchAlerts` advances `LastMatchTimestamp` only for searches it actually notified about**,
  while stamping `LastRunTimestamp` on every one it evaluated. Advancing both would swallow a
  posting that appeared while the sweep was mid-flight — which is the whole reason there are two
  columns.

## Tests

`Nullref.LocumTenens.DataStorage.Services.Core.Tests` (in-memory provider, one fresh database per
test) covers the services; see its `AGENTS.md` for the fixture and the constructor-argument
table. The API-level integration tests in `WebsiteApi.Tests` exercise the same services through
MediatR, and `WebsiteApi.ValidatorTests` enforces the model and service conventions above by
reflection.

## Known gaps / verification status

- Built and tested on Linux with SDK 10.0.401 (170 service tests pass, one skipped). Never run on
  the Windows host, and never run against PostgreSQL — so `WhereContainsCi`/`ApplySearch` against
  the real `ci_collation`, and the `calc_distance` radius search, are unverified.
- **Not everything reads the clock through `IDateService` yet.** Static helpers, models and
  `TokenService` still call `DateTime.UtcNow`: `Job/Utilities/Extensions.ToPostedDaysAgo`,
  `Clinician/Utilities/ProfileCompleteness`, `AnalyticsQueryModel`, `ProposeInterviewModel`,
  `CreateOfferModel`, `TokenService`. Pinning `DateService` in a test does not move those.
- `DispatchAlerts` has no caller: there is no scheduler, Hangfire or `BaseTask` host in this
  solution, so standards §22's `Features/<Noun>/Tasks/` pattern is deliberately absent — do not
  add a half-wired task or an endpoint to "fix" it. When a host exists, the sweep becomes a task
  there; see "The seams".
- No read replica, so no `using var _ = _context.ReadSecondary();` on reads (standards §11 asks
  for it only on platforms that have one). Deliberate — do not add it until a replica exists.
- Several XML-doc comments still name the pre-rename methods (`PasswordService.ForgotPassword` /
  `ResetPassword`, `JobService.GetFacilityJobs`); the methods are `RequestReset`, `Reset` and
  `GetMine`.

## Buyers (phase 4)
`MarketDataService.Buyers.cs` (`GetStateBuyers`: V5 and V6, counts and shares, minimum five reports, no names),
`MarketDataService.FacilityMarket.cs` (`GetFacilityMarket`: the calling facility own market, `ForbiddenException` for anyone else),
`MarketIntelService.GetBuyerTargets` (site admin only, merge by `BuyerStatistics.MatchKey`). `BuyerStatistics` is the pure
arithmetic (bands, quantiles, bed bands, name normalisation). Tests: `MarketDataBuyersTests`, `BuyerStatisticsTests`,
`MarketIntelServiceTests` (buyer targets), `MarketDataLoaderTests` (`facilityLevel: true` loads the two big tables; other market tests skip them).
