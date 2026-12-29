# AGENTS.md

## What this is

The LocumTenens side of the **HireHub** integration — how a facility **offloads its candidate
hiring pipeline to HireHub**. HireHub is the applicant tracking platform (`C:\code\HireHub`): once
the board's jobs, clinicians and applications are pushed there, recruiters screen, move and hire
in HireHub instead of in this site's own pipeline. This project translates the board's own rows — a
`Job`, a `Clinician`, a `JobApplication` — into HireHub's Integration API shape and pushes them through the generated
`Nullref.HireHub.IntegrationApi.ApiClient` package (from https://nuget.nullref.io, pinned in
`Directory.Packages.props`; HireHub calls a clinician a *candidate*, and so does the wire contract). You hand a service a database object; it maps and sends it.

**Two things start a sync: the Admin > HireHub "Sync" button, and the worker's own schedule
("Automatic syncing" below).** The button queues a `HirehubSyncRun` row
(`IHirehubSyncRunService.Queue`) which `HirehubSyncWorker` runs through `IHirehubSyncService`: users,
then clinicians (HireHub: candidates), jobs, applications. No single job, candidate or application write triggers a push
yet (see "Hooking it up"). The integration is **off by default** (`Hirehub:Enabled` is `false`, no
token), so nothing is sent until a site admin saves a token on the Admin screen.

Dependencies flow **DataStorage ← Integrations.Hirehub ← Services.Core**. This project reads the
database through `DataContext` and must never reference `Services.Core` (that would be a cycle) —
which is also why it has its own small services rather than deriving from `ServiceBase`.

## Layout

```
Models/             HirehubPushResult (+ HirehubPushOutcome), HirehubSyncResult, HirehubFullSyncResult,
                    HirehubConnectionModels (status, test result, per-stage run progress)
Services/           HirehubServiceBase      kill switch + exception-to-result + the batch loop
                    HirehubJobService       IHirehubJobService         Push(Job | id), Sync(since)
                    HirehubClinicianService IHirehubClinicianService   Push(Clinician | id), UploadResume(id), Sync(since)
                    HirehubApplicationService IHirehubApplicationService Push(JobApplication | id), Sync(since)
                    HirehubUserService      IHirehubUserService        Push(FacilityUser | id), Sync(since); sends the seat's role and facility
                    HirehubSyncService      IHirehubSyncService        Sync(since): users, candidates, jobs, applications (aborts on a fatal stage)
                    HirehubConnectionService IHirehubConnectionService  the saved token: Get/Save/Remove/Test, ApplyStored (encrypted via ISecretProtector)
                    HirehubClientFactory    IHirehubClientFactory      builds the generated client from the token in force right now
                    HirehubSyncRunService   IHirehubSyncRunService     Queue/QueueScheduled/Claim/progress/GetRecent over hirehub_sync_run
                    HirehubSyncWorker       hosted service             polls for a Queued run, runs it, queues an automatic one when due, marks a stale Running run Failed at startup
ServiceInstallers/  HirehubInstaller        binds HirehubSettings, registers the generated client
Utilities/          JobExtensions, ClinicianExtensions, ApplicationExtensions   the mappers (+ Include sets)
                    HirehubText (Clip, PlainText, ToUtc), HirehubExternalId
```

`HirehubSettings` lives in `Infrastructure` beside `GeoLocationSettings`, per the standard.

## Rules these services keep

- **They never throw at the caller.** A job save must not fail because HireHub is down, so every
  outcome — created, updated, unchanged, skipped or failed — comes back as a `HirehubPushResult`
  (`Execute` in the base class catches `ApiException<IntegrationProblem>`, plain `ApiException` and
  anything else short of cancellation). A HireHub error code (`validation_failed`,
  `email_belongs_to_another_candidate`, ...) is in `Result.Code`; match on the code, never the text.
  `IsFatal` marks what will fail every record the same way (401, 429, `integration_client_inactive`,
  `token_not_bound_to_client`, `too_many_failed_authentications`) and stops a sync.
- **Kill switch.** `HirehubSettings.IsConfigured` is `Enabled` **and** a token **and** a parseable
  base URL. Until then every call returns `Skipped` without touching the database or the network.
  The installer still registers a client when there is no token (the package refuses to build one
  without a token) using a placeholder that is never sent — the services check `IsConfigured` first.
- **External ids are the rows' own `Id`** (`HirehubExternalId.For`, `Guid` "D" format). HireHub
  scopes an id to the client and to the kind of record, so no prefix is needed.
