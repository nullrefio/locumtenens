# AGENTS.md

## What this is

The REST API the website talks to. ASP.NET Core, one version (v1), Swagger in Development.

Controllers here are thin on purpose: every action is one `_mediator.Send(new ...Query(...))` or
`...Command(...)` and returns what comes back. No caller id, no business logic, no authorization
decisions beyond the `[Authorize]` attribute itself, and no injected services.

## Layout

```
Program.cs                      Serilog bootstrap, en-US culture, builds and runs Startup
Startup.cs                      ConfigureServices + Configure. Read this first.
Controllers/                    Seventeen controllers, AppControllerBase, DefaultApiResponses
                                (the response conventions), ValidationResponseModels
Middleware/UserContextMiddleware.cs   Lifts the token's subject onto IUserContextService
Exceptions/                     BadRequestException + ExceptionHandlerMiddleware
ServiceInstallers/              MediatR, Swagger and rate limiting
```

## HireHub admin routes

`AdminHirehubController` (`api/v1/admin/hirehub`): `GET|PUT connection`, `DELETE connection/token`,
`POST connection/test`, `GET|POST sync`. `[Authorize(Roles = FacilityRole)]` only keeps clinicians out;
`AdminHirehubService` then requires an **active site admin** (`GetCallerSiteAdmin`, a database read per
call, 403 otherwise). The token is write-only: no response carries it. The Sync POST is `202` and only
queues a row — `HirehubSyncWorker` (registered by `HirehubInstaller`) runs it; `409` while one is queued
or running, `422` until a token is saved. The Hirehub section of `appsettings.json` ships disabled with an
empty token; `appsettings.Development.json` points `BaseUrl` at local HireHub (`http://localhost:56190`).
`AdminHirehubControllerIT` deliberately never saves a token and queues a sync: the hosted worker would
pick it up and call the real HireHub address.

## Controllers

Every controller derives from `AppControllerBase` and uses a primary constructor:

```csharp
public class JobsController(IMediator mediator)
    : AppControllerBase(mediator)
```

`AppControllerBase` carries the API-wide attributes (`[ApiController]`, `[ApiVersion("1")]`, JSON
`[Consumes]`/`[Produces]`, no-store caching) and exposes `_mediator`. A controller
injects nothing else — the requests are the ones the CQRS generator emits from the service
interfaces (see "CQRS" in `Nullref.LocumTenens.DataStorage.Services.Core/AGENTS.md`), and
`ServiceInstallers/MediatRInstaller.cs` registers MediatR and every generated handler from the
assemblies `InstallServicesAllAssemblies` scans. A request whose handler lives in an assembly
that list does not include fails at runtime with "Handler was not found". The only logic left in
a controller is the boundary checks on an upload (empty file, size, resume type), which belong to
the HTTP request rather than the domain.

Action rules, all enforced by `WebsiteApi.ValidatorTests`:

- A `[SwaggerOperation(Summary = ...)]` on every action.
- An explicit access decision — `[Authorize]`/`[Authorize(Roles = ...)]` or `[AllowAnonymous]` —
  on every action or its controller, and no class-level `[AllowAnonymous]` on a controller with
  `[Authorize]` actions.
- The action name's prefix matches its verb — GET `Get`; POST `Create`/`Queue`/`Execute`/`Upload`;
  PUT and PATCH `Update`/`Execute`; DELETE `Delete` — a
  `...NoReturn` action returns `Task<ActionResult>`, and `DefaultApiResponses` covers every name
  (`CheckControllerActions`). `DefaultApiResponses` matches by first prefix, so `GetNoReturn` is
  declared before `Get`. Renaming an action changes its Swagger operationId (and the website's
  generated client), never its route: `ExecutePasswordReset`, `ExecuteInvitationAcceptance`,
  `ExecuteBulkStatus` and `CreateJobViewNoReturn` are recent renames.
