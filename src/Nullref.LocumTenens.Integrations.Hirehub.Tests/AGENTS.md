# AGENTS.md

## What this is

Tests for `Nullref.LocumTenens.Integrations.Hirehub`. Every test runs against a fresh in-memory
`DataContext` seeded by the real `MockDataSeeder` (`smallTest: true`, the same fixture the
`Services.Core` tests use) and a **faked `IHireHubIntegrationClient`** (Moq — the generated
clients are interfaces). Nothing talks to a real HireHub.

**Status: migrated to the batch-only API (package `2026.1002.2230`); built and run with the .NET 10 SDK: 201 tests passed. The automatic-sync tests added since (in `HirehubSyncRunServiceTests`) have not been compiled or run.**

## Layout

`HirehubTestBase` builds the context and the fake client. The Integration API has **no single-item write**, so
the fake answers only the batch calls (`UpsertBatchAsync` of users, jobs, candidates and applications, `DeactivateBatchAsync`,
`WithdrawBatchAsync`, `UploadResumesAsync` - both overloads, because `UploadResumesManyAsync` uses the cancellable one) with
`Created` / `Updated` per item, and records what was sent (`pushedUsers`, `pushedJobs`, `pushedCandidates`, `pushedApplications`,
`deactivatedUsers`, `withdrawnApplications`, `uploadedFiles`/`uploadedResumes`) and each request's size (`*BatchSizes`). A test
overrides one with a different answer built by `UserAnswer` / `BatchAnswer` / `CandidateAnswer` / `ApplicationAnswer` (a status
per item, e.g. `Ignored` for a stale payload, `Failed` with an error code), or makes it throw to fail the whole request. A
test that overrides a setup replaces its recording callback too. It also sets `SyncRequestsPerMinute = 0` so tests are not
paced, and offers `NewUserService` and its siblings, plus `LoadJob`,
`LoadClinician` and `AddApplication`. Then one file per source file:

| Class | Covers |
|---|---|
| `Utilities/HirehubTextTests` | `Clip`, `PlainText`, `ToUtc`, external-id format |
| `Utilities/JobExtensionsTests` | field mapping, status mapping (incl. deleted/inactive → Cancelled, draft → null), pay units, omitted compensation, site URL, `PostToCareerSite` preconditions, description contents, length limits, `IsLoadedForHirehub` |
| `Utilities/ClinicianExtensionsTests` | name/email/phone mapping, the four-field person shape, which documents count as a HireHub resume |
| `Utilities/ApplicationExtensionsTests` | id references, source labels, supplemental answers (board status, licensed states), licensed states (inactive/training/expired/rejected/past-expiry excluded, compact flagged), `LicensesFor` |
| `Services/HirehubJobServiceTests` | push outcomes, reload of an unloaded job, disabled/unconfigured skip, draft skip, stale write, HireHub error codes, fatal 401/429, transport failure, sync batching, `since`, abort and continue-on-failure |
| `Services/HirehubClinicianServiceTests` | push, inactive skip, conflict code, resume upload rules, resume-on-sync only when HireHub has none |
| `Services/HirehubApplicationServiceTests` | dependency order, `pushDependencies: false`, repeat, draft job, dependency failure, duplicate, withdraw (and not twice), sync |
| `Services/HirehubSyncServiceTests` | users → candidates → jobs → applications order; a fatal stage (including users) stops the run |
| `Services/HirehubUserServiceTests` | seat mapping (role, facility), inactive skip, sync |
| `Services/HirehubConnectionServiceTests` | save/replace/remove the encrypted token, hint, test, `ApplyStored` precedence over configuration |
| `Services/HirehubSyncRunServiceTests` | queue, claim, progress, stale-run recovery, the worker's `RunNext`, automatic queueing (`QueueScheduled`: off, unconfigured, never the first sync, busy, interval, nothing changed, back-off after a failure; the worker's check interval) |
| `Services/HirehubInstallerTests` | the client resolves with nothing configured, binding, unparseable URL, `IsConfigured` |

## Things that bite

- `smallTest` seeds **no** `ClinicianDocument` or `ClinicianStateLicense` rows (and `Clinician` has no
  license collection): a test that needs a resume or a license adds it itself. The clinician service
  only sends a `DocumentType.Resume` (not `CurriculumVitae`) that is a PDF/DOC/DOCX of 10 MB or less.
- `smallTest` seeds six jobs (two specialties of demand weight 1, `jobsPerWeightUnit` 3) with a random
  publishing status; `HirehubTestBase` forces them all to Published/active so counts are stable.
- Withdrawal is `JobApplication.IsWithdrawn`, not a status (`AddApplication(isWithdrawn: true)`).
- The fake answers every item `Created`; a test for "second push" or "HireHub has a newer copy"
  re-sets the batch answer to `Updated` / `Ignored` for each item.
- `WebsiteApi.Tests/ServiceInstallerTests` also resolves the HireHub services through the real
  `Startup`, which is what proves `.Include<HirehubSyncService>()` is wired.
