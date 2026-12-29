# AGENTS.md

## What this is

Convention tests (standards §25): the coding standard turned into failing tests, by reflection
over the API, service and data assemblies. Nothing here boots a host or calls an endpoint; each
test walks types and lists every violation it finds, so one run names every offender rather than
the first.

Kept apart from `WebsiteApi.Tests` on purpose — a convention break should read as a convention
break, not be buried among integration failures. References `Nullref.LocumTenens.WebsiteApi`
(and through it everything below).

## Layout

```
Assemblies.cs                 The Api / Services / Data assemblies, the type sets every test walks,
                              and AssertNone(failures, rule)
ControllerConventionTests.cs  12 - standards §15-§16
ModelConventionTests.cs       11 - standards §9
ServiceConventionTests.cs      6 - standards §8, §13, §14
DataConventionTests.cs         6 - standards §3-§5
```

35 tests, all `[Fact]`.

## What they enforce

- **Controllers**: a `[SwaggerOperation]` summary on every action; an explicit
  `[Authorize]`/`[AllowAnonymous]` on every action or its controller, and no class-level
  `[AllowAnonymous]` with `[Authorize]` actions; every parameter `[Required]` with a `[From*]`;
  reference-type parameters are `IModel`/`ISearchCriteria` (or `string`); `ISearchCriteria` is
  `[FromQuery]`; no `[FromBody]` on a GET or a value type; action-name prefix matches the verb;
  `DefaultApiResponses.CheckControllerActions` passes; `...NoReturn` returns `Task<ActionResult>`;
  route constants are lowercase; controllers take only `ILoggerFactory` and `IMediator`.
- **Models**: no `IModel` references an entity type; query models are `IModel`; every string has
  a `[MaxLength]`; enum properties carry `[EnumDataType]`; enum names are unique; no `DateTime`;
  NodaTime properties carry `[LocalDateRange]`/`[LocalDateTimeRange]`; non-nullable value types
  are `[Required]`; `[AutoTrim]` only on an `IValidatableObject`; a `[ReadOnly]` model is never an
  input and has no public setters.
- **Services**: every `ServiceBase` class has `[ScopedLifetime]`; nothing re-injects what
  `IServiceConfiguration` already provides; `IServiceConfiguration` is the first constructor
  argument; no `Async` suffix and no method repeating its interface's noun (`IJobService.GetJob`
  fails); installers have parameterless constructors; `UserContextModel` is not
  attribute-registered.
- **Data**: the context builds (which is when `ContextBase`'s MaxLength/Required guards fire);
  entity keys are `Guid` with an `internal` setter and no `[Key]`; every entity string has
  `[MaxLength]`/`[MaxLengthUnbounded]`; an entity with bounded strings has a nested
  `MaxLengthValues`; enums live only in Domain.Types with the `Constants` suffix; DbSets are
  `virtual`, `protected set` and named after the entity.

## Conventions

- **Fix the code, not the test.** A failure here is the standard being broken. The only carve-outs
  are deliberate deviations recorded in the owning project's `AGENTS.md`, and each is written into
  the test with a comment saying why:
  - `EveryParameter_IsRequired_AndHasABindingSource` exempts an optional `[FromQuery]` parameter
    with a C# default (`[Required]` there makes ASP.NET 400 when the key is absent) and lets an
    `IFormFile` go without `[FromForm]` (Swashbuckle 6 throws generating the operation). Do not
    tighten either back.
  - `EveryAction_StatesItsAccessDecision` stands in for standards §21's `[HasPermission]` check —
    this platform has no `PermissionConstants`, by design (see `WebsiteApi/AGENTS.md`).
- New rule: add a `[Fact]` in the file for its layer that builds a list of offenders and calls
  `AssertNone(list, "what is wrong")`. Put new type sets in `Assemblies.cs` rather than
  re-deriving them per test.
- Rules that need a running host (DI resolution, the OpenAPI document, status codes) belong in
  `WebsiteApi.Tests`, not here.

## Known gaps / verification status

- All 35 pass on Linux with SDK 10.0.401. Not run on the Windows host.
- Reflection sees attributes, not behavior: `[EnumConstraint]` being present does not mean the
  database has a CHECK constraint (it does not), and a correct `[Indexed]` does not prove the
  index is unique — see `Nullref.LocumTenens.DataStorage/AGENTS.md` for both package quirks.