- Every parameter is `[Required]` with a `[From*]`; a reference-type parameter other than a
  `string` is an `IModel` or `ISearchCriteria`, and an `ISearchCriteria` is `[FromQuery]`; no `[FromBody]` on a GET or a
  value type. Route constants are `internal const` and lowercase.
- **Two deliberate exceptions — do not fix these back.** An optional query value with a C#
  default (`[FromQuery] int take = 8`, `includeArchived`, `isArchived`) is not `[Required]`:
  `[Required]` on a top-level parameter makes ASP.NET answer 400 when the key is absent, which
  turns "use the default" into an error. And an `IFormFile` parameter has no `[FromForm]`:
  Swashbuckle 6 throws generating the operation when it has one. The validator tests carve out
  exactly these two cases.
- **No `PermissionConstants` / `[HasPermission]`**, although standards §21 describes them. This
  platform has two account roles in the token (`clinician`, `facility`) and seat roles checked in
  the service layer (below); a permission table would be a third mechanism describing the same
  decisions. The convention test requires the explicit `[Authorize]`/`[AllowAnonymous]` instead.
  Deliberate — do not add a permission layer on top.

## Routes

`api/v{version:apiVersion}/{controller}`, with each controller's segments as `internal const`
fields on it. Tests build URLs from those constants rather than from literals.

| Controller | Base | Auth |
|---|---|---|
| `DataController` | `data` | anonymous |
| `JobsController` | `jobs` | reads anonymous, writes `facility` |
| `FacilityController` | `facility` | reads anonymous, `mine` is `facility` |
| `ClinicianController` | `clinician` | `clinician`, except register/login and the public-profile slug read |
| `FacilityUserController` | `facility-user` | `facility`, except register/login/contacts |
| `ApplicationController` | `application` | mixed `facility` / `clinician` per action |
| `SavedSearchController` | `saved-search` | `clinician` |
| `MessageController` | `message` | `[Authorize]` with **no role** — see below |
| `NewsController` | `news` | anonymous |
| `RateBenchmarkController` | `pay` | `benchmark`, `trend`, `POST calculate` and `per-diem` anonymous (`pay-benchmark` rate limit); `POST check` and `underpriced` are `facility` |
| `LicensePlannerController` | `licensing` | `compact`, `requirement` and `POST evaluate` anonymous, `mine` is `clinician` |
| `ClinicianCredentialController` | `clinician-credential` | `clinician`, except the applicant read, which is `facility` |
| `ClinicianDocumentController` | `clinician-document` | `clinician` |
| `JobTemplateController` | `job-template` | `facility` |
| `InterviewController` | `interview` | mixed `facility` / `clinician` per action |
| `OfferController` | `offer` | mixed `facility` / `clinician` per action |
| `AnalyticsController` | `analytics` | `facility` |
| `NotificationController` | `notification` | `[Authorize]` with **no role** — device tokens belong to either account type |

`MessageController` carrying a bare `[Authorize]` is deliberate. Both account types resolve to a
`Party`, and the service authorizes on participation in a thread rather than on which type is
calling. Adding a role there would be the first step toward two parallel messaging APIs
describing the same behavior twice. `NotificationController` is bare for the same reason: a device
token belongs to whichever account registered it, and the exclusive arc on the row is what says
which.

**No route gates on a facility seat role**, and none should. `FacilityUserRoleConstants` is not in the token
— see `Nullref.LocumTenens.DataStorage/AGENTS.md`. Facility writes resolve the caller's seat
in the service layer and refuse a `Viewer` or a deactivated seat there (not yet the application
stage/archive moves or the facility-profile update — tech-docs backlog G-S3), because the question is
about the row being written rather than the endpoint being called, and because a role baked into a
token issued an hour ago is a role that survives being revoked.

### Two portals, one password-reset behavior

