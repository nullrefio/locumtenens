# AGENTS.md

## What this is

Cross-cutting helpers whose only project dependency is `Nullref.LocumTenens.Domain.Types` (the
`...Constants` enums and `DatabaseConstantValues`), which it passes on: every other project reaches
Domain.Types through this reference, and every project's `GlobalUsings.cs` (bar Domain.Types
itself and `WebsiteApi.ValidatorTests`) carries `global using Nullref.LocumTenens.Domain.Types;`. Everything here is either
used by more than one layer, or has to be identical across layers that cannot see each other.
That second reason is the important one — most of this file exists because a slug or a hash
computed two different ways in two projects is a bug nobody finds until a page 404s or a login
stops working.

Nothing here touches the database, DI, or ASP.NET. If a helper needs any of those, it belongs in
`Services.Core` instead.

## Layout

```
PasswordHasher.cs             PBKDF2/HMAC-SHA256, format {iterations}.{salt}.{hash}
PasswordPolicy.cs             Rules for a *new* password
JwtSettings.cs                Bound from the Jwt config section
SeoSlug.cs                    Name → URL segment, and the -jobs suffix
JobReferenceIdGenerator.cs    The 8-char [A-Z0-9] public job id
AutoTrimAttribute.cs          Trims a bound string property
HtmlUtilityExtensions.cs      Sanitize + preview extraction
ValidatableObjectExtensions.cs  .Validate() on a UI model, throwing RequestValidationException
SecureToken.cs                Cryptographically random opaque tokens
GeoLocationSettings.cs        Bound from the GeoLocation config section
HirehubSettings.cs            Bound from the Hirehub config section; the kill switch, and ApplyStored (a token saved on the Admin screen wins over configuration)
SecretProtector.cs            ISecretProtector: AES-256-GCM, key derived (HKDF) from Jwt:SigningKey — for the stored HireHub token. Tests live in Integrations.Hirehub.Tests (there is no Infrastructure.Tests project here)
ModelMaxLengthValues.cs       UnboundedText (= int.MaxValue) for model strings fed from text columns
ConfigurationProviders/ConfigurationExtensions.cs   StandardConfig(args)
ZipPlaceIndex.cs              Every US ZIP (50 states + DC) with place, centroid, population and county, from the embedded Resources/zip_place.csv.gz (GeoNames CC BY 4.0 + HUD USER crosswalk; built by tools/market-data/build.py). Used by the seeder (placement) and JobService (ZIP to county). Tests: Services.Core.Tests/Features/MarketData/Utilities/ZipPlaceIndexTests
GlobalUsings.cs
```

## The three that are load-bearing

**`SeoSlug`** is the single definition of how a taxonomy name becomes a URL segment. Three
things must agree on it exactly: `MockDataSeeder` writes slugs into the database, the website
resolves a route segment back to a taxonomy row (`src/lib/lookups.tsx`) and builds its own hrefs. `Allergy/Immunology` has to become `allergy-immunology` in all three. Never write
a local `.ToLower().Replace(" ", "-")`.

The `-jobs` suffix lives here too, as two idempotent extensions. The public URL carries it
(`/allergy-jobs`); the stored column does not (`allergy`). Both directions are applied in places
that cannot know whether it is already there, which is why both are idempotent.

**`JobReferenceIdGenerator`** produces the code a clinician quotes on the phone and the last
segment of every job detail URL: 8 characters drawn from `[A-Z0-9]` (36^8 ≈ 2.8 trillion
combinations), zero collisions checked — at demo scale the odds are negligible and the unique
index on `job.reference_id` is the backstop. The overload taking a `Func<double>` exists so
`MockDataSeeder` can pass its own seeded generator: **a reseeded database must produce the same
reference ids, and therefore the same URLs**, or every link anyone wrote down is dead.

**`PasswordHasher`** is the only thing between the demo and a plaintext password column. It is
salted, so two accounts with the same password do not share a hash. `Verify` returns false for a
malformed stored hash rather than throwing — one bad row must not 500 the login endpoint.

## Occupation map and wage factor

`OccupationMap.SocFor(disciplineCode, specialtySlug)` maps a credential and specialty to a BLS SOC code (null where none fits; `AllSocCodes` lists what it can return,
`AllHealthcarePractitioners` is 29-0000). `WageFactor` holds the D5b arithmetic (floor 0.85, ceiling 1.20, `Compute` with the 29-0000 fallback, `Scale` and `StepFor`
for the per-unit rounding). Both are shared by the seeder and the pay-context read so the sentence on `/pay` and the seeded pay cannot disagree.

## Conventions

- `PasswordPolicy` applies to the change-password and reset paths, **not** to registration.
  The seeded accounts ship with the documented demo password `test`, and tightening registration
  is a product decision with a client-side counterpart: the sign-up form has to state the rule
  before the user types, not fail them after.
- `PasswordPolicy` has a maximum as well as a minimum. PBKDF2 hashes whatever it is handed, so
  an unbounded field is a cheap way to make every login attempt expensive.
- `JwtSettings.Audience` is not optional in practice. `TokenService` passes it straight to
  `JwtSecurityToken`, and an empty string makes the library omit the `aud` claim while the API
  still sets `ValidateAudience = true`. The symptom is a successful login followed by a 401 on
  the very next call, which is why `Startup` refuses to boot without it.

- **`StandardConfig(args)` is the configuration order for the console runnables** — the
  migration runner and the TestHarness: `appsettings.json`, then `appsettings.development.json`
  (Debug builds only), then the command line, then environment variables, all read from
  `AppContext.BaseDirectory` so a runnable finds its own files however it is launched. It clears
  the existing sources first. **The API deliberately does not use it** — clearing the sources
  would discard the settings `WebApplicationFactory` injects for the integration tests — and keeps
  WebApplication's default chain. Do not "fix" the API to call it; see
  `Nullref.LocumTenens.WebsiteApi/AGENTS.md`.
- `ModelMaxLengthValues.UnboundedText` is how a service-layer model says "no cap" for a string fed
  from a `[MaxLengthUnbounded]` column, so every model string still carries a `[MaxLength]` (a
  validator test requires one) without inventing a limit the column does not have.

## Tests

Covered from `Nullref.LocumTenens.DataStorage.Services.Core.Tests/Infrastructure/InfrastructureTests.cs`
rather than from a test project of its own — these are small enough that another project to hold
them would cost more than it returns. `StandardConfig` has no test.

## Known gaps / verification status

- Built and tested on Linux with SDK 10.0.401; not run on the Windows host.
- The project carries a `FrameworkReference` to `Microsoft.AspNetCore.App`, so "nothing here
  touches ASP.NET" is a rule of practice, not something the build enforces.

PayHours.cs                   The one day/week/year-to-hour constants (9, 40, 2,080) shared by the seeder and the pay context.
