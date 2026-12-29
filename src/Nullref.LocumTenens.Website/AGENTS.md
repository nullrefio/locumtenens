# AGENTS.md

## What this is

The front end: the public SEO pages, the clinician side and the facility side. React 18 + Vite 5
+ React Router 6, TypeScript, hand-authored CSS.

No component library, no CSS framework, no state manager. The data layer is `src/lib/api.ts` plus
per-page hooks, and the design system is one stylesheet. That is a deliberate choice for a demo
that has to look considered rather than assembled — but it means the conventions below are the
only thing keeping it coherent, because no library is enforcing them.

This project is **not** in `LocumTenens.slnx`. `dotnet build` proves nothing about it.

## Commands

```
npm run dev            # Vite at http://localhost:5684, proxying /api to :6244
npm run build          # tsc -b && vite build
npm run typecheck      # tsc --noEmit -p .
npm run lint           # eslint . (flat config, eslint.config.js)
npm run format         # prettier --write . — see Tooling before running it
npm run format:check   # prettier --check .
npm run test           # vitest run — unit tests for src/lib
npm run generate:api   # openapi.json -> src/lib/api-schema.d.ts (the committed contract)
npm run generate:api:live  # the same from a running API's swagger.json on :6244
npm run check:api      # fails if api-schema.d.ts is not what openapi.json generates
npm run verify         # the gate: check:api -> typecheck -> lint -> test -> build. Must pass before pushing.
npm run smoke          # load every route in Chromium and assert it renders
npm run flows          # click, post and apply through the real UI — see smoke/ below
npm run verify:smoke   # smoke + flows (what `verify` used to be)
npm run test:e2e       # the Playwright suite in e2e/ — needs a server already running, see e2e/README.md
```

`npm run dev` against a running `Nullref.LocumTenens.WebsiteApi` on **6244** is the normal loop —
Vite proxies `/api` to that one address. The Node mock API (`smoke/mock-api.mjs`, `dev:mock`,
`mock-api`) that earlier versions of this file described no longer exists; `smoke/`, `flows` and
`e2e/` all run against the real API.

## Tooling

Per the coding standard's frontend section (§26 "Tooling"):

- **TypeScript `strict`** (`tsconfig.json`, plus `noUnusedLocals`/`noUnusedParameters`). `tsconfig`
  covers `src/` and `smoke/`; `e2e/` is type-checked by Playwright when it runs.
- **ESLint 9 flat config** (`eslint.config.js`): `@eslint/js` + `typescript-eslint` recommended,
  `eslint-plugin-react-hooks` (flat `recommended`, which includes the React Compiler rules) and
  `eslint-plugin-react-refresh` (`vite` preset) on `src/`; JS + TS recommended with Node globals on
  `e2e/`, `smoke/` and the root config files; `eslint-config-prettier` last. Three rules are
  downgraded to **warn** because they flag deliberate pre-existing patterns that need a structural
  change, not a lint fix — `react-hooks/set-state-in-effect` (every page fetches in `useEffect`
  and sets state; the real fix is TanStack Query hooks in `lib/queries.ts`, as §26 asks),
  `react-refresh/only-export-components` (the context modules export their hook beside the
  provider), `react-hooks/purity` (`Date.now()` in render for countdowns). `npm run lint` has 0
  errors and ~36 warnings; do not add new ones.
- **Prettier** (`.prettierrc.json`): no semicolons, single quotes, trailing commas,
  `printWidth: 100`, `endOfLine: auto` (the files are CRLF on Windows). The existing code predates
  it and was written to ~120 columns, so `npm run format:check` currently fails on most files and
  is **not** part of `verify`. Do not run `npm run format` across the tree inside a feature change —
  it would bury the real diff. Format the files you touch, or reformat the tree in a commit of its
  own and then add `format:check` to `verify`.
- **Vitest** (`test` block in `vite.config.ts`, `environment: 'node'`), co-located as
  `src/**/*.test.ts`. `src/lib/api.test.ts` covers the error handling (both validation shapes,
  sign-out on 401/403/423 only for authenticated calls) and the unread-count unwrap against a
  stubbed `fetch`; `format.test.ts`, `seo.test.ts` and `jobSearch.test.ts` cover the
  pay/date formatters, every URL builder and meta builder, and the query-string <-> filter
  round-trip plus `toApiQuery` (including `locked`). Playwright specs in `e2e/` are `*.spec.ts`
  and are excluded from Vitest by the `include` glob.
- **The API client is generated** (§26). `openapi.json` in this folder is the committed contract —
  the .NET `ApiSpecTest` keeps it in step with the API. `npm run generate:api` runs
  `openapi-typescript` over it into `src/lib/api-schema.d.ts`; **never edit that file by hand**,
  regenerate it, and commit both together. `npm run check:api` (first step of `verify`, via
  `scripts/check-api.mjs`) regenerates to a temp file and fails if the committed one differs, so a
  contract change that skipped the client fails the gate. `api-schema.d.ts` is excluded from ESLint
  and Prettier.
- **`src/lib/types.ts` aliases the schema, it does not describe the wire.** Every model type is
  `Schemas['<ApiModelName>']` under the name the pages already used (`JobListItem` =
  `JobListModel`, `ApplicationStatus` = `JobApplicationStatusConstants`, `ClinicianLicenseWrite`
  = `CreateClinicianLicenseModel`, …). Only UI constants (`PIPELINE`, `JOB_STATUSES`,
  `FACILITY_ROLES`, …), the generic `Paged<T>`/`Listed<T>` envelopes (derived from the generated
  `JobListModel*` envelopes) and the `FacilitySeat` synonym are hand-written. Enum schemas carry
  a `Constants` suffix; the values on the wire are the plain names (`'Interviewing'`). The
  generated types mark every non-`[Required]` field optional (`field?: T | null`), so helpers that
  take a wire value accept `null | undefined` and test with `== null`, not `=== null`. `JobWrite`
  in `api.ts` is `Required<CreateJobModel>` because the job editor always holds every field.
  `Listed<T>` has **no** `totalItems` — the API's `ListItemsModel` never had one.
