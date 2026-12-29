# AGENTS.md

## What this is

The bottom of the dependency order: every enum the platform stores, and the database-wide names
more than one layer has to agree on. It has **no project or package dependencies**, so anything —
the data layer, the services, the API, a future mobile client or tool — can reference it without
pulling in EF Core. `Nullref.LocumTenens.Infrastructure` references it and passes it on, and every
project's `GlobalUsings.cs` except this one and `WebsiteApi.ValidatorTests` carries
`global using Nullref.LocumTenens.Domain.Types;`, so no file needs a `using` for it.

Dependency order: Domain.Types ← Infrastructure ← DataStorage ← Services.Core ← WebsiteApi.

## Layout

```
...Constants.cs              One file per enum (16): ApplicationSource, CompUnit, DevicePlatform,
                             DocumentType, FacilityUserRole, InterviewMode, InterviewStatus,
                             JobApplicationStatus, JobStatus, LicenseStatus, NotificationCategory,
                             OfferStatus, ReferenceStatus - each with the Constants suffix.
DatabaseConstantValues.cs    CollationName = "ci_collation"
GlobalUsings.cs
```

Namespace `Nullref.LocumTenens.Domain.Types` for all of it.

## Conventions

- **Every enum lives here and ends in `Constants`** (standards §3). Write
  `JobStatusConstants.Published`, not `DbEntity.JobStatus.Published` — the old enums in
  `DataStorage/Entity` and `NotificationCategory` in Services.Core are gone.
  `WebsiteApi.ValidatorTests` fails an enum declared anywhere else or without the suffix, and fails
  two enums with the same name.
- **The integer values are contractual.** They are what the database stores. Append a member with
  the next number; never renumber or reorder. The JSON contract is the member *name*, so renaming
  a member is a breaking API change too.
- **No `Unknown = 0` member — do not fix this back.** Standards §3 asks for one, but these enums
  were stored before this project existed and `0` is already a real state in every stored one that starts at 0
  (`New`, `Draft`, `Proposed`, `Unverified`, `Pending`, `Admin`, `Hour`, ...). Adding `Unknown`
  would renumber every stored row. (`DocumentTypeConstants` deliberately starts at `Resume = 1`;
  `NotificationCategoryConstants` is never stored.)
- The XML docs on each enum explain the domain rule behind it (why five application stages, why
  `OfferStatusConstants.Expired` is a stored state that can be wrong). Keep the reasoning there,
  next to the values.
- `DatabaseConstantValues.CollationName` is the case- and accent-insensitive ICU collation every
  string column uses. `DataContext` creates it; a raw `Contains`/`LIKE` against a column with it
  throws `0A000` on PostgreSQL — search through `ApplySearch()` or `WhereContainsCi`.
- Adding an enum: put it here with the suffix, give the entity property
  `[EnumConstraint(typeof(XConstants))]` and the model property `[EnumDataType(typeof(XConstants))]`.
  The Swagger schema name carries the suffix, so the website's generated types change with it.

## Tests

No tests of its own. `WebsiteApi.ValidatorTests.DataConventionTests.Enums_LiveInDomainTypes_WithAConstantsSuffix`
and `ModelConventionTests.EnumTypeNames_AreUnique` guard the rules above, and
`Services.Core.Tests`' `Pipeline_HasExactlyFiveStages_InOrder` guards `JobApplicationStatusConstants`.

## Known gaps / verification status

- Built and tested on Linux with SDK 10.0.401; not run on the Windows host.
- Moving the enums changed no member name or integer value, and no wire value; only the Swagger
  schema names gained the suffix.

License Planner adds `CompactKindConstants`, `CompactMemberStatusConstants` (stored) and `LicensePathConstants` (computed, returned by the API, never stored).
