# AGENTS.md

## What this is

The console app that runs `MockDataSeeder` against a **real PostgreSQL database**. It exists as
a separate project from `Nullref.LocumTenens.MockData` so that the seeder itself stays a class
library with no `Main`, no `appsettings*.json` and no opinion about where it is pointed.

## Running it

```
dotnet run --project Nullref.LocumTenens.MockData.TestHarness
```

> **This is destructive.** With `MockData:PurgeData` true — the default — it deletes every
> facility, clinician, job, application, saved job, saved search and message in the target
> database before rebuilding them. **Check what `ConnectionStrings:Default` points at before you
> run it.**

It always targets PostgreSQL. There is no in-memory fallback, deliberately: a seeder that
silently filled a throwaway database instead of the one you meant would be worse than useless. No
connection string means a fatal log line and exit code 1.

## Configuration

| Key | Default | Meaning |
|---|---|---|
| `ConnectionStrings:Default` | — | Required. No default, and no fallback. |
| `MockData:PurgeData` | `true` | Wipe the mock tables before seeding. |
| `MockData:JobsPerWeightUnit` | `25` | Catalog size multiplier — see below. |

Configuration is `StandardConfig(args)` from Infrastructure: `appsettings.json`, then
`appsettings.development.json` (Debug builds only — a Release build ignores it), then the command
line, then environment variables, all read from the build output folder. `DOTNET_ENVIRONMENT` is
not consulted. So a deploy can point this at a different database without editing anything
(`ConnectionStrings__Default=...`), and so can a one-off run
(`dotnet run -- --ConnectionStrings:Default=...`). The Npgsql wiring is the shared
`UseLocumTenensNpgsql`, the same call the API and the migration runner make.

**No connection string is committed.** `appsettings.json` ships with an empty one. Put your local
database in `appsettings.development.json` and keep it out of source control — the reference
solution this was modeled on has a live remote host and password committed, and that is not a
pattern to copy.

## Catalog size

`JobsPerWeightUnit` multiplies each specialty's `DemandWeight`. Total weight across the 257
specialties is 831:

| Value | Jobs | Use |
|---|---|---|
| 1 | 831 | the smallest full catalog (the test suites seed less — `smallTest` / `SeedMinimal`) |
| 5 | 4,155 | a quick local database |
| 25 | 20,775 | the default; a demo that looks like a real board |

## Notes

- Seeding is idempotent at the top level: if `Job` already has rows, it backfills the facility
  user parties and returns rather than doubling the catalog. To genuinely reseed, leave
  `PurgeData` true.
- `PurgeData` uses EFFunctional's `Delete()` (`PurgeExistingData`), a bulk delete on PostgreSQL.
- **Run the migrations first.** `Seed()` calls `Database.EnsureCreated()`, so against an empty
  database it *will* create a schema — but one with no `__ef_migration` history and no
  `public.calc_distance`, after which the migration runner fails. See
  `Nullref.LocumTenens.DataStorage.Migrations`.

## Tests

None; it is a thin host. The seeder it runs is exercised by both test suites on the in-memory
provider.

## Known gaps / verification status

- Built on Linux with SDK 10.0.401. It has **not** been run against PostgreSQL since the schema
  was re-squashed into a single `InitialCreate` with the `__ef_migration` history table, and not
  on the Windows host. An existing database must be dropped and recreated through the migration
  runner before this will seed it.