- **Errors.** `readFailure` in `api.ts` is the single place a failed response is handled: 401,
  403 and 423 (the API's "token no longer valid — sign in again") on a request that carried a
  token fire `UNAUTHORIZED_EVENT`, which `AuthProvider` answers by signing out. `ApiError`
  carries `status`, a message (`errorMessage`, else the first field error, else `title`) and
  `fieldErrors: Record<string, string[]>`, filled from either validation shape: 400
  `ValidationProblemDetails` (`errors: { Field: ["msg"] }`, from `[ApiController]` model
  validation) or 422 `UnprocessableEntityResponseModel` (`errors: { Field: [{ message, … }] }`,
  service-level validation).
- **`GET /message/unread-count` returns `{ "count": n }`** (`Schemas['UnreadCountModel']`), not
  a bare number; `fetchUnreadCount` unwraps it and returns the number.
- **Query-string types are still hand-written** (`JobQuery`, `ApplicationQuery`,
  `JobTemplateQuery`, `AnalyticsQuery`, `NewsQuery` in `api.ts`); the contract lists them as
  PascalCase query parameters, and ASP.NET binds them case-insensitively. **The sort parameter
  is `order`** (`field,direction`, e.g. `postedDate,desc`), bound by the API's
  `PagingCriteriaModel`/`SearchCriteriaModel`. Until 2026-09 the client sent `orderBy`, which the
  API ignored, so every sort control (job search, facility jobs, applications, templates) silently
  returned the API's default order. `api.test.ts` now asserts the query string carries `order`.
- **Every route is lazy-loaded** (`React.lazy` in `App.tsx`, §26), so each page is its own chunk.
  `Layout()` has the one `<Suspense>` boundary; its fallback (`RouteLoading`, skeleton lines)
  deliberately has no `<h1>`. `TrackPageViews` sits inside the boundary so a page_view still
  fires only after the page has rendered and set its title. A new route must be added as a
  `lazy(...)` const, not a static import.
- **This repo's `node_modules` is a Windows install.** Run `npm install` on the Windows host after
  pulling these devDependencies. From a Linux sandbox, copy the project (without `node_modules`)
  somewhere else and install there — never install into this folder from Linux.

## Layout

```
src/index.css        The entire design system. ~2,500 lines, tokens at the top.
src/App.tsx          The router; every page lazy-loaded. Route order matters — see below. `Layout()` hides
                      `<Footer />` whenever `useAuth().session` is set — signed-in clinician
                      and facility users get no marketing footer on any route, not just the
                      /clinician and /facility areas.
src/lib/seo.ts       Every URL in the app is built here.
src/lib/jobSearch.ts useJobSearch() — drives search and every landing page from the query string.
src/lib/api.ts       fetch wrapper, typed endpoints, ApiError. The one 401/403/423 handler.
src/lib/api-schema.d.ts  GENERATED by openapi-typescript from openapi.json. Never edit it.
src/lib/analytics.ts GA4 page_view / event helpers — see Analytics below.
src/lib/lookups.tsx  The taxonomy, loaded once and shared.
src/lib/types.ts     Friendly names for the generated wire types, plus UI-only constants.
src/lib/geo.ts       Haversine, for labeling a result with its distance. See Radius search.
src/lib/licensing.ts  License Planner wording, map colour mapping, formatters. Pure. See The License Planner.
src/lib/queries.ts   Data hooks (license planner, rate benchmarks). Hand-rolled; TanStack Query would replace this file.
src/lib/pay.ts       Rate Benchmarks wording, calculator validation/request building, formatting. Pure. See Rate Benchmarks.
src/lib/tileGrid.ts  US tile-grid layout for the License Planner map.
src/auth/auth.tsx    Session in localStorage under "locumtenens.session".
src/components/      Shared UI. ui.tsx holds the primitives — including Modal, a generic
                      overlay/dialog shell (title + arbitrary children, Escape and
                      backdrop-click to close) for anything beyond a yes/no prompt;
                      ConfirmDialog next to it stays the dedicated confirm/cancel case.
                      Both share the .overlay/.dialog CSS. Stat takes an optional `to` prop
                      and renders as a react-router `Link` instead of a `div` when set — the
                      global `a`/`a:hover` rules don't suit a stat card, so the linked variant
                      gets its own override (`a.stat`, `a.stat:hover`) right after `.stat.warn b`
                      in index.css rather than inheriting the blue-and-underlined default.
                      Charts.tsx has the inline-SVG chart shapes; StatusPills.tsx the badges for
                      the job, interview, offer, license, reference and seat-role enums.
src/pages/WalkthroughPage.tsx  /walkthrough — description + the narrated demo video, a native <video controls
                      preload="none" poster="/demo-poster.jpg"> in a rounded 16:9 frame (same as npidata.cc), with
                      a loader overlay only while it waits for data. The URL is hard-coded to production in
                      src/lib/walkthrough.ts (https://locumtenens.cc/demo/demo.mp4) so local dev plays the live
                      copy. The mp4 is not in the build; `deploy-private/copy-demo-video.bat` re-encodes
                      demo/out/locumtenens-site-voiced.mp4 to a ~6 MB 720p web copy (the 1080p master is ~30 MB and
                      stalled on the shared server) and uploads that to ~/locumtenens/dist/demo/demo.mp4. The poster
                      (public/demo-poster.jpg) is a frame ripped from it — redo it if the video changes. The home
                      page ends with components/WalkthroughTeaser.tsx (one button, never the video).
src/pages/           Public pages, then clinician/, facility/ and admin/ (site admins only — see The Admin area).
smoke/               routes.mjs, flows.mjs, taxonomy.json
e2e/                 @playwright/test suite — fixtures.ts, routes.ts, tests/. See e2e/README.md.
```

## Analytics

Google Analytics 4, property `G-5XDWF8FV9Q`. The gtag.js snippet is in `index.html`, configured
with **`send_page_view: false`** — deliberately. This is a SPA: the document loads once per visit,
so the snippet's own automatic page view would report one hit per session and nothing after it.

Every page view, including the first, is therefore sent from `<TrackPageViews />` in `App.tsx`,
which watches `useLocation()` and calls `trackPageView()` from `src/lib/analytics.ts`. Child route
effects flush before the parent's, so a page that sets its own `document.title` has already done so
by the time the hit is built. If you ever turn `send_page_view` back on, drop `<TrackPageViews />`
in the same change or every navigation is counted twice.

`analytics.ts` is a no-op when `window.gtag` is absent, which is the case in `npm run dev`, the
smoke and flow runs, the Playwright suite, and for anyone blocking the script — nothing needs to
stub it. Use `trackEvent(name, params)` for anything beyond page views; keep the calls in the
page or component that owns the action rather than threading analytics through `api.ts`.

Only `index.html` at the project root is real. `dist/index.html` is build output and is
overwritten by `npm run build`.

## News

`/news` and `/news/:slug` (`src/pages/NewsPage.tsx`) are a plain paginated list and detail view over the `NewsController` API — no SEO landing-page machinery, unlike the job routes below. The articles are seeded from locumtenens.cc press releases by `MockDataSeeder.AddNewsArticles` in `Nullref.LocumTenens.MockData` (the canonical source — the single `InitialCreate` migration creates only the table). The Node mock API that used to carry a copy of them is gone.

## The CV page

`/clinician/resume` (`src/pages/clinician/ResumePage.tsx`) uploads a CV and shows what the parser
read out of it — employers, schools, licenses, and the thirteen free-form sections — straight
back. That listing is the feature, not decoration: an upload that says only "done" is
indistinguishable from an upload that silently failed, and the clinician should find out that
their work history was misread here rather than when a facility does.

Three details it depends on:

- **The upload does not go through `send()`.** `uploadClinicianResume` uses `sendForm`, which
  omits `Content-Type` entirely — setting it by hand on a `FormData` body drops the multipart
  boundary the browser generates, and the API answers 400 for every file.
- **A download cannot be an `<a href>`**, because the route needs a bearer token.
  `downloadClinicianDocument` fetches the bytes and hands them to a temporary object URL.
- **Empty sections render nothing at all.** Nineteen headings over nineteen "none found" lines
  reads as a broken parse. When the document came back with `parseWarnings`, the page says
  explicitly that an empty section means "not extracted", not "not present".

The sections are read-only. The schema keeps hand-edited rows apart from parsed ones
(`AutoGenerated` — see `Nullref.LocumTenens.DataStorage/AGENTS.md`), so editing them is a real
feature rather than a text box, and a half-editable CV would be worse than an honest listing.

### The facility side can download the file, not just read the parse

The application detail page (`src/pages/facility/ApplicationDetailPage.tsx`) has a "Download
resume" button in its Profile card, shown only when `ApplicationDetail.clinicianHasResume` is
true. It calls `downloadApplicationResume` in `src/lib/api.ts`, the same object-URL-from-a-fetch
trick as `downloadClinicianDocument` above, but against `GET application/{applicationId}/resume`
rather than the clinician-only `clinician-document/{id}/content` route — see `src/AGENTS.md`'s
resume section for why the facility side is a separate endpoint rather than a shared one.

## The public clinician profile page

`/lt/{slug}` (`src/pages/ClinicianProfilePage.tsx`) is a LinkedIn-style, read-only page built
from a clinician's profile and parsed resume — public and anonymous, unlike every other
clinician-facing page in this list. `Clinician.Slug` (`src/AGENTS.md`'s hiring-workflow section)
is generated once at registration from the clinician's name, the same way `Facility.Slug` is;
`src/lib/seo.ts`'s `clinicianProfilePath` builds the URL and `fetchClinicianPublicProfile` in
`src/lib/api.ts` is the one call on this page that carries no bearer token.

One other screen links out to it, always `target="_blank"` so the facility user's own place in
the app is never lost: the facility `Messages` pane (`src/components/Messages.tsx`), under the
clinician-initials circle in the conversation list — gated behind that component's
`linkClinicianProfiles` prop, which only `FacilityMessagesPage` passes, since a clinician's own
inbox has no clinician counterparts to link to. Adding the icon there is also why that row
stopped being a `<button>`: a `<button>` cannot legally contain the profile link's own `<a>`, so
the row is now a keyboard-operable `<div role="button">` instead.

The facility application detail page (`src/pages/facility/ApplicationDetailPage.tsx`) used to
carry the same link next to the clinician's name, but no longer does: the application detail
page already surfaces everything the public profile would show, so the click-out was removed
as a redundant hop. `clinicianProfilePath` is now unused outside the `Messages` pane and the
route itself.

The page is deliberately narrower than the clinician's own account view or an applicant card —
no email, phone, NPI/DEA/Medicaid numbers or references, matching
`ClinicianPublicProfileModel` on the API side. It reuses the existing parsed-resume models
(`ClinicianEmploymentModel`, `ClinicianEducationModel`, `ClinicianParsedItemModel`) rather than
inventing new ones — the frontend types do the same, reusing `ParsedEmployment`, `ParsedEducation`
and `ParsedItem` from the CV page's own types rather than a second, parallel set.

## The credentials page

`/clinician/credentials` (`src/pages/clinician/CredentialsPage.tsx`) is licenses,
referees and the credentialing packet — everything a facility asks for after the CV
and before the start date. It is **not** the CV page, and the API enforces that
separation: a resume uploaded through `POST /clinician-credential/document` is a 400
with a message pointing at `/clinician/resume`, because only a resume is parsed and
nothing on the credential routes runs the parser.

Three things it depends on:

- **Both lists mix typed rows with parsed ones.** `ClinicianStateLicense` and
  `ClinicianReference` are now both the CV projection *and* the clinician-maintained
  credential, told apart by `isAutoGenerated`. Every row says which it is, and
  editing a parsed row makes it theirs — the API flips the flag, not the page.
- **Status is never editable here.** A clinician cannot verify their own license or
  answer their own reference, and a control that let them would make the badge
  worthless to the facility reading it. `status` is what is true today and
  `recordedStatus` is what is stored; they differ exactly when an expiry date has
  overtaken a verification.
- **The document upload is a raw `<input type="file">`, not `<TextInput>`.** The
  shared primitive is a plain function component and forwards no ref, and the ref is
  what clears the control after an upload so the same file can be chosen again after
  a failure. The upload goes through `sendForm` for the same multipart-boundary
  reason the resume upload does.

`downloadClinicianDocument` now takes
`Pick<ClinicianDocument, 'clinicianDocumentId' | 'fileName'>` rather than a whole
document, so a `CredentialDocument` reaches the same content route. One document
table, one way to read the bytes.

- **The license and referee rows are not `.applicant`.** They used to reuse that
  class from the applicant-board/pipeline UI, but `.applicant` is a 3-column grid
  (`38px avatar | content | aside`) built for rows with an avatar. These rows never
  had one, so their two `<div>`s (content, aside) auto-placed into the avatar and
  content columns instead, squeezing the header/detail text into a 38px-wide column
  — it looked fine in the markup and broken on screen. They now use `.credential-row`
  (`src/index.css`): content stacked full-width on top, a `.credential-row-foot` row
  underneath with the status badge on the left and the edit/remove buttons on the
  right. Don't put another row of this shape back on `.applicant` without a real
  avatar column.
- **The file input needs its own rule, not just `.input`.** `.input`'s `height: 38px`
  and `padding: 0 11px` style text inputs fine, but a native `<input type="file">`'s
  "Browse…" button ignores that box — it renders at the OS's own button height,
  unaligned and un-themed. `.input[type='file']` in `src/index.css` turns the input
  into a centerd flex row and restyles `::file-selector-button` to match
  `.btn-outline`; keep using it rather than styling a fresh file input from scratch.
- **Add/edit license and referee are `Modal`s, not fold-out forms.** They used to
  render inline inside the card, above the row list (`.credential-form`, now gone
  from `index.css`) — the same fold-out shape `scheduling-form` still uses. That
  meant the form and a long list of rows competed for the same vertical space and
  pushed everything below it down the page. Both forms are now the `Modal` from
  `components/ui.tsx` (the same one `AccountPage.tsx` uses for change-password):
  `open={licenseEdit !== null}` / `open={referenceEdit !== null}`, title picked
  by whether `.id` is set (edit vs add), `onClose` clears the edit state. Inside,
  use `dialog-actions` for the button row, not `form-actions` — the Modal's own
  padding replaces what `card-body`/`credential-form` used to add.

## The License Planner (`/licensing`)

A clinician picks a credential and the states they hold licenses in and sees, for each of the 60
locations, whether they can already practise there, whether an interstate compact gives them a
route, or whether they would apply to the board.
(Steps 8 and 9). It is a proof of concept and says so on every page ("not legal advice").

| URL | Page | Notes |
|---|---|---|
| `/licensing` | `pages/licensing/LicensingPage.tsx` | The tool. Credential, home state, held states live in the query string (`?discipline=&held=TX,CA&home=TX`), nothing is stored. Map and table view, legend, compact links. |
| `/licensing/:discipline` | `LicensingDisciplinePage.tsx` | The compact(s) for the credential and each member state. Only `Issuing` is a route; `Enacted`/`Implementing` are listed as "coming". |
| `/licensing/:discipline/:state` | `LicensingStatePage.tsx` | Board, fee, typical time, temporary-license / jurisprudence / fingerprint flags, compact routes into the state, link to `/{discipline}-jobs/{state}`, page meta and JSON-LD from API data. A missing field is omitted, never shown as zero. |

`:discipline` is the discipline slug (`nurse-practitioner`); `lookups.disciplineBySlug` also accepts the
code. These are explicit routes declared above the `:slug` catch-alls in `App.tsx`, and `licensing`
is in `RESERVED_SEGMENTS` in `lib/seo.ts` (see below for the backend gap). Builders: `licensingPath`,
`licensingDisciplinePath`, `licensingStatePath`, `addLicensePath` in `lib/seo.ts`.

Modules:

- `lib/licensing.ts` — pure helpers and the one place the wording lives: `describePath`,
  `jobPathText`, `pathTone`, `pathMapClass`, `pathGlyph`, the legend text, `formatFee` /
  `formatTypicalDays` (null for missing or non-positive, never "$0"), `formatAsOf`, `requirementJsonLd`.
  Wording comes from the path *kind*: only `AlreadyLicensed` and `CoveredByMultistate` are green and
  say "licensed" / "valid here"; a privilege is "a privilege, not a license"; an expedited route is "a
  faster application ... not licensed there until it is issued". Covered by `licensing.test.ts`.
- `lib/tileGrid.ts` — the US tile-grid layout (51 cells; anything else, e.g. territories, wraps below).
- `lib/queries.ts` — data hooks (`useLicensePlan`, `useLicensingCompacts`, `useLicensingRequirement`,
  `useMyLicensePlan`) over a small `useAsync`. This is the `lib/queries.ts` the Tooling section refers
  to; it is hand-rolled, not TanStack Query, and is the one file to swap when that arrives.
- `lib/api.ts` — the license-planner types are **hand-written** (section "license planner") until
  `api-schema.d.ts` is regenerated; then alias them to `Schemas[...]` and delete the hand copies.
- `components/LicensingParts.tsx` — `LicenseTileMap`, `LicenseResultsTable` (the accessible alternative),
  `LicenseLegend`, `AsOfSources`, `LicensingDisclaimer`, `JsonLd`, `JobLicensePath`.
- `components/WhereCanIWork.tsx` — the signed-in panel on `/clinician/credentials`, from
  `GET licensing/mine`, each compact route with an "Add this license" link.
- `components/StatusPills.tsx` — `LicensePathBadge`, `CompactMemberStatusBadge` (chips, tones from `lib/licensing.ts`).

**The map is a tile grid in SVG, not MapLibre.** `maplibre-gl` is not a dependency of this project, no
us-states GeoJSON is in the repo, and the NpiData shortage map (`C:\code\npi`) is not part of this
checkout, so a geographic map would have added a library and a data file for a decision that can be
revisited. Equal tiles are also easier to see and hit (Rhode Island is as big as Texas). Colour is
never the only signal: each tile carries a one-letter mark (checkmark, M, P, E, A, dash) and a `<title>`,
tiles are links, and the table view lists the same rows. Colours are the `.lp-*` classes in `index.css`,
tokens only. Swapping in MapLibre later changes `LicenseTileMap` and `pathMapClass` only.

Signed-in touches:

- `JobDetailPage` renders `<JobLicensePath job={job} />` in the apply card. It reads
  `job.licensePathForCaller` (null signed out or for a non-clinician, so nothing renders) and, for
  expedited and privilege paths, the state's requirement row for the compact code and typical days.
- `/clinician/credentials` opens the existing add-license form when the URL carries
  `?addLicense=<state slug>&discipline=<slug>` (the "add this license" links), then clears the query.
- `StatePage` has a "Licensing in {state}" card linking to each featured credential's licensing page.

Not built: the saved plan (`clinician_license_plan`, plan Step 9, last bullet) has no API yet; and the
facility applicant list's `licensePathForJob` chip and `compactEligible` filter (plan Step 6/LP-D8)
have only the query-string field (`ApplicationQuery.compactEligible`) so far, no UI.

Reserved segments: the backend has no equivalent of `RESERVED_SEGMENTS`. `SeoSlug` (Infrastructure) only
builds slugs and the taxonomy seeder does not check them against route prefixes; the `-jobs` suffix is
what keeps a specialty slug from colliding in practice (`/licensing-jobs`, never `/licensing`).

## Rate Benchmarks (`/pay`)

What a job pays for a credential, specialty and state, from the postings on this site. The design is
this section is the website half, built in LocumTenens first and
copied to the sister sites. **The numbers are server aggregates** (`pay/benchmark`, `pay/trend`, daily
snapshots), not a sample fetched into the browser: the old `PayPage` that pulled 100 jobs and averaged
them client-side is gone.

Routes (all explicit, above the `:slug` catch-alls; `pay` is in `RESERVED_SEGMENTS`):

| URL | Page |
|---|---|
| `/pay` | the picker and the whole board's range |
| `/pay/{specialty or credential}` | one specialty's or credential's range, trend, honest-limits text |
| `/pay/{specialty or credential}/{state}` | the same in a state, plus the neighbouring states of the same region |
| `/pay/calculator` | the weekly pay calculator (`PayCalculatorPage`, also in `PayPage.tsx`) |

`pay/:segment` resolves a **specialty first, then a credential**; the taxonomy has no slug that is both.
The unit rides in `?unit=Hour|Day|Week|Year` (a view is a link); left out, the API picks the unit with
the most postings. Unknown specialty, credential or state renders `NotFoundPage`; the API is not called
until the taxonomy has loaded.

Where things live:
- `lib/seo.ts` — `payPath`, `payTopicPath`, `payStatePath`, `payCalculatorPath`, `payMeta`,
  `payCalculatorMeta`, `payJsonLd`, `applyJsonLd`. The JSON-LD is a schema.org `Occupation` with
  `estimatedSalary`, built only from API figures; a market with no data emits none.
- `lib/queries.ts` — `usePayBenchmark`, `usePayTrend`, `useStateBenchmarks`, `usePayCalculation`,
  `usePerDiem` (a 404 is `notAvailable`, not an error), `useRateCheck`, `useUnderpricedJobs`, `useDebounced`.
- `lib/pay.ts` — pure and unit-tested: range/money formatting, the fallback sentence, band wording,
  calculator validation (mirrors the API limits) and request building, `calculatorFromJob`.
- `components/PayParts.tsx` — `BenchmarkCard`, `TrendBand` (median line over the 25th–75th band, with a
  table twin), `PayCalculator`, `JobRateCheck`/`RateCheckResult`, `UnderpricedList`, `PayLimits`, `PayDemoNote`.
- Embedded: the calculator in a collapsed `<details>` on the job page (pre-filled from the posting: hourly
  stays hourly, weekly stays weekly, annual becomes weekly ÷ 52, daily is left blank because the posting
  does not say how many days); the live rate check under "Compensation" in the facility job editor; the
  underpriced-jobs list at the foot of the facility analytics page (independent of the date window).

Rules the UI keeps, because the feature is only honest if they hold:
- A figure is **advertised** pay. `PayLimits` says so on every page that shows one, along with: typical
  range = 25th–75th percentile, "not enough data" instead of a number, one unit at a time, gross not net,
  and the per diem is a reference.
- A missing number is a dash or the "not enough data" card, **never a zero**, and a failed request shows
  the error, never a number. When the API widened to a bigger market (`level` is not `Requested`) the card
  says which one.
- **The per diem is never an input.** The calculator always sends `useGsaReference: false` and fetches
  `pay/per-diem` on its own, so a place with no federal rate (Alaska, Hawaii, the territories: `isNonConus`)
  cannot fail the calculation. The UI says there is no reference for those; it does not ask.
- The facility check compares **pay to advertised pay**, not a bill rate (D6); the panel says so.
- Calculator inputs are validated in the browser first (`calculatorIssue`), debounced 450 ms, and nothing
  is stored.

Demo data: there is **no API flag** for "mock data is loaded", so `PayDemoNote` follows `MockDataNote`'s
rule — shown in `import.meta.env.DEV` and in any build made with `VITE_DEMO_DATA=true`. The deployed demo
must set that variable at build time; a production build pointed at real postings leaves it off. The
seeded trend history is invented (the API's seeder says so), which is why the note says so.

Tests: `lib/pay.test.ts` (range and calculator formatting, validation, request building, pre-fill, bands),
additions to `lib/seo.test.ts` (URLs, meta, JSON-LD), `e2e/tests/pay.spec.ts` (public pages, calculator
arithmetic, the job-page calculator, the facility rate check and underpriced list; data-dependent tests
skip when the API has no pay endpoints). The routes are in `smoke/routes.mjs` and `e2e/routes.ts`.
`e2e/tests/pay.spec.ts` has **not been run against a live API** (the page was exercised against a
route-mocked API in a headless browser).

## Market data (`/market`)

Public page, phase 1 of the removed market-data plan: real public figures by state, with the demo caveat kept where the
board's own seeded postings appear. `pages/MarketPage.tsx`; the URL carries the view
(`/market?profession=nurse-practitioners&year=2038`, `marketPath()` in `seo.ts`; `market` is in `RESERVED_SEGMENTS`).

- **Panels.** Four state maps (`MetricPanel`, one per `MarketMetric`: HRSA projected adequacy, BEA price parity, CMS PBJ
  nursing-home agency share, CMS cost-report hospital contract labor), the Indeed Hiring Lab postings trend (V7,
  `IndexLines`) and the shortage-against-pay scatter (V9, `StateScatter`). Reads: `fetchMarketSources`,
  `fetchMarketProfessions`, `fetchStateMetric`, `fetchPostingsIndex`, `fetchShortagePay` (`useMarket*` in `queries.ts`).
- **Components.** `SourceNote` (publisher, as-of, licence, link, printed as the API gives them; Indeed shows
  "CC BY 4.0, credit Indeed Hiring Lab") goes under **every** public-data panel; `MarketDemoNote` is the demo caveat for
  anything derived from seeded postings (the dot sizes, always called "demo postings"), gated by `showsDemoNote()`.
  `StateTileMap` is the generalised tile map (value on the tile, bins from `lib/market.ts` `binsFor`, a dashed empty
  tile for a state with no value) with `MapLegend` and `StateValueTable`. `LicenseTileMap` still draws its own.
- **Rules that hold here** (they are `Charts.tsx`'s rules): colour only from tokens (`--map-seq-1..5`, `--map-div-1..6`,
  `--chart-1..5`) declared for both themes; text is `currentColor`; every value readable without hover; a table twin under
  every chart and map. A missing value is `—` (`NOT_PUBLISHED`), never zero. The ramps are contrast-checked: every step is
  at least 4.5:1 against its ink in both themes.
- **Pure helpers** (`lib/market.ts`, tested in `market.test.ts`): formatting, fixed-break bins, headings, `parseYear`,
  `dotRadius`, `niceTicks`, `formatSourceAsOf`, `scatterDomain`, `placeLabels`, shortage bins and badge wording.
  The map and the scatter have independent profession choices (`profession` and `scatter` in the URL); the scatter's
  x-axis is clipped to the 5th-95th percentile with labelled edge markers for states outside it.
- **`deploy.bat` builds with `VITE_DEMO_DATA=true`**, so the demo notes show on the deployed site (they did not before).
- No named hospital or nursing home appears on this page; the data is state aggregates by design.
- **Phase 2 (counties).** `/market/:stateSlug` (`MarketStatePage`; each state tile on `/market` links to it) and the same
  `CountyMap` on `/locations/:stateSlug`. `CountyMap` has primary care, mental health and dental tabs, a legend
  (`SHORTAGE_BINS`, scores 0-26), a table of the highest-scoring counties and a `SourceNote`. Shapes are
  `public/market/counties/{ABBR}.json` (`{viewBox, counties: {fips: svgPath}}`, built by `tools/market-data/build.py` from the
  Census 1:5m cartographic file in Albers USA with AK/HI insets), fetched lazily, no map library; the 51 files are about 215 KB
  gzipped. `LocationInsightCard` (V8) is on the job page; `ShortageBadge` is on job rows and the job page, worded
  "In a primary care shortage area (HRSA score N)", with `ShortageHelp` for the bonus/NHSC caveats. The "Shortage area"
  search filter is `shortage=1` in the URL (`shortageOnly` in `jobSearch.ts`, `shortageArea` to the API). `MarketSources`
  ("About the data") lists every source, including the GeoNames CC BY 4.0 credit.
- Screenshots: `documentation/_capture/capture-market.mjs` writes `market/{market,market-state,job-location,search-shortage}-{light,dark}.png`.

### Phase 3: shortage split, projection, pay context

- **Badge wording** (`lib/market.ts`): `shortageBadgeText(score, coverage)`; the map shades geographic score only and hatches population/facility-only counties
  (`mk-hatch` pattern, legend entry); the location card shows a separate "Population-group or facility designation" line.
- **`ProjectionChart.tsx`** (V3): `ProjectionView` (chart, headline "short N FTEs (X%) in 2038" or "surplus of ...", caveat, SourceNote),
  `ProjectionPanel` (state series, falling back to the national one with a sentence), `ProjectionExplorer` (profession picker on `/market/{state}`).
  `/pay/{specialty}/{state}` shows the panel for the specialty's HRSA profession (`professionKey` of the pay context).
- **`PayContextBar.tsx`** (V4): `PayContextBars` (SVG, one hourly axis: BLS band solid and "real", advertised band dashed and "demo", the posting's own pay
  as a diamond on the job page), `PayContextPanel` (rule text, "worth here" from price parity, the demo-factor sentence on `/pay` state pages, table twin,
  `MarketDemoNote`, SourceNote), `PayContextBar` (fetches). Hourly arithmetic and wording live in `lib/payContext.ts` (unit-tested; keep `HOURS_PER_UNIT`
  equal to the API's `HoursPer`).
- **Calculator**: `PayCalculator` takes `referenceId`; it shows the state's price parity and, for a posting with a known county, the county's median gross
  rent labelled as the all-renter median, not furnished short-term housing.

## The profile-completeness meter

`src/components/ProfileCompleteness.tsx` renders the percentage *and* the ranked list
of gaps, and it never ships one without the other: a bare number tells a clinician
off without telling them anything, and the only actionable part of the API's answer
is the list. Every gap is a link to the page that fixes it.

**The label-to-route map lives in that component and is the one piece of coupling to
know about.** `ProfileCompleteness.Checks` in
`Nullref.LocumTenens.DataStorage.Services.Core/Features/Clinician/Utilities` is the
source of the twelve labels; a renamed check falls through to `/clinician/account`
rather than breaking, which is the right failure because most of them live there.
Two do not — a verified license and a completed reference are on
`/clinician/credentials`, and the resume is on `/clinician/resume`.

## Interviews and offers

Two sides, two shapes, deliberately not one model with fields blanked out. The
facility's `Interview`/`Offer` carry the private facility note and the stored status;
the clinician's `ClinicianInterview`/`ClinicianOffer` carry neither.

- **Clinician:** `/clinician/interviews` picks one of the proposed times (radio
  buttons — there are never more than five, and a closed dropdown hides the whole
  decision) or declines with a note. `/clinician/offers` accepts or declines. Both
  also surface on the dashboard under "Waiting on you", because an offer with an
  expiry date that a clinician only finds by navigating to a tab is an offer that
  expires. Expiry is stated in days remaining, not as a date the reader has to
  subtract today from.
- **Facility:** `src/pages/facility/ApplicationScheduling.tsx` puts both on the
  application detail page, which is where a recruiter is when they decide to do
  them. `onChanged` reloads the application, because proposing times moves it to
  Interviewing and extending an offer moves it to Offer — the stage control in the
  sidebar would otherwise keep showing the stage the page loaded with.

**Dates on the wire.** The API's `LocalDateTime` fields want a full
`yyyy-MM-ddTHH:mm:ss`, so `atMidnight()` and `withSeconds()` pad what a `date` and a
`datetime-local` input produce. The value is sent **as typed, with no zone
conversion** — a `LocalDateTime` has no zone and a recruiter proposing "Tuesday at
9" means nine o'clock where the interview happens. The known consequence: the API's
"not in the past" check is made against UTC, so a slot within a few hours of now can
be refused in a western timezone. That is the API's rule; do not work around it by
shifting the number the recruiter typed.

## Job lifecycle and templates

`/facility/jobs` leads with status because that is the question being asked when the
page is opened. Per-row moves, multi-select, and a bulk status change whose result
says how many actually changed — the API skips what it cannot move, and a bulk action
that silently skips rows is one nobody trusts twice. Selection is cleared by paging
and by reloading; a bulk action that reaches rows the recruiter can no longer see is
worse than one that does less.

**`MOVES` in `JobsPage.tsx` is a convenience, not the state machine.** The API's
`SetStatus` decides what is legal; the map only decides which buttons are worth
offering. If they disagree, the API is right.

**The postings list filters through a REFINE sidebar, not a text box.** A plain
keyword input didn't scale past a couple thousand rows, so `JobsPage.tsx` now
carries a left-hand sidebar built the same way `FilterPanel` (`components/Results.tsx`)
builds the public search's — same `.filters`/`.filter-group`/`.filters-toggle` CSS,
same mobile drawer-behind-a-button pattern — but it is its own component against
`fetchMyJobs` (`/jobs/mine`), not a reuse of `FilterPanel` itself: the facility list
needs `statusFilter`, which the public search hard-codes to `Published` and never
exposes, and has no radius/telehealth angle to offer. Filter state lives in the URL
(`?discipline=`, `?specialty=`, `?state=`, `?region=`, `?type=` repeated, `?unit=`
+ `?payMin=`/`?payMax=`, `?durMin=`/`?durMax=`, `?startFrom=`/`?startTo=`) the same
way the rest of this page's paging and status filter already did.

`Setting` and `Shift` are **not** filters here, on purpose — they are free text on
`Job`, mapped only for create/update/read in `JobService.cs`, and `JobListQueryModel`
has no `SettingFilter`/`ShiftFilter` to bind. A sidebar section for either would need
that added server-side first; don't fake one with a client-side `.filter()` over the
current page, which would only filter the 25 rows already fetched.

`JobQuery.startDateFrom`/`startDateTo` (`lib/api.ts`) are new — the API's
`JobListQueryModel.StartDateFrom`/`StartDateTo` existed already but the front end had
never sent them until the sidebar's "Start date" range needed to.

`jobTypes` from `useLookups()` only ever has the three real seed values (Locum
Tenens, Permanent, Locum or Permanent — `MockData/TaxonomyData.cs`) — it is an
engagement-duration axis, not a shift-work category list. A design reference that
shows five job-type checkboxes (Travel Contract, PRN/Per Diem, Interim Leadership,
...) is describing a different site's taxonomy; don't invent matching lookup rows
here to make the checkbox list look fuller.

**The postings list is cards, not a `<table>`.** The old table forced every
fact — a title, a job ID, a pay range — into a column sized for the longest
value on the page, which is what made rows misalign the moment one ran long.
`JobsPage.tsx` now renders `.posting-card`s inside the same `.job-list` shell
`JobRow` (`components/JobRow.tsx`) uses for the public search — bordered list,
hairline-separated rows, one `.job-row-title` per card — with the facility-only
bits (the row checkbox, `JobStatusBadge`, applicant/view counts, the lifecycle
buttons) layered on around that shared shell rather than duplicating it. `hot`/
`featured` render as the same "Urgent"/"Featured" `Chip`s `JobRow` already uses
for them — that is this repo's existing vocabulary for those two flags; don't
relabel them to match a design reference's own copy (e.g. "URGENT"/"EXCLUSIVE").
`JobRow` itself is unchanged — it is still the right component for a clinician
looking at postings, and `.posting-card` exists because a recruiter's own list
needs the checkbox, the counts and the lifecycle buttons layered on top of it.

The job form (`JobEditPage.tsx`) now carries the ZIP, open positions, and two submit
buttons on create: "Save as draft" and "Publish now". Both are real `type="submit"`
buttons so the browser still enforces every `required` field, and which one was
pressed is held in a **ref**, not state — the click handler runs before the submit
event and a ref reads back immediately where a `useState` setter in the same tick
does not. On an edit there is one button: moving a live posting between statuses
belongs on the postings list with the rest of the lifecycle, not hidden inside a
save.

It also reads through `fetchMyJob` (`/jobs/mine/{id}`) rather than the public
`fetchJob`. A draft that has never been published 404s on the public route, and that
is exactly the posting being edited.

`?template=` on `/facility/jobs/new` prefills from a template and posts through
`POST /job-template/{id}/create-job`, so the template's use count stays honest.
Nothing links the posting back to the template afterwards — editing the template next
month does not rewrite a job published from it last month, and that is the feature.

## Team seats

`src/pages/facility/TeamSeats.tsx`, rendered inside `/facility/account`. A recruiter
thinks of "our account" as one thing, and a team screen nobody navigates to is a team
screen where the leaver keeps their login.

Every role can read the list; only an Admin can change it. **The UI hides what a
non-Admin cannot do, but the API refusing it is the rule** — `FacilityUserService`
checks the caller's own seat on every write and answers 403 regardless of what this
page rendered. The token carries only the coarse `facility` role, so there is nothing
to hide behind. The last active Admin cannot be demoted or removed and an Admin
cannot remove themselves; both are enforced server-side and the buttons simply do not
exist rather than producing a 403.

Removing a seat deactivates it. The row stays, so everything that person created
stays attributed to a name.

## The Admin area (site admins only)

`src/pages/admin/` — `AdminLayout.tsx`, `nav.ts`, `AdminHirehubTab.tsx` (plus `hirehubView.ts`, the
wording and timing it renders, split out so it can be unit-tested). Routes: `/admin` redirects to
`/admin/hirehub`; the layout route sits behind `Protected user="facility"` in `App.tsx`. HireHub is the
only tab so far (`ADMIN_TABS`); it is ported from the therapy board site, which also has Team and
Specialties tabs that this site does not have. Seat management stays where it was, in
`TeamSeats.tsx` on `/facility/account`.

**The gate.** A seat is a site admin when its `FacilityUserModel.isSiteAdmin` is true. **The API is
the real gate**: every `admin/*` route answers 403 to anyone else, decided in the service from the
caller's own seat (the token carries only the coarse `facility` role). The UI guard is a courtesy —
`canAccessAdmin()` in `lib/api.ts` decides whether the Admin links are offered (avatar menu, a button on
the facility dashboard) and whether `AdminLayout` shows the page or a "ask a site administrator"
notice. The flag is read once, from the profile, at facility sign-in and kept on the session
(`Session.isSiteAdmin`), so a seat promoted or demoted mid-session sees the change after signing in
again; a session stored before the flag existed reads as "not an admin" until then. If you add a way
to refresh the profile elsewhere, update the session there too.

**403 does not sign you out on an admin route.** `readFailure` normally treats 401/403/423 on an
authenticated request as a dead token. For paths under `/admin/` a 403 is an ordinary refusal (not a
site admin, or the flag was revoked), so only 401 and 423 end the session there
(`api.admin.test.ts`).

**HireHub tab.** The API token is write-only: no response carries it back, only `hasToken`,
`tokenSource`, `tokenHint` (last four characters) and `canSync`. With a token saved the box is locked
until "Change token"; "Remove token" is offered only for a stored token (not one from server
configuration). Sync is `POST admin/hirehub/sync` and only queues a run (202); a worker on the API does
the sending, so the tab polls `GET admin/hirehub/sync` every 2.5s while the newest run is queued or
running. `DELETE admin/hirehub/connection/token` and `PUT admin/hirehub/connection` answer with the
connection model; a failed `POST .../connection/test` is a 200 with `succeeded: false`. Data loading
uses this project's own pattern (`useEffect` + `useState`, with a small local `useAction` hook for the
buttons), not react-query as on the therapy board. The stage the API still calls `candidates` is
labeled "Clinicians".

**Types and `openapi.json`.** `src/lib/api-schema.d.ts` was **hand-edited** for this feature (the
four `/api/v1/admin/hirehub/*` paths, the `AdminHirehub*`, `ExecuteHirehubSyncModel`,
`UpdateHirehubConnectionModel`, `HirehubSyncStatusConstants` and `HirehubTokenSourceConstants` schemas, and
`isSiteAdmin` on `FacilityUserModel`), in the generator's style, because the backend change was
landing at the same time. **`openapi.json` was not regenerated**, so `npm run check:api` will fail
until the API exposes these endpoints and someone runs `npm run generate:api` (or `generate:api:live`)
and commits both files; that overwrites the hand edit with the real thing.

**Tests.** There is no DOM test environment here (no jsdom or Testing Library), so the Admin tests are
`api.admin.test.ts` (the 403 rule, request shapes, `canAccessAdmin`, `isHirehubSyncActive`),
`hirehubView.test.ts` (the sentences and the elapsed-time arithmetic), and two server-rendered checks,
`AdminLayout.test.tsx` (guard) and `AdminHirehubTab.test.tsx` (first paint). The click-through flows —
change/remove token, the sync confirmation — are not covered; adding jsdom and Testing Library would
allow porting the therapy board's `AdminHirehubTab.test.tsx`. `smoke/` and `e2e/` were not extended:
neither seeds a site admin.

## The analytics page and the charts

`/facility/analytics` is one request, one window, one filter row. Every panel reads
the same response, so nothing on the page can disagree with anything else on it, and
the filters sit **above** all of them rather than inside each card. The window lives
in the query string, so a report is a link somebody can send.

`src/components/Charts.tsx` holds four shapes — `BarList`, `FunnelBars`, `ShareBar`,
`TrendChart` — plus `RateMeter` and `ChartFrame`. All inline SVG. No chart library,
for the same reason there is no component library.

Rules that are not style preferences:

- **Color comes from CSS custom properties, never a literal.** `--chart-1…5` and
  `--chart-ord-1…5` are declared per theme at the end of `index.css`. The dark steps
  are a *selected* set validated against the dark surface, not a lightened flip of
  the light ones, and **the slot order is the colorblind-safety mechanism** —
  adjacent pairs were checked for separation under protanopia, deuteranopia and
  tritanopia. Reordering them or generating a sixth is not cosmetic. A ninth series
  folds into "Other" or facets; it never gets a generated hue.
- **Text is never the data color.** Labels, values and axis ticks are
  `currentColor`; identity comes from the colored mark beside the text. A light
  categorical hue is illegible as text on a light surface.
- **One axis, never two.** Applications and hires are two small multiples rather than
  two lines on one plot: hires are an order of magnitude smaller, so on a shared
  scale they flatline, and a second y-axis invents a correlation nobody measured.
- **Nominal categories get one hue.** States, specialties and postings have no
  natural order, so shading each bar by its own length would spend the only free
  channel restating the length. The funnel is the exception and uses the ordinal
  ramp, because its stages genuinely are ordered.
- **Every value is readable without hovering.** Bars carry their number at the tip;
  the trend charts carry a `<details>` table. A tooltip may add detail; nothing is
  reachable only through one.
- Marks are thin, gridlines are solid hairlines one step off the surface, and marks
  are separated by a 2px gap in the surface color rather than by a stroke.
- Exactly one hero figure per view, in the same sans as everything else, with the
  font's proportional figures — `tabular-nums` makes a large standalone number look
  loose.

## Radius search

The search page's location box takes a city, a "city, state" pair or a ZIP, with a
radius beside it. It is not a text match on the posting's city column: the API
geocodes what was typed and turns it into a real mile radius, which is why a ZIP
works at all.

It lives in `src/lib/jobSearch.ts` with every other filter — `city`, `radiusMiles`,
`latitude`, `longitude` on `Filters`, `radius`/`lat`/`lng` in the query string — so
the search page, the SEO landing pages and the state hubs all get it from one place.

Three rules the API enforces and `toApiQuery` respects, so nobody has to read the
422: latitude and longitude travel **as a pair**; a radius needs an origin
(coordinates or a geocodable `city`); and typing a new place clears any coordinates
the URL arrived with, because they describe the old one and the API would measure
from them and ignore what was typed.

**The distance on a result row only appears when the URL itself carried `lat`/`lng`.**
A city search is geocoded inside the API and the resolved origin is never sent back,
so for a typed place there is nothing honest to measure from — `searchOrigin()` in
`Results.tsx` is where that decision lives, and no caller should invent an origin of
its own. `JobListModel` carries the posting's own `latitude`/`longitude`, and
`src/lib/geo.ts` uses the same earth radius the API does so a posting on the edge of
a 50-mile search never reads as 50.3 miles away.

`JobRow` was deliberately not touched: the distance is rendered as a sibling inside a
`.job-hit` wrapper, and only when there is a distance, so an ordinary search renders
exactly the markup it always has. **When `JobRow` is next edited, move the distance
inside it and drop `.job-hit`.**

## Forgot and reset password

`/clinician/forgot-password`, `/clinician/reset-password` and the two `/facility/…`
equivalents, all from `src/pages/PasswordPages.tsx` — one pair of components taking
the account type as a prop, because the API behind them is one service.
`PasswordService` looks the address up in both login-able tables and reads the
account off the token when it is redeemed.

They are **siblings of the gated areas, not children**: somebody who cannot sign in
cannot get past `Protected`.

The request form always answers the same way whether or not the address is on file,
because the endpoint does — an endpoint that distinguishes the two is a way to find
out who has an account here.

`?email=` and `?token=` are prefilled from the link and stay editable: a mail client
that wraps a long URL truncates the token, and a form that cannot be corrected leaves
the reader with nothing to do about it. `?invitation=1` sends the same values to
`POST /facility-user/invitation/accept` instead, which additionally activates the
seat.

**Each page calls its own account type's routes.** `passwordBase(userType)` in `api.ts` picks
`/clinician/password/*` or `/facility-user/password/*`; both pairs exist on the API and reach the
same account-agnostic `IPasswordService`.

## The SEO routes are the product

The site being replaced has category pages that go nowhere: `/neurology-careers` shows no jobs,
and its "search jobs" button drops you on a generic search screen. Here, **the URL is the
filter**.

`SeoResultsPage` serves all four landing shapes — `/{specialty}-jobs`,
`/{specialty}-jobs/{state}`, `/{discipline}-jobs`, `/{discipline}-jobs/{state}` — and runs its
search immediately. The filter the URL locks is **removed from the sidebar** rather than shown as
a removable chip, because clearing it would strand the visitor on a page whose heading no longer
describes what they are looking at.

`useJobSearch(locked?)` is how: `locked` carries the page's own filter without writing it to the
query string, so the URL stays clean and the remaining filters still round-trip through it.

**Route order in `App.tsx`.** React Router v6 ranks static segments above dynamic ones, so `/jobs`
and `/about` beat `/:slug` without manual ordering. The three catch-all shapes still have to stay
last, below every static prefix:

```
/:slug/:disciplineSlug/:stateSlug/:jobSegment   → the job detail page
/:slug/:stateSlug                               → a landing page narrowed to a state
/:slug                                          → a landing page
```

The four-segment job URL matches locumtenens.cc's own, so inbound and indexed links survive.
Only the reference id loads the job — a stale specialty or state segment still resolves.

**`src/lib/seo.ts` builds every URL.** Nothing else constructs a path. The slugs it uses come
from the API, which got them from the seeder, which got them from `SeoSlug` — see
`src/AGENTS.md`.

## The design system

`src/index.css`. Its header comment records what was taken from the live site and what was
deliberately not, and that second list is the brief:

- Type tops out at **30px**. No hero text. (One deliberate exception: the analytics page's single
  hero figure, `.hero-figure`, is 48px.)
- **No full-bleed photography**, and real images used sparingly. The original's huge images and
  huge spacing are the specific thing being fixed.
- Section padding is **40–56px**, not 120.
- **One** radius, **one** border, **two** shadows.

The palette, icon colors and button colors are lifted from the live site's `--cds-*` custom
properties, so it reads as the same brand.

**Dark mode** is a `data-theme` attribute on the root with a full token block per theme. Never
give a color its only definition inside the dark block — the light theme is the default and a
token missing from it is invisible until someone flips the switch.

Use the tokens. A hard-coded hex in a component is a color that will not follow the theme.

## Company and footer content pages

This is a mock site. Every person, company, award, statistic and article on it is made up; keep it
that way and name no real staffing company or its people. Portraits, partner logos, award badges and
solution icons under `public/images/` are SVGs drawn for this repo; do not add photographs of real
people under invented names.

- `pages/AgencyPages.tsx`: `/locum-agency` and `/:team`, driven by one `TEAMS` array. A `Team` with a
  `person` renders a named (fictional) recruiter.
- `pages/SolutionSuitePages.tsx`: `/facilities/solution-suite` and `/:slug`. Every slug is registered
  so no footer link 404s.
- `pages/CompanyPages.tsx`: `/about-us/senior-leadership`, `/about-us/partner-companies`,
  `/about-us/awards-recognition`.
- `pages/ClinicianResourcePages.tsx`: `/online-experience`, `/career-center`,
  `/advanced-practitioners`, `/residents`. Links stay inside the app.

Contact details are placeholders that reach nobody: phone 800.555.1212, addresses at
`@locumtenens.example`. There are no social links.

## Conventions

- **Every page has exactly one `<h1>`.** It is the accessibility requirement, and `npm run smoke`
  keys off it as the cheapest proof a page rendered its own content rather than a shell, an error
  boundary or a redirect. Pages behind a login included.
- **Nav menus, the home page lists and the footer filter to `count > 0`.** A dead
  "Certified Nurse-Midwife 0" link in a dropdown is worse than an absent one. The directory pages
  are the exception: they list the whole taxonomy and say "none open right now" rather than
  showing a bare zero.
- Optimistic UI where the alternative feels broken. Moving a card on the applicant board updates
  local state before the request returns, and reloads from the server if it fails — a board that
  waits on a round trip feels broken even when the request succeeds.
- Formatting lives in `src/lib/format.ts`, not in components. Note `formatDuration` returns
  `null` for a permanent posting and `durationLabel` falls back to the job type: a caller that
  already shows the type beside it wants the first, or the row reads "Permanent · Permanent".
- `MockDataNote` — the demo credentials — is gated behind `import.meta.env.DEV`.
- **No `localStorage` beyond the session and the theme.** Those two keys are
  `locumtenens.session` and `locumtenens.theme`.
- **List pages take their filters from the query string, not just local state.**
  `FacilityApplicationsPage` reads `archived=1` and, as of the facility dashboard's clickable
  stat cards, `unread=1` the same way — `searchParams.get(...)` in, `isUnread`/`isArchived`
  passed to the fetch call. A page's own filter UI and a link from elsewhere (a dashboard stat,
  an email, a bookmark) both land on the same URL shape. Not every dashboard stat has a real
  filtered destination to link to — the facility dashboard's "Last 7 days" card stays a plain
  `div` because there is no date-range filter anywhere in the app for it to point at. Only give a
  `Stat` a `to` when a real destination page/query already exists; don't wire a link to nowhere
  just so every card in the row matches.
- **The job-search toolbar (`ResultsView` in `components/Results.tsx`) is one shared row**: job
  count, the "Show N" page-size control, sort, and — passed in via the `saveSearch` prop —
  `SaveSearchButton`. `SearchPage`, `SeoResultsPage` and `StatePage` all render it through that
  prop rather than placing `SaveSearchButton` next to `ResultsView` themselves; keeping it a prop
  is what keeps all three in one row instead of drifting back into a separate row per page. The
  page-size control (`.results-pagesize`) is hidden below 400px — the narrowest phones — to keep
  the row from wrapping; the "Sort" label was dropped everywhere since the dropdown is
  self-explanatory, and `SaveSearchButton`'s default (closed) label is "Save", not "Save this
  search", to fit that row at phone widths.

## smoke/

**`routes.mjs`** (`npm run smoke`) loads every route in Chromium and asserts each renders with
exactly one `<h1>`, no page errors, and — for gated routes — that it did not bounce to a login
page. It starts Vite itself unless it is already up (the API must already be running), and resolves the routes
that need a real id from the API rather than hard-coding one.

Two traps it has already fallen into, both of which made it pass while checking nothing:
`waitForURL(/\/clinician(\/|$)/)` matches `/clinician/login`, so the sign-in returned instantly;
and a gated route that redirects to its login page still returns 200 with one `<h1>`. Both are
now explicitly guarded. **If you change the auth flow, re-check that the authenticated half of
the run still fails when it should** — the failure mode here is silence.

It needs Playwright's Chromium (`npx playwright install chromium`).

**`flows.mjs`** (`npm run flows`) is the other half: `routes.mjs` proves every page renders, but
never clicks anything, so it cannot catch a broken "Apply" button, a save that 404s, or a pipeline
move that silently fails. `flows.mjs` drives one coherent story through the real UI in two
separate Playwright `BrowserContext`s (a facility recruiter and a clinician, signed in
independently, open at the same time) — post a job, edit it, a clinician finds it, saves it, sets
up an alert, applies, uploads a CV, the facility sees the applicant, notes and messages them,
moves them to Interviewing, the clinician reads the reply and sees the status change, applies to
and withdraws a second job, and the facility updates its profile and takes the posting down. Every
run uses a fresh `Date.now().toString(36)` run id baked into every title/email/search name it
creates, so it is safely re-runnable against a live server with no reset step. `npm run verify:smoke`
runs both scripts back to back.

It shares `routes.mjs`'s server-bootstrap pattern (`--keep` to leave Vite running between
iterations, `SMOKE_BASE=http://localhost:5684` to point at servers already up,
`PLAYWRIGHT_CHROMIUM_PATH` to pin a specific Chromium binary — useful in a sandbox where
`npx playwright install` cannot reach `cdn.playwright.dev`). Both scripts require the real
`Nullref.LocumTenens.WebsiteApi` to already be running and seeded — they no longer start a mock
API of their own.

Traps worth knowing before touching it:

- **The site's `<Field>` component breaks `getByLabel()`.** It wraps the label text, the control,
  *and* the hint text in one `<label>`, so the browser's computed accessible name for a `<select>`
  is the label plus the hint plus every rendered `<option>` — "Credential required"'s hint text
  ("A specialty and a credential are separate filters here.") contains the word "specialty", so
  `getByLabel('Specialty')` matches two fields once real options have loaded. `flows.mjs`'s
  `field(page, label)` locates the `.field-label` span's own exact text instead of the label's
  accessible name, then walks to the sibling control — use it (or the same approach) for any new
  `<Field>`-driven form, not `getByLabel()`. "Private note" on the application detail page is the
  one control with no `<label>` wrapper at all (a bare `<h2>` heading) — it is found by
  `getByPlaceholder()` instead.
- **A posting's title link is not its edit link.** `FacilityJobsPage`'s title `<Link>` goes to
  `jobPath(job)` — the public SEO page — not `/facility/jobs/:id`; the pencil icon
  (`title="Edit"`) is the one that opens the edit form.
- **Vite's dev server occasionally serves a client-navigated route before it has actually
  mounted** — a chunk it has to cold-compile, or a dependency-discovery restart — which a plain
  `goto()` + `networkidle` does not catch, since the network really has gone idle and React just
  hasn't rendered yet. `flows.mjs`'s `open()`/`ready()` helpers wait for real page content after
  every navigation and reload once if it does not show up promptly; use them (not a bare
  `page.goto()`) for any new navigation in this file.
- **A sent message shows up twice on the page** — once in the conversation-list preview
  (`.msg-item-preview`) and once in the thread itself (inside `.msg-thread-body`). Scope any
  `getByText()` assertion on message content to `.msg-thread-body`, or it is a strict-mode
  violation.

Route order matters on the real API too — named routes such as `/jobs/mine` must be registered
before any `/jobs/:id` catch-all, or they 404.

## e2e/

`e2e/` is a `@playwright/test` suite, ported from the sister therapy site's own `e2e/` and trimmed/extended
to match this platform — see `e2e/README.md` for what it covers, what didn't carry over from
the therapy board and why (this platform has no draft/publish split on the job form, no custom
"field is required" validation text, no "already signed in" login-page redirect), and what's still
a gap. It is a different thing from `smoke/`: `smoke/routes.mjs` and `smoke/flows.mjs` are
standalone Node scripts that start their own servers and drive Playwright's raw API directly with
zero setup; `e2e/` assumes the real API and Vite's dev server are already running and reports
through Playwright's own test runner, retries and HTML report.

`e2e/scripts/` (added 2026-09-19) has the run-it-repeatedly version of "Running it" below:
`setup-db.sh` (migrate/seed), `start-env.sh` (API + dev server, left running), `run-tests.sh`
(runs the suite against the already-running env and writes a short `.state/e2e-failures.md`
failure summary), `loop.sh` (both in one call), `stop-env.sh`. See `e2e/scripts/README.md`.

A small fix went into the app itself while porting this, documented in `e2e/README.md`'s
"Small fixes made along the way": `AlertsPage.tsx`'s delete button was
icon-only with no accessible name (not reachable by role, and not by a screen reader either).

## Two files that should not exist

Both are artifacts of the tree the last change was made in, and both say so in their
own header. Merge them and delete them:

- ~~**`src/index.additions.css`**~~ **Done.** Its rules were merged into the end of `src/index.css`
  and the file deleted; there is again exactly one stylesheet.
- ~~**`smoke/new-routes.mjs`** lists the routes added in that change for
  `smoke/routes.mjs`, which was likewise not present.~~ **Done 2026-09-19.** Merged into
  `smoke/routes.mjs`'s own route lists (into the authenticated halves for the gated ones) and
  `smoke/new-routes.mjs` deleted. The two facility-only id routes
  (`/facility/templates/:templateId`, `/facility/jobs/new?template=:id`) now resolve a real
  template through `resolveFacilityTemplateRoutes()`, seeding one via `POST /job-template` if the
  seeded facility has none rather than skipping the route silently. **Still untested** — no
  running API to check it against.

## Known gaps

- **Rate Benchmarks.** `e2e/tests/pay.spec.ts` has never run against a live API. The "nearby states" table
  fires one `pay/benchmark` request per same-region state (up to six) because the API has no
  multi-state read; the anonymous `pay-benchmark` rate limit is 60 per minute per IP. The demo-data note
  depends on a build-time flag, not on the API. The not-found page for an unknown `/pay/...` slug keeps
  the previous page's title (`NotFoundPage` sets none).
- No CI. Lint, Prettier, Vitest unit tests and the `npm run verify` gate (typecheck -> lint ->
  test -> build) now exist — see Tooling — as do `npm run verify:smoke` (route smoke + interactive
  flows, see `smoke/` above) and the `e2e/` Playwright suite, but nothing runs any of them
  automatically. Unit coverage is `src/lib` only (format, seo, jobSearch); no component tests. The `e2e/` suite has been run repeatedly against the real, running
  `WebsiteApi` — see `e2e/README.md`'s own "Known gaps" and its flaky-test
  notes for what that turned up (a shared-account/rate-limit interaction under multiple Playwright
  workers, now mitigated by running `workers: 1`; the redirect-to-login flakiness on `/facility/jobs`
  and elsewhere, root-caused and fixed 2026-09-20 — see "Known gaps" below). The the sister platform
  site also has CI behind its `npm run verify`; this should grow that too.
- ~~`src/lib/types.ts` is hand-written.~~ The wire types are now generated from `openapi.json`
  (`api-schema.d.ts`) and `types.ts` only aliases them — see Tooling. Still hand-written: the
  query-string types in `api.ts` (explained there).
- ~~Nothing in the interviews / offers / credentials / templates / seats / analytics
  work has been compiled, type-checked or run.~~ **First real run 2026-09-19**, the full `e2e/`
  suite against a live `WebsiteApi` + dev server. 111 of 147 passed; the rest split into two kinds:
  - **Stale test expectations, fixed in place.** `alerts.spec.ts` expected `SaveSearchButton`'s
    collapsed signed-in state to read "Save this search" — it only ever said "Save"; given the
    Link states either side of it both spell out "…this search…", this was the odd one out, so the
    component gained a matching `.save-search-extra` span rather than the tests being loosened.
    `facility-flows.spec.ts`/`job-lifecycle.spec.ts`/`pipeline.spec.ts` still asserted the pre-port
    single "Publish posting" button (see "Job lifecycle and templates" above for the real
    "Publish now"/"Save as draft" split) — renamed in the tests, and the stale "no draft state to
    test" paragraph in `e2e/README.md`'s "What it covers" was deleted. `clinician-public-profile.spec.ts`
    expected the generic `NotFoundPage` default title on a bad slug; `ClinicianProfilePage.tsx`
    passes its own "That profile is not available" copy instead — test updated to match.
    `facility-team-seats.spec.ts`'s two conditional tests read `Invite someone`'s visibility to
    infer whether the signed-in seat can manage the team **immediately after navigation**, before
    `TeamSeats.tsx`'s own fetch resolves — always read "not visible" and picked the wrong branch.
    Both now wait for the "Team" heading first.
  - **A real bug in the newest pages, fixed.** `InterviewsPage.tsx`, `OffersPage.tsx`,
    `CredentialsPage.tsx`, `TeamSeats.tsx` and `ApplicationScheduling.tsx` (both its interviews and
    offers panels) all gated their loading skeleton on `if (!data) return <skeleton />` with no
    separate `loading` flag — the established pattern elsewhere (`JobsPage.tsx`,
    `TemplatesPage.tsx`, `AnalyticsPage.tsx`) clears a `loading` boolean in both the success *and*
    the catch path; these five only set it on success. A failed fetch left the state `null`
    forever, so the page sat on its skeleton with the error silently swallowed rather than shown.
    Fixed by falling back the relevant state to `[]` in the catch alongside `setError`, so the
    error `Notice` actually renders. (Older pages — `AccountPage.tsx`, `AlertsPage.tsx`,
    `ApplicationsPage.tsx`, `DashboardPage.tsx`, `ResumePage.tsx`, `SavedJobsPage.tsx`,
    `components/Messages.tsx` — share the same `!cancelled && setError(...)`-only shape and likely
    the same gap; out of scope for this pass since none of them surfaced in this run, but worth the
    same fix next time one does.)

  **2026-09-20 — `pages/facility/AccountPage.tsx` was next.** A real run's `smoke.spec.ts`
  (`loads: /facility/account`) hit exactly this: a failed `Promise.all([fetchFacilityUserProfile,
  fetchMyFacility])` (the actual trigger that run was the rate-limiter tuning below, not a code
  bug in this page) left `profile`/`facility` `null` forever, so the page sat on `<SkeletonLines>`
  with no `<h1>` and the error only in `message`, which nothing was rendering yet either. Unlike
  the five pages above, `profile`/`facility` are single objects, not lists, so there's no `[]`
  fallback that lets the real form render — fixed instead with the `JobsPage.tsx`-style separate
  `loading` flag (cleared in both `.then` and `.catch`) and a distinct post-loading
  `!profile || !facility` branch that renders the page's own `<h1>` plus the error `Notice` instead
  of falling through to the real form. The other pages in that parenthetical — `AlertsPage.tsx`,
  `ApplicationsPage.tsx`, `DashboardPage.tsx`, `ResumePage.tsx`, `SavedJobsPage.tsx`,
  `components/Messages.tsx`, and `pages/clinician/AccountPage.tsx` (a different file from the one
  just fixed) — are still open; still worth the same fix next time one of them surfaces.

  Neither of the above explains the run's other four failures — see `e2e/README.md`'s flaky
  redirect-to-login entry, which this run extended to the clinician side too. `smoke/routes.mjs`
  and `e2e/routes.ts` were both brought up to date with this work on 2026-09-19 (see
  `e2e/README.md`'s "What it covers" for the nine new spec files: `password-reset.spec.ts`,
  `clinician-credentials.spec.ts`, `clinician-interviews-offers.spec.ts`,
  `clinician-public-profile.spec.ts`, `facility-templates.spec.ts`, `facility-analytics.spec.ts`,
  `facility-team-seats.spec.ts`, `job-lifecycle.spec.ts`, plus fixes to `facility-flows.spec.ts`'s
  now-stale `<tr>` locators from before `JobsPage.tsx`'s table-to-card-grid rework). Two real app
  gaps surfaced while writing these and are called out in `e2e/README.md`'s "What it covers"
  section rather than worked around silently: neither login page links to its own
  forgot-password page, and the facility application detail page never got the clinician-profile
  link `clinician-public-profile-handover.md` says it did. **Both fixed 2026-10-25** (typecheck and
  lint clean; not exercised in a browser): both login pages now show a "Forgot your password?" link
  in sign-in mode, and `ApplicationDetailPage.tsx` has the external-link icon next to the clinician's
  name. The same pass fixed the skeleton-stuck-on-error shape on the clinician `AccountPage.tsx` (new
  error branch) and `components/Messages.tsx` (shows the error when the conversation list never
  loaded), and stopped `AlertsPage`/`ApplicationsPage`/`SavedJobsPage` rendering a skeleton under a
  load error. `DashboardPage` and `ResumePage` already handled it.

  **Second real run, same day.** Re-ran after the fixes above; a fresh batch of stale-test/real-bug
  pairs, plus the flaky-redirect entry picking up five more occurrences across both sides. Full
  writeup in `e2e/README.md`'s "Second run against a live server (2026-09-19)" — short version:
  `SaveSearchButton`'s post-save text was missing "Search" (component fix, `index.css`'s own
  comment already had the right copy), a job's status *badge* reads "Live" not "Published"
  (`StatusPills.tsx` says why), three more `getByRole`/`getByText` calls needed `exact: true` once
  real per-card action links and a self-referential fixture title were in play, and
  `facility-team-seats.spec.ts`'s invite test needed `fieldControl` scoped to its own form
  (`fieldControl` now takes `Page | Locator`) now that the previous run's race fix let it actually
  reach that step. The remaining few were confirmed-real backend latency (a "Saving…" button still
  disabled ten seconds after being clicked) or shared-demo-account debris (an already-`Withdrawn`
  application from an earlier run sorting where a fresh one was expected), not code bugs.

  **2026-09-20 — the flaky redirect-to-login, root-caused and fixed.** A later 2026-09-19 run
  (20:56) left 6 of 147 failing; `playwright-report`'s `error-context.md` page snapshots (no live
  server needed to read those) turned out to explain all six. Three were the long-tracked flaky
  redirect — `auth.tsx`'s `signIn`/`signOut` wrote to `localStorage` only from a `useEffect` keyed
  on `session`, which runs after React commits; a `page.goto()` right after signing in (every
  login helper in `fixtures.ts` gets one from its very next test step) is a full navigation that
  can land before that effect flushes, so the fresh page reads no stored session and renders the
  login form instead of the target route. Fixed by writing `localStorage` synchronously inside
  `signIn`/`signOut`/`setDisplayName` instead of relying on the effect alone — full writeup in
  `e2e/README.md`'s flaky-redirect entry, now marked resolved. Two more were
  `clinician-credentials.spec.ts`'s own referee tests hitting the demo clinician's real 12-reference
  cap (`ClinicianCredentialService.MaxReferencesPerClinician`) after repeated runs never deleted
  what they added — the add-a-referee dialog stayed open with a swallowed error notice, which reads
  exactly like a UI timeout. Fixed two ways: the tests now remove the referee they add (mirroring
  the license test's own add-then-remove pattern), and `global-setup.ts` purges any leftover
  "Playwright …" references *and* job postings from the demo accounts before every run, so a
  previous run's litter (or a crash mid-test) never blocks the next one. The sixth was
  `job-lifecycle.spec.ts`'s bulk-select count assertion (`getByText('2', { exact: true })`)
  becoming a strict-mode violation once enough accumulated postings paginated `/facility/jobs` and
  a pager button also read "2" — scoped to `.bulk-bar` instead. None of this needed a real server
  running in this session: the failing run's own `test-results/*/error-context.md` files (committed
  nowhere, but left on disk from the 20:56 run) had the page snapshot and exact locator each test
  died on, which was enough to trace every failure back to source.