`clinician/password/forgot|reset` and `facility-user/password/forgot|reset` are four routes over
**one** `IPasswordService`, which is account-agnostic: it looks the address up in both login-able
tables and reads the account off the token when it is redeemed. The routes are duplicated because
somebody who has forgotten their clinician password should not be sent to a URL with
`facility-user` in it, and the two portals are separate front doors on this site. One behavior,
two doors; never two implementations.

`facility-user/invitation/accept` (`ExecuteInvitationAcceptance`) is a third route onto the same
`IPasswordService.Reset` call. The page an
invitation link opens is not the "forgot your password" page, and a client should not have to know
they are the same request — the activation is driven entirely by `PasswordResetToken.IsInvitation`.

### Job lifecycle routes

`POST jobs/{jobId}/status/{status}` takes the target `JobStatusConstants` as a route segment rather than
offering `publish`, `pause`, `close` and `fill` as four verbs. There is one transition rule and one
place that applies the stamps, so four routes would be four places to forget one.
`POST jobs/bulk-status` is the board's "select all, pause" action; it returns what it actually did,
because a partial success is the normal case and answering "200, trust me" for that is a lie the
client cannot check.

`POST jobs/{jobId}/view` is separate from the detail read on purpose, and answers 204 whatever
happened — including for a posting that is gone. It is telemetry from a page that has already
rendered, and there is nothing a client could usefully do with a failure.

`GET jobs/mine/{jobId}` exists because the public read filters on `Status == Published`, so the
employer's edit screen would 404 on precisely the draft it is trying to finish.

## Startup, in the order it matters

**It throws at boot if `Jwt:SigningKey` or `Jwt:Audience` is unset** rather than signing tokens
with an empty key. The shipped `appsettings.json` leaves `SigningKey` empty on purpose — set it
per environment; nothing secret is committed here.

An empty `Audience` is worse than it looks. The JWT library omits the `aud` claim entirely while
`ValidateAudience` stays on, so login succeeds and every authenticated call after it 401s in
under a millisecond. Failing at startup is far cheaper to diagnose than that.

**The user context is registered once and forwarded**:

```csharp
services.AddScoped<UserContextModel>();
services.AddScoped<IUserContextService>(sp => sp.GetRequiredService<UserContextModel>());
```

Two separate `AddScoped` registrations would hand out two objects — the middleware would write
`UserId` on one, every service would read the other, and every authenticated request would look
anonymous. Silently, and only in production.

There is deliberately no `[ScopedLifetime]` on `UserContextModel`: the attribute made
`InstallServicesAllAssemblies` register it a second time, which is exactly this bug.

`IDateService` is registered here as a singleton `DateService` — the services' clock.

**Middleware order**: `UseAuthentication` → `UseUserContext` → `UseAuthorization` (the standards
§7 order). The user-context middleware reads `HttpContext.User`, so it has to run after
authentication has populated it, or every request reaches the service layer looking anonymous;
running it before authorization means the caller is known by the time any policy runs.

**`UseDeveloperExceptionPage()` is registered before `ConfigureExceptionHandler()`.** Middleware
registered later runs closer to the endpoint, so registering the developer page after our handler
would let it swallow `ForbiddenException` and friends into a generic 500 before
`ExceptionHandlerMiddleware` ever saw them. The order is deliberate and there is a comment saying
so in `Startup.cs`; do not "tidy" it.

**Database**: PostgreSQL through `UseLocumTenensNpgsql` when `ConnectionStrings:Default` is set,
otherwise an empty in-memory database so the API boots without one. Startup neither migrates nor
seeds — schema comes from the migration runner, data from the `MockData.TestHarness` console app.

**Configuration is WebApplication's default chain, not `StandardConfig`.** The migration runner
and the TestHarness use `ConfigurationExtensions.StandardConfig(args)` (Infrastructure), which
clears the configuration sources first; in the API that would also throw away the in-memory
settings `WebApplicationFactory` injects for the integration tests (the empty connection string,
the test JWT key), and every IT class would boot against the developer's real settings. This is a
deliberate deviation from standards §20 — do not "align" it.

