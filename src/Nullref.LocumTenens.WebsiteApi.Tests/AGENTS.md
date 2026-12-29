# AGENTS.md

## What this is

Controller-level integration tests for `Nullref.LocumTenens.WebsiteApi`, plus a DI smoke test
over the real `Startup`. Built directly on `Microsoft.AspNetCore.Mvc.Testing`'s
`WebApplicationFactory<TEntryPoint>` — there is no `BaseApplicationFactory`-equivalent package
here to build on.

The service tests one project over already prove the service layer. What is left to prove is
everything between the socket and the service: that `[Authorize]` is on the actions that need it,
that `UserContextMiddleware` actually lands the token's subject on `IUserContextService`, that a
domain exception becomes the right status code, and that the JSON on the wire is the shape the
website parses. None of that is reachable by calling a service directly.

## Layout

```
CustomWebApplicationFactory.cs   WebApplicationFactory<Program>, isolated in-memory DB per instance
AssemblyInfo.cs                  Disables test parallelization — see below
ServiceInstallerTests.cs         Resolves every service out of the real container
SwaggerSpecTests.cs              The generated OpenAPI document
ApiSpecTest.cs                   Keeps Nullref.LocumTenens.Website/openapi.json in step with the code
Controllers/
  IntegrationTestBase.cs         HttpClient + JSON options + SignInAsClinician/SignInAsFacility
  AuthControllerIT.cs            Login for both types, and the token → identity chain
  DataControllerIT.cs            The taxonomy endpoints
  JobsControllerIT.cs            Search, detail, facets, and the facility-only writes
  ClinicianControllerIT.cs       Save, apply, withdraw
  FacilityControllerIT.cs        The facility profile, public and own
  ApplicationControllerIT.cs     The pipeline and both dashboards
  MessageControllerIT.cs         Threads, from both sides
  SavedSearchControllerIT.cs     Create, replay, delete, and ownership
  SortOrderIT.cs                 Every `order` value the website sends is accepted
  LicensePlannerControllerIT.cs  License Planner: anonymous evaluate/compact/requirement, `mine` role gate, no clinician data in public reads
```

License Planner: `LicensePlannerControllerIT` is 15 new tests, unrun (14 to run, 1 skipped with a reason,
not included in the counts below). It seeds its own compact (`IT-NLC`) and Florida requirement row
through the host's `DataContext`, so it does not depend on the CSV licensing data `MockDataSeeder`
loads. The skipped test is the `licensing-evaluate` rate limit: the shared factory runs with
Development limits (`LicensingEvaluatePermitLimit` 2000) and a second host in one class has not
been tried against the Serilog frozen-logger race. When they have been run, replace the figure here
with the real result.

Suite size: **110 pass, none skipped** across 12 classes. The convention tests live
in `Nullref.LocumTenens.WebsiteApi.ValidatorTests`, deliberately separate so a convention break
reads as exactly that.

## The fixture

One `CustomWebApplicationFactory` per **test class** (`IClassFixture<>` on
`IntegrationTestBase`), each with its own uniquely named in-memory `DataContext`, seeded in
`CreateHost` with `MockDataSeeder.Seed(context, purgeData: false, jobsPerWeightUnit: 1,
smallTest: true)`.

Classes never share state. Tests **within** a class do — so unlike the service tests, do not
mutate seeded rows here and expect the next case to see them unchanged. A class that creates or
mutates rows heavily should be its own class for exactly that reason.

The factory pins three things, each for a specific failure:

- `["ConnectionStrings:Default"] = ""` — an **empty string, not null**. A null in-memory value
  falls through to lower-priority providers, and a developer's `appsettings.Development.json`
  pointing at real PostgreSQL then leaks `UseNpgsql` in, and boot fails with "Services for
  database providers 'Npgsql…' and '…InMemory'…".
- `RemoveAll<IDbContextOptionsConfiguration<DataContext>>()` as well as
  `RemoveAll<DbContextOptions<DataContext>>()`. `Startup.AddDbContext` registers a configuration
  lambda; removing only the options leaves that lambda in place.
- `Jwt:SigningKey` / `Jwt:Audience` / `Jwt:Issuer`. `Startup` deliberately **throws at boot**
  without them, and the shipped `appsettings.json` leaves the key empty on purpose. The test key
  is test-only and at least 256 bits, or `SymmetricSecurityKey` throws before anything is signed.

It also raises `RateLimiting:PermitLimit`, because the real limit would start rejecting midway
through a class that makes a few dozen calls and the failure looks like a broken endpoint.

`builder.UseEnvironment("Development")` so Swagger and the developer exception page are wired up
the way they are locally — `SwaggerSpecTests` depends on it.

## Signing in

`IntegrationTestBase.SignInAsClinician(n)` / `SignInAsFacility(n)` go through the **real login
endpoint** and attach the returned bearer token. A hand-minted token would prove the middleware
parses tokens; logging in proves the whole chain — the login action, the token it issues, the
bearer scheme, and the claim the middleware lifts onto `IUserContextService` — which is where the
interesting mistakes live.