- The facility side never reads an applicant's credentials.
  `GET /clinician-credential/applicant/{clinicianId}` exists and returns exactly what
  a facility is entitled to see — verified licenses and responded references, with no
  referee contact details — and the application detail page still shows only the
  self-declared `clinicianLicensedStateAbbrs`. The two answer different questions
  ("what does this clinician say they hold" and "what has anyone checked") and the
  page should show both.
- The analytics page reads `decimal` rates straight off the wire. They arrive as JSON
  numbers today; the `Number(...)` calls around them are there in case a future
  serializer sends them as strings, which is the usual way a `decimal` contract
  breaks.
- The site has been run against the real .NET `WebsiteApi` (see above); most of its own gaps
  have been exercised this way, but treat any endpoint the e2e suite doesn't cover as still a gap.
- Google Fonts is unreachable from the sandbox this was built in, so every screenshot taken
  during development rendered in the fallback stack. The font stack itself is untested visually.
- `documentation/_capture/capture.mjs` (the platform-tour screenshot script, run via
  `documentation/_capture/run-capture.bat`) signs in as seeded clinician/facility accounts by
  calling the login API directly and stashing a session into `localStorage`, bypassing the login
  UI. It used to read the response as `result.token`, but `loginClinician`/`loginFacilityUser`
  actually return a `TokenResult` (`accessToken`, `expiresAtUtc`, `role`, `userId` - see
  `src/lib/types.ts`), so `result.token` was always `undefined`. That made every sign-in attempt
  fail silently: `pickAccount`'s scoring probe never got a token to call the API with (so it
  always fell through to the "no account scored" warning), and the later session stash also
  bailed out with nothing stored - the script pressed on regardless and just screenshotted the
  login page for every clinician/facility route. Fixed to read `result.accessToken`; the script
  now also throws immediately if a sign-in doesn't produce a session or if navigating to
  `/clinician` or `/facility` still lands back on the login route, instead of capturing bad
  screenshots quietly. Any other script that talks to the login endpoints directly (rather than
  through `src/lib/api.ts`) needs to match `TokenResult`'s field names, not the `Session` shape
  `auth.tsx` builds from it.