`Program` sets en-US as the default thread culture and UI culture, and passes
`preserveStaticLogger: true` to `UseSerilog` so the bootstrap logger survives a second host in
the same process (the test suites boot many).

## The one non-JSON route

`POST api/v1/clinician-document/resume` takes a multipart `IFormFile` and overrides
`AppControllerBase`'s `[Consumes(application/json)]` for that action alone. Base64 in a JSON body
would inflate a 5 MB CV to 6.7 MB and push it through the JSON parser; `[RequestSizeLimit]` is
what bounds it. The action reads the stream into a `byte[]` and hands that to the service, so the
service layer keeps carrying no dependency on ASP.NET Core.

It returns the parsed result rather than 204, because what came out of the document is the point
of the request — a client that had to follow up with a second call would show the clinician a
blank CV in between. `GET .../{id}/content` is the other exception: it overrides `[Produces]` to
return the stored bytes.

`clinician-credential/document` is the same shape for a credentialing document — a state-license
scan, a DEA certificate, a W-9 — which lands in the same `clinician_document` table under a
different `DocumentTypeConstants` value and is **not** parsed. Deleting a resume is refused there
and stays with `ClinicianDocumentService`, because a resume delete has to remove nineteen tables of
parsed rows and nothing cascades in this schema.

**`ClinicianController.GetPublicProfileBySlug`** (`profile/slug/{slug}`) is `[AllowAnonymous]` on
a controller whose class-level `[Authorize(Roles = TokenService.ClinicianRole)]` otherwise gates
everything. It is a narrow, deliberate exception to "there is no get-clinician-by-id endpoint" —
reached by slug rather than by id — though slugs are derived from names (`first-last`, `-2`, …) and
every active clinician has one, so treat the page as public — and mapped through
`ClinicianPublicProfileModel` rather than `ClinicianModel`, which carries no email, phone or
identifying numbers. It backs the public profile page at `/lt/{slug}` — see
`Nullref.LocumTenens.Website/AGENTS.md`'s "The public clinician profile page".

There is deliberately **no facility-side document route**. A facility reads an applicant through
the application it received; an endpoint keyed on a clinician id would be a way to read any
clinician's CV without one. `GET clinician-credential/applicant/{clinicianId}` is the one facility
read on that controller and holds the line: it resolves the caller's facility from the token,
refuses unless that clinician has applied to one of its own postings, and returns only verified
licenses and responded references — with the referee's contact details suppressed, because a
facility needs to know a reference came back, not how to phone them.

## The GeoLocation dependency

`Startup` binds the `GeoLocation` section to `GeoLocationSettings` and registers it as a singleton,
alongside `AddHttpClient()`. Unlike `Jwt:SigningKey` and `Jwt:Audience` there is **no boot guard**:
an unconfigured or unreachable geocoder degrades the job search's city filter to the substring match
it always had and makes every job write store no coordinates, which is a worse search rather than an
insecure one. A missing signing key is worth refusing to boot over; this is not.

The consequence is that it fails silently. See **Geocoding** in
`Nullref.LocumTenens.DataStorage.Services.Core/AGENTS.md` before relying on the radius facet in an
environment where nothing has confirmed the ApiGateway is running.

## Serialization

- **Enums go on the wire as names**, not integers: `"Interviewing"`, `"Week"`. The numeric values
  are contractual in the database; the JSON contract is the name, which is what makes an API
  response readable and a client's switch statement safe. A DTO typed as `int` will silently fail
  to bind.
- NodaTime via `ConfigureForNodaTime(DateTimeZoneProviders.Tzdb)`. Models carry `LocalDateTime`,
  serialized offset-free but meaning UTC.

## Status codes

The service layer throws; `ExceptionHandlerMiddleware` maps. Controllers never construct a status
code themselves.