The seeded accounts are `clinician1@test.com` … `clinician120@test.com` and `facility1@test.com`
… , password `test`. Different test classes use different indices where they create rows, so one
class's writes do not shape another's assertions.

A failed sign-in throws with the status and body rather than returning a null token, so the
failure names itself instead of surfacing twenty lines later as a 401 in the test that called it.

## Conventions

- Read responses with `JsonDocument` and small per-class DTOs holding only the fields a test
  asserts on — **not** the real service-layer models. Those carry NodaTime `LocalDateTime`
  fields, and the API's own `System.Text.Json` options configure NodaTime converters that the
  test `HttpClient` does not have. Add fields to a DTO as needed; do not switch to the real model
  without also wiring `ConfigureForNodaTime` on the test side.
- Assert status codes, not exception types. That is the point of the layer. Know which of the
  two validation codes you are asserting: a body that fails a model attribute (`[Required]`,
  `[MaxLength]`, `[LocalDateRange]`) is rejected by `[ApiController]` before the action runs —
  **400** `ValidationProblemDetails`; validation raised inside a service
  (`RequestValidationException`) is **422** `UnprocessableEntityResponseModel`.
  `JobsControllerIT.Post_Is400ForAnIncompleteBody` is 400 because the missing start date fails
  `[LocalDateRange]`.
- Jobs are posted with `publishImmediately = true` (`IntegrationTestBase.PostJobAsSignedInFacility`).
  Without it a posting is a `Draft`, which no public read returns.
- Thread operations authorize on membership before existence, so an unknown conversation id is a
  **403**, never a 404 — `MessageControllerIT.Conversation_Is403ForAnUnknownThread`. A 404 would
  tell a stranger which ids are real.
- `AssemblyInfo.cs` sets `CollectionBehavior(DisableTestParallelization = true)`. Each IT class
  boots a full host, and concurrent boots race on Serilog's process-wide `Log.Logger`
  (`ReloadableLogger`) and throw "The logger is already frozen". **If an entire class fails at
  once, suspect the host boot rather than the assertions** — re-enabled parallelization and a
  leaked connection string are the two usual causes.

## What these are really guarding

- **The role gate is enforced, not merely issued.** A clinician token on a `facility/*` route is
  403 and vice versa. `AuthControllerIT` also checks that a token signed with a different key is
  rejected, which is the proof that `ValidateIssuerSigningKey` is genuinely on.
- **Enums serialize as names.** `"Interviewing"`, not `2`. A client DTO typed as `int` silently
  fails to bind, so `ApplicationControllerIT` asserts the string form and
  `SwaggerSpecTests` asserts the documented enum is exactly the five stages.
- **`ServiceInstallerTests` exists because registration is by attribute.** A missing
  `[ScopedLifetime]` on a new service is not a compile error — it is a runtime failure on the
  first request that touches it, in production, at the moment nobody is reading the logs.
  Resolving each service at test time turns that into a red build. It also has a test that
  `UserContextModel` and `IUserContextService` are the **same instance** per scope — the
  registration mistake that makes every authenticated request look anonymous — but that test is
  skipped at the moment (see Known gaps).
- **`ApiSpecTest` keeps the website's contract honest.** In **Debug** it regenerates
  `Nullref.LocumTenens.Website/openapi.json` from the running API whenever it differs — commit
  the file and run `npm run generate:api` in the website in the same change as the endpoint. In
  **Release/CI** it never writes and fails if the committed file is stale. This replaces
  `update-swagger.ps1` / `run-update-swagger.bat`, which still exist in `src/` but are no longer
  needed.
- **`SortOrderIT` exists because no sort had ever reached the API.** The website sent `orderBy`
  while the API binds `order`, so every list was silently unsorted. It now pins each sort string
  the website sends; an unknown sort field is currently a 500 (see the API's known gaps).
- **`SwaggerSpecTests` catches what nothing else notices**: two actions colliding on one route,
  an ambiguous schema id, an unsupported parameter binding. A broken document is also a broken
  client-generation step for whoever consumes this API next.

## Known gaps / verification status

- Green on Linux with SDK 10.0.401: 110 pass, none skipped. Not run on the Windows host; the
  in-memory provider means nothing here proves PostgreSQL behavior.
- `ServiceInstallerTests.TheUserContextIsOneInstancePerScope_UnderBothShapes` was
  `[Fact(Skip = "Not sure")]` because it failed; it failed because `UserContextModel` was
  registered twice. With the `[ScopedLifetime]` off `UserContextModel` it is unskipped and passes.

Not yet covered:

- `FacilityUserController`'s register and profile-update actions, and both `password` endpoints.
- `MessageController`'s archive and read endpoints beyond what `MessageControllerIT` touches
  incidentally.
- The rate limiter itself. It is configured away in the factory rather than exercised.
- Pagination edge cases — a page past the end, `pageSize` above whatever the cap turns out to be.