- `e2e/playwright.config.ts`'s global per-test `timeout` (10_000) was shorter than the ~40 inner
  `expect(..., { timeout: 15_000 })` calls throughout the suite. Playwright's per-test timeout is a
  hard ceiling on the whole test function and is not extended by a longer timeout on an inner
  assertion, so those explicit 15s waits — written for real, slower-than-usual writes under a live
  backend — were dead: the test was killed at 10s regardless. `job-lifecycle.spec.ts`'s
  "bulk-moving" test made this unmissable (two sequential `publishJob()` calls, 15s nav-wait each,
  needed up to 30s alone). Raised `timeout` to 45_000. This means several failures previously
  logged in `e2e/README.md` as "confirmed real backend latency" may actually have been this config
  bug rather than the backend — worth a clean re-run before trusting that classification again.
- `src/pages/clinician/ResumePage.tsx` had the same skeleton-stuck-on-error bug already fixed
  elsewhere (see the loading-gate entry above): `load().catch()` only set the error and never fell
  the gating state back to non-null, so a fetch failure left it on the skeleton forever. Fixed the
  same way, falling back to the empty `ParsedResume` shape the API itself returns pre-upload.
- `src/pages/clinician/CredentialsPage.tsx`'s `run()` (every write on that page funnels through it)
  silently no-op'd on `if (!token) return`, so if the token went momentarily falsy mid-session —
  plausibly the same spurious-401-clears-session cause as the flaky login-redirect tracked in
  `e2e/README.md` — the UI looked completely unresponsive: dialog open, button never says "Saving…",
  no error. Changed it to set a visible "session expired" error instead of returning silently.
  Doesn't address the root spurious-401 cause, just stops it from looking like nothing happened.

## Buyer panels (phase 4)
`components/BuyerPanels.tsx` (V5 hospital card, V6 nursing-home card with the state-against-nation trend and the histograms; each with a
table twin and a `SourceNote`; no names), `components/YourMarketPanel.tsx` (V10 on facility analytics), `pages/admin/AdminTargetsTab.tsx`
(named hospital and nursing-home tables merged with the registry list). Wording and arithmetic live in `lib/buyers.ts` (tested). The
demo note on the pay pages is scoped to advertised pay, its trend and posting counts; the wider-market fallback is named in the
"Advertised here" label. Day-to-hour is 9 (`lib/payContext.ts`, same as `PayHours`).