| Exception | Status |
|---|---|
| `BadRequestException` | 400, `ErrorMessageResponseModel` |
| `UnauthorizedException`, `UnauthorizedAccessException` | 401 |
| `ForbiddenException` | 403 |
| `EntityNotFoundException` | 404 |
| `EntityExistsException`, `EntityInUseException` | 409 |
| `RequestValidationException` | **422**, `UnprocessableEntityResponseModel` — `errors` is a dictionary of field → `FieldErrorModel[]` |
| `InvalidTokenException` | 423 |
| anything else | 500, JSON body, logged (it no longer rethrows) |

**400 and 422 are different things.** A body that fails a model attribute is rejected by
`[ApiController]` before the action runs, as a 400 `ValidationProblemDetails`; validation raised
inside a service is a 422. A client has to read field errors from both shapes (the website's
`api.ts` does). The handler logs with message templates, not interpolated strings.

Note the choice of 403 over 404 for another facility's application or another clinician's saved
search: the caller is authenticated and the row exists, and pretending otherwise would be a lie
the client cannot act on. A 404 is used where the row genuinely is not the caller's to know about.

## License Planner routes

`LicensePlannerController` (`api/v1/licensing`): `GET compact?disciplineSlug`, `GET requirement?disciplineSlug&stateSlug`,
`POST evaluate` (body `LicensePlanQueryModel`), and the clinician-only `GET mine?disciplineSlug`. All four are reads. The
POST is a POST only because its input is a body; it sends the generated `EvaluateLicensePlannerQuery` and stores nothing.
Its action is `ExecuteEvaluate` because `DefaultApiResponses` only accepts the POST prefixes `Create`/`Queue`/`Execute`/`Upload`
and `Execute` does not claim a resource was created. Generated request names are `{Method}LicensePlanner{Query}` in
`...Features.LicensePlanner.Queries`: `GetCompactsLicensePlannerQuery`, `GetRequirementLicensePlannerQuery`,
`EvaluateLicensePlannerQuery`, `GetMineLicensePlannerQuery`. The two optional `disciplineSlug` parameters are `[FromQuery] string? x = null`
(the optional-with-default carve-out above, so not `[Required]`) and the controller sends `x ?? string.Empty`: the generated request rejects a null
argument and the service treats an empty slug as "no discipline".

## Rate Benchmarks routes

`RateBenchmarkController` (`api/v1/pay`): `GET benchmark`, `GET trend`, `POST calculate`, `GET per-diem` (anonymous, named
`pay-benchmark` policy: `PayBenchmarkPermitLimit`/`PayBenchmarkWindowSeconds`, 60 per 60 s), and facility-only `POST check` and
`GET underpriced`. Every one is a read; the POSTs take a body, so they are `ExecuteCalculate`/`ExecuteCheck` (see the License
Planner note on `Execute`). The query-string models are `[FromQuery, Required]`. Generated requests are
`{Method}RateBenchmarkQuery`. `HostedServices/RateSnapshotWorker` computes the daily snapshot (once at startup if today has
none, then daily at `RateBenchmarks:SnapshotHourUtc`, pruning in the same pass); `RateBenchmarks:SnapshotWorkerEnabled=false`
turns it off, and the test factory does. The limit is not tested (the factory pins it high).

## Market data routes

`MarketDataController`, anonymous, `api/v1/market-data/`: `sources`, `professions`, `state?metric=&profession=&year=`,
`postings-index?sector=`, `shortage-pay?profession=&year=`, `county-shortage?state=&discipline=` (Primary, Dental, Mental), `location?jobReferenceId=`. Only the global rate limiter applies. A missing or unknown
`metric` or `profession` is a 422 from `RequestValidationException` (a binding error would be 400). Tests:
`MarketDataControllerIT`.

Phase 3 adds `GET market-data/projection?profession=&state=` (422 for an unknown profession or state) and, on the rate benchmark
controller, `GET pay/context?specialtySlug=&disciplineSlug=&stateSlug=` (anonymous, pay-benchmark rate limit; 404 for an unknown slug).