- **Sync is stateless.** There is no sync-state column or table (no migration was added). Every push
  carries `SourceUpdatedAt` (`ModifiedTimestamp`, else `CreatedTimestamp`, UTC) and HireHub ignores
  a payload older than the one it holds (`Applied = false` → `Unchanged`), so repeating a sync, or a
  late retry, is always safe. `Sync(since)` narrows to rows created or modified at or after `since`;
  with no argument it sends everything. The caller owns the cursor. If a durable
  "last synced" marker is wanted, that is an additive migration — not done.
- **Lazy loading is off**, so a mapper reads only what `WithHirehubIncludes()` loaded. `Push(Job)`
  uses the entity as given when its lookups are loaded and otherwise reads it again by id;
  `Push(JobApplication)` always reloads (the clinician's profile and licenses are needed).
  Call a push **after** `SaveChanges`, never before.
- **Every write is a batch.** The Integration API (package `2026.1002.2230`) has no single-item write: users, candidates,
  jobs and applications are all written through `POST /<resource>:batch` (`UpsertBatchAsync`), and the state changes
  (`Users.DeactivateBatchAsync`, `Applications.WithdrawBatchAsync`, `Candidates.UploadResumesAsync`) are batches too. Only the
  GET reads (`GetAsync`, `ListAsync`) are singular, and nothing here uses them yet. So a "push one record"
  call (`Push(Job | id)`, `Push(Clinician | id)`, `Push(FacilityUser | id)`, `Push(JobApplication | id)`, `UploadResume(id)`)
  sends a **batch of one**; never call a single-item route or add one. Each service has a private `PushBatch` that
  takes already-loaded rows and returns one `HirehubPushResult` per row, in order; `Push` and `Sync` both go through it.
  `Sync` loads a chunk of `SyncBatchSize` rows (never more than the client's own limit: `UserClientExtensions.MaxBatchSize` 100,
  `CandidateClientExtensions.MaxBatchSize` / `JobClientExtensions.MaxBatchSize` / `ApplicationClientExtensions.MaxBatchSize` 250)
  and sends it as ONE request; `ExecuteBatch` / `SyncAllBatched` in the base class do the pacing, the 429 wait and the
  "request failed as a whole" handling, and one request costs one rate-limit token. HireHub answers a batch 200 with a
  result per item (`Created`, `Updated`, `Ignored` = stale `SourceUpdatedAt`, or for an application a replay → `Unchanged`,
  `Failed` with `Error.Code`), matched back to the rows by external id (`ToResult` / `ByExternalId` in the base class); an
  item the answer lacks fails as `missing_batch_result`. A request that fails as a whole (5xx, unreachable, a 429 that
  outlasts the retries) fails every row in it with that reason, and a fatal one stops the sync after that chunk. Jobs refused as
  `user_not_found` / `user_inactive` are re-sent together without their recruiter. Users: active seats go through
  `Users.UpsertBatchAsync`, deactivated ones through `DeactivateBatchAsync` (`user_not_found` → `Skipped`, already inactive →
  `Unchanged`). Resumes: after a candidate upsert answers `HasResume = false`, the CVs go through
  `Candidates.UploadResumesManyAsync` in requests of at most `CandidateClientExtensions.MaxResumeBatchSize` (20) files.
  Withdrawals: after the application batch, the withdrawn ones HireHub does not already show as withdrawn go in one
  `WithdrawBatchAsync`.
- Methods are bare verbs with no `Async` suffix, like the rest of the solution.

## What is sent

HireHub's records are much smaller than ours. What maps one to one is its own field; details it
has no field for are folded into text a recruiter can read; the rest never leaves.

**Job → `BatchIntegrationJobItemModel`** (`POST /jobs:batch`; an upsert replaces the whole job; `ExternalId` is the row's `Id`)

| Board | HireHub |
|---|---|
| `Title`, `Summary` | `Title`, `Summary` |
| `City` + `State.Abbr` (else `State.Name`) | `Location` |
| `Discipline.Name` - `Specialty.Name` | `Specialty` (free text) |
| `Facility.Name` | `Facility` |
| `JobType.Name` | `EmploymentType` |
| `StartDate`, `DurationWeeks` (0 = permanent, same in both) | `StartDate` (date only), `DurationWeeks` |
| `Shift` (free text) | `Shift` |
| `CompValue`/`CompValueMax` (max defaults to min)/`CompUnit`, `Hirehub:Currency` | `Compensation` (Hour/Day/Week/Year → Hourly/Daily/Weekly/Annual); **omitted** when there is no pay range, because HireHub wants all four members or none |
| `Status`, `IsActive`, `IsDeleted` | `Status`: Published → Open, Paused → OnHold, Filled → Filled, Closed → Closed, deleted or inactive → Cancelled. **A Draft is never sent** (`Skipped`) |
| `Description` paragraphs, `Requirements`, `Highlights`, then `ReferenceId`, discipline, `Setting`, `HoursPerWeek`, `Call`, `OpenPositions`, `EndDate`, `IsTelehealth`, `IsBoardCertificationRequired`, `IsHot` (as "Urgent") | `Description` (plain text; markup stripped) |
| the site's job URL | `ExternalUrl` (`{SiteBaseUrl}/{specialty-slug}-jobs/{discipline-slug}/{state-slug}/job-{ReferenceId}`, what the website's `jobPath` builds) |
| `ModifiedTimestamp ?? CreatedTimestamp` | `SourceUpdatedAt` |
| — | `PostToCareerSite` = `Hirehub:PostJobsToCareerSite` and Open and has pay and has a URL (HireHub 422s otherwise) |

Not sent: `Zip`, `Latitude`/`Longitude`, `IsFeatured`, `PostedDate`, `FilledDate`, `ViewCount`, the
template link. The creating seat is sent only as the job's recruiter (`ExternalRecruiterUserId`).

**Clinician → `BatchIntegrationCandidateItemModel`** (`POST /candidates:batch`) — only `FirstName`, `LastName`, `Email`, `Phone`
(mobile, else home) and `SourceUpdatedAt` exist (plus the `ExternalId`) on HireHub's person. An inactive clinician is not
sent. The password hash and every other account field never leave; a test pins the model to those
five properties and the id. The **resume** is separate (`UploadResume`): the clinician's typeset
`CurriculumVitae` document if they have one, else their current `Resume`, if it is a PDF, DOC or
DOCX of at most 10 MB (HireHub's limits; the site also accepts images), sent as a batch of one
(`UploadResumesManyAsync`). `Sync`
uploads one only when the upsert answered `HasResume = false`, so repeat syncs do not re-send files
(HireHub allows 60 uploads a minute).

**JobApplication → `BatchIntegrationApplicationItemModel`** (`POST /applications:batch`, create-once) — `CandidateExternalId` and
`JobExternalId` point at the rows already pushed; `Text` → `CoverLetter`; `Source` → the channel
name; `CreatedTimestamp` → `AppliedAt`. The clinician's professional profile has no HireHub field, so
it rides along as **`SupplementalAnswers`** (shown read-only to recruiters): headline, discipline,
specialty, years of experience, NPI, board status (certified / eligible), licensed states, location,
available-from, LinkedIn. Licensed states come from the clinician's `ClinicianStateLicense` rows (active,
not training, not expired or rejected; "(compact license held)"), read separately because the
clinician has no license collection — `LicensesFor` does one query per sync chunk; a profile with
no license rows falls back to its self-reported `LicensedStateAbbrs`. DEA, Medicaid, FCVS, visa and
green-card details never leave. `Push` sends the job and the clinician first (`pushDependencies`;
`Sync` turns that off). A withdrawn application (`IsWithdrawn`) is also withdrawn in HireHub
(`POST /applications:withdraw`, a batch of one from `Push`) unless HireHub already shows it withdrawn.
`FacilityNote`, the pipeline `Status` (other than withdrawn), interviews and offers never leave —
HireHub runs its own pipeline and its Integration API has no way to set a stage.

## Configuration

`Hirehub` section (`appsettings.json` ships it with `Enabled: false` and an **empty** `ApiToken`):

| Key | Default | |
|---|---|---|
| `Enabled` | `false` | the kill switch |
| `BaseUrl` | `https://integration.hirehub.cc` | host only; `appsettings.Development.json` points it at local HireHub, `http://localhost:56190`. The Admin > HireHub tab's Test and Sync talk to this host |
| `ApiToken` | empty | `hh_...`, from HireHub Admin > Integrations. Normally entered on the website's Admin > HireHub tab instead (stored encrypted, wins over this). Never commit it |
| `SyncRequestsPerMinute` | `540` | the worker's pacing, under HireHub's 600; `0` disables pacing (tests) |
| `SiteBaseUrl` | `https://www.locumtenens.cc` | builds job and link URLs; empty leaves them out |
| `Currency` | `USD` | sent with the pay range |
| `PostJobsToCareerSite` | `false` | also list open jobs on HireHub's public career site |
| `SyncBatchSize` | `100` | rows loaded per round trip during a sync; for jobs also the size of each `:batch` request (capped at 250) |
| `AutoSyncIntervalMinutes` | `15` (`2` in Development) | how often the worker queues an incremental sync by itself; `0` turns it off ("Automatic syncing") |

`deploy-private/docker-compose.yml` passes `Hirehub__Enabled`, `BaseUrl`, `ApiToken`, `SiteBaseUrl` and
`AutoSyncIntervalMinutes` from `HIREHUB_ENABLED`, `HIREHUB_BASE_URL`, `HIREHUB_API_TOKEN`,
`HIREHUB_SITE_BASE_URL` and `HIREHUB_AUTO_SYNC_MINUTES` in `.env`; all default to "off, production host".

HireHub allows 600 requests a minute per integration client (burst 100) and answers 429 with
`Retry-After` over that. A sync paces itself to `SyncRequestsPerMinute` and waits out a 429 before
retrying; a 401 (bad token) is fatal and stops the run. **Runtime token**: `HirehubSettings` is a
singleton, so `IHirehubConnectionService.ApplyStored` copies the stored token and switch onto it
before each run and the Admin screen's Save; `IHirehubClientFactory` builds the client from that.

## Automatic syncing

`HirehubSyncWorker`, when it has nothing queued, asks `IHirehubSyncRunService.QueueScheduled()` (at
most every 30 s, `AutoSyncCheckInterval`) whether a sync is due, and if so queues an ordinary
incremental run that it then claims like any other. No new table, column or migration: the schedule
is `Hirehub:AutoSyncIntervalMinutes` and the cursor is the same "last *Completed* run's start" a
manual incremental sync uses. It queues only when **all** of these hold:

- `AutoSyncIntervalMinutes` is above 0 and the integration is configured (token saved, switched on).
- Nothing is queued or running.
- **A person has already run a sync that finished cleanly.** The first sync sends every user, and
  HireHub emails each new one a set-password link; saving a token must never trigger that by itself.
- The last run ended at least one interval ago, or 30 minutes ago if it `Failed` or was `Aborted`
  (a bad token or a dead HireHub is not retried every interval).
- A user, clinician, job or application was created or changed since that clean run started. This
  keeps an idle board from filling the history with empty runs; the check is deliberately looser
  than each stage's own filter, so the worst case is one spare run.

An automatic run has `RequestedByFacilityUserId = null`, which the Admin screen shows as
"automatically" (the same null also means "that seat was removed"; the screen cannot tell them apart).
A change therefore reaches HireHub within about one interval, which is why the demo configuration
(`appsettings.Development.json`) uses 2 minutes. It is **not** the per-write push below, and it is
written for the single API instance the deployment has.

## Hooking it up (per-write pushes, later)

The services are `[ScopedLifetime]`, registered by `InstallServicesAllAssemblies` because
`WebsiteApi/Startup.cs` includes this assembly (`.Include<HirehubSyncService>()`). To push on a
write, inject the service into the feature service and call it after the save:

- `JobService.Create`/`Update`/status changes → `IHirehubJobService.Push(job)` (or `Push(id)`)
- `ClinicianService.Register`/`Update` → `IHirehubClinicianService.Push(clinician)`; a document upload
  → `UploadResume(clinicianId)`
- application submit/withdraw → `IHirehubApplicationService.Push(application)`
- a scheduled catch-up → `IHirehubSyncService.Sync(since)`

Because the services never throw, the call can sit inside the write without a try/catch — but it is
an outbound HTTP call, so prefer queueing it (`Features/<Noun>/Tasks`, standards §22) over awaiting it
in the request once a task runner exists. Mind the convention tests: a feature service's
constructor takes `IServiceConfiguration` first and nothing `IServiceConfiguration` already
provides, and the new dependency is an extra argument after it.

## Not done

- Nothing reads from HireHub: no pull of application stages, `nextUpdatedSince` feeds, postings or
  the company profile (the client has them).
- Per-write pushes (above): a change waits for the next automatic sync, up to `AutoSyncIntervalMinutes`.
  An incremental run starts from the last *Completed* run's start, so a run that ended with errors
  is retried by the next one.
- A user pushed here is **emailed a set-password link by HireHub**; nothing in this project can
  suppress that.
- A clinician who becomes inactive is skipped, not removed in HireHub (the client has `Candidates.UnlinkBatchAsync`,
  which unlinks this client from the candidate and is left for a deliberate decision).
- Against the real API only the contract in the package's OpenAPI document was used. Nothing here has
  been run against a live or local HireHub; the tests fake `IHireHubIntegrationClient`.