## Rate limiting

`ServiceInstallers/RateLimiterInstaller.cs` — one global, per-IP fixed-window limiter
(`RateLimiting` in `appsettings*.json`: `PermitLimit`/`WindowSeconds`/`QueueLimit`), rejecting with
a bare 429 past the limit. `QueueLimit: 0` in the base `appsettings.json` means production rejects
outright rather than delaying a burst — deliberate there.

**2026-09-20**: `appsettings.Development.json`'s own limit (`PermitLimit` was 1000, `QueueLimit` 0)
turned out to be too tight for this repo's actual local dev workflow. The `e2e/` Playwright suite
runs from one machine against one long-lived `dotnet run` process (see `e2e/scripts/`), and every
`page.goto` and login in a 147-test run fires several API calls — re-running the full suite a
handful of times in a short window (exactly the `loginAsClinician`/`loginAsFacility`-then-`.goto`
pattern `e2e/README.md`'s "flaky redirect-to-login" entry spent three runs chasing) reliably burst
past 1000/60s with nothing to fall back on. Symptom: a real 429 shows up as an `alert` on whatever
page made the request — a login page mid-sign-in (reads exactly like the session vanished, which
is what made it so easy to misattribute to the unrelated `auth.tsx` localStorage race also fixed
that day) or a data page's own error `Notice`. Raised to `PermitLimit: 4000`, `QueueLimit: 200` —
enough headroom that a normal local dev/test session doesn't trip it, while still catching a
genuinely runaway client. Production's `appsettings.json` (100/60s, `QueueLimit: 0`) is untouched;
this is a Development-only change.

**Named policy `licensing-evaluate`** (`RateLimiterInstaller.LicensingEvaluatePolicy`): per-IP fixed window for the anonymous
`POST licensing/evaluate`, applied with `[EnableRateLimiting]`. It is the one anonymous route that loads the reference rows and runs
the rules over all 60 locations on every call. It runs **in addition to** the global limiter, never instead of it. Settings come from
the same `RateLimiting` section: `LicensingEvaluatePermitLimit` / `LicensingEvaluateWindowSeconds` (class defaults and base
`appsettings.json` 20 per 60s; Development 2000 per 60s, in the same spirit as the global tuning above) and the shared
`QueueLimit`. Add a new named policy the same way (constant on the installer, two settings, `AddPolicy`), not by loosening the global one.

## Tests

`Nullref.LocumTenens.WebsiteApi.Tests` — integration tests through `WebApplicationFactory`, plus
`ApiSpecTest`, which keeps `Nullref.LocumTenens.Website/openapi.json` current (regenerate in Debug,
fail in Release). `Nullref.LocumTenens.WebsiteApi.ValidatorTests` — the reflection convention
tests for everything under "Controllers" above. See each project's `AGENTS.md`.

## Known gaps / verification status

- Built and tested on Linux with SDK 10.0.401; never run on the Windows host, never run against
  PostgreSQL.
- `Create...` actions return 200 via `Ok()`, while `DefaultApiResponses` documents 201.
- An unknown sort field in `order` is a 500; it should be a 4xx.
- No `ReadSecondary()` anywhere — there is no read replica. Deliberate, not an omission.

## Port

`http://localhost:6244`, Swagger at `/api/swagger` (Development only). Vite's dev server on `:5684`
proxies `/api` to this one address. The Node mock API that once shared this port has been removed;
the website, `smoke/`, `flows` and `e2e/` all run against this API.

## Buyer routes (phase 4)
`GET market-data/state-buyers?state=` (anonymous, 422 unknown state), `GET analytics/market` (facility sign-in), `GET
market-intel/buyer-targets?state=&specialtySlug=&count=` (site admin; 401/403 otherwise). Tests: `BuyerControllersIT`.
