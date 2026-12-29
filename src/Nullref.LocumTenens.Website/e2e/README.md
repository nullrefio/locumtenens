# End-to-end tests (Playwright)

This is a real-browser test suite — it drives Chromium against a **running instance of the
site** and asserts on what actually renders and what the API actually does. It is a different
thing from `npm run smoke`/`npm run flows` (`smoke/routes.mjs`, `smoke/flows.mjs`), which are
standalone Node scripts that start their own servers and drive Playwright's raw API directly with
hand-rolled pass/fail reporting; this suite assumes a server is already up and reports through
`@playwright/test`'s own runner, retries and HTML report instead. Ported from
the sister therapy site's own `e2e/` (see that project's `e2e/README.md`), trimmed to what this platform
actually has, and extended with LocumTenens-only coverage that project never needed.

## What it covers

- `smoke.spec.ts` — every public route (marketing pages, search, specialty/profession/location
  directories, the facility directory, pay data, news), the clinician and facility route groups
  while signed in, the not-found page for an unresolvable SEO slug, the header/footer, the
  facility-only nav swap, and the dark-mode toggle.
- `licensing.spec.ts` — the License Planner (2026-10): the public tool (map, the table view as the
  accessible alternative, legend wording, "as of" and the not-legal-advice footer), ticking a state
  marks it licensed, a credential's compact page, a credential-in-a-state page with its jobs link,
  `/locations/:state` linking to licensing; signed in as the demo clinician, the caller's path badge on
  a job page for a state the demo clinician has a route into, the "Where can I work?" panel, and the
  "add this license" round trip into the credentials form (it opens the form and leaves with Escape, so it
  adds no rows to the shared demo account). Every test asks `GET /api/v1/licensing/compact` first and
  **skips**, not fails, when the API build has no licensing endpoints or no seed data; the job-badge test
  also skips when the demo clinician has no compact path into any state with an open job. Not yet run
  against a live API.
- `pay.spec.ts` — Rate Benchmarks (2026-10): `/pay`, a specialty-in-a-state and a credential page, the
  unknown-slug not-found, the picker moving to the canonical URL, the calculator's arithmetic and its
  per diem reference (absent for Alaska), the calculator on a job page, and as the demo facility user the
  job editor's rate check and the underpriced-jobs list. Data-dependent tests **skip** when the API has no
  pay endpoints. Not yet run against a live API.
- `search.spec.ts` — the `/jobs` filter panel (it patches the URL live; there is no submit
  button), a results page's job rows, and drilling into a job's detail page.
- `clinician-auth.spec.ts` / `facility-auth.spec.ts` — sign in, wrong password, the `?next=`
  redirect guard on protected routes, and signing out.
- `clinician-flows.spec.ts` — signed in as the demo clinician: save a job, apply to one and
  withdraw it, update the profile, and confirm every clinician-portal page loads.
- `facility-flows.spec.ts` — signed in as the demo facility user: publish a job, confirm the
  form's own HTML5 validation blocks an empty submit, edit an existing posting, take one down, the
  dashboard's quick action, and confirm every facility-portal page loads.
- `pipeline.spec.ts` — the cross-role journey with no therapy-board equivalent: a facility
  registers, posts a job; a clinician registers, finds it, saves it, sets up an alert, applies,
  uploads a CV; the facility sees the applicant, notes and messages them, moves them to
  Interviewing; the clinician reads the reply and sees the status change. One
  `test.describe.serial` block, because each step depends on the state the previous one left.
- `resume.spec.ts` — the CV upload on its own: the upload always says what it read (or that
  nothing could be read), and a successful parse renders real section headings rather than
  nineteen empty ones.
- `alerts.spec.ts` — saved-search alerts on their own: create, open (expands results inline,
  it does not navigate), and delete.
- `news.spec.ts` / `facilities.spec.ts` — the two content areas with no therapy-board
  counterpart: the news list/detail and the facility directory/profile pages.
- `password-reset.spec.ts` — the forgot/reset-password pair for both account types, and the
  seat-invitation variant of the reset page.
- `clinician-credentials.spec.ts` — state licenses, references and the credentialing-document
  uploader on `/clinician/credentials`.
- `clinician-interviews-offers.spec.ts` — `/clinician/interviews` and `/clinician/offers`:
  confirming or declining an interview time, accepting or declining an offer, when the demo
  clinician actually has one awaiting a response.
- `clinician-public-profile.spec.ts` — the public `/lt/{slug}` page: renders the LinkedIn-style
  read, never leaks contact details, 404s cleanly on an unknown slug, and the "open in a new tab"
  link from the facility messages pane.
- `facility-templates.spec.ts` — creating a posting template, using it to start a job pre-filled,
  and deleting it.
- `facility-analytics.spec.ts` — `/facility/analytics`'s filters actually re-fetch, and an explicit
  `?from=&to=` window is reflected back into the form.
- `facility-team-seats.spec.ts` — the "Team" section on `/facility/account`: inviting a new seat
  when the signed-in one can manage the team, read-only otherwise.
- `job-lifecycle.spec.ts` — the job status lifecycle (Published → Paused/Filled/Closed and back),
  duplicating a posting, and the multi-select bulk status bar on `/facility/jobs`.

These nine files (plus the marketing pages and the rest of the hiring-workflow route table folded
into `routes.ts`) close a gap that opened between 2026-09-10, when this suite was last touched, and
2026-09-17/18, when the hiring-workflow and clinician-public-profile feature ports landed roughly
twenty routes and a batch of new screens this suite had never seen — see the project's
`hiring-workflow-port-handover.md` / `clinician-public-profile-handover.md`. **None of it has run
against a live server** (same caveat as those two handover docs: the session that wrote it had no
running API or dev server) — `npx playwright test --list` confirms all 144 tests parse and collect
cleanly, which is the most this environment could verify. Run the full suite for real before
trusting any single assertion in these nine files, especially the exact button/heading text pulled
from reading the page source rather than from a rendered page.

Two things surfaced while writing these that are worth fixing in the app itself, not just noting
here:

- **Neither `ClinicianLoginPage` nor `FacilityLoginPage` links to its own forgot-password page.**
  The `/clinician/forgot-password` and `/facility/forgot-password` routes work fine when reached
  directly (and are now covered by `password-reset.spec.ts`), but there is no "Forgot your
  password?" link anywhere in either login form — a real user locked out of their account today has
  no way to discover the page exists.
- **`clinician-public-profile-handover.md` says the facility application detail page got "an
  external-link icon next to the clinician's name (h1)" linking to the clinician's public profile.**
  `ApplicationDetailPage.tsx` has no such link — no `clinicianSlug` reference anywhere in the file,
  and no `externalLink` icon near the `h1`. The data is there (`ApplicationListItem.clinicianSlug`
  on the frontend type, `JobApplicationListModel.ClinicianSlug` on the backend model), and the
  messages-pane version of the same link (`Messages.tsx`, gated behind `linkClinicianProfiles`) is
  real and is what `clinician-public-profile.spec.ts` actually exercises — but the application-detail
  one described in the handover doc appears to have never been wired up.

## What did not get ported, and why

the therapy board's suite has a few tests with no equivalent here, because the behavior they check
does not exist on this platform:

- **"Already signed in" redirects and cross-side notices.** the therapy board's `ClinicianLoginPage`
  (candidate side there) redirects away from its own login page when already signed in, and shows
  a "you're signed in as a facility user" notice on the other side's login page. LocumTenens's
  `ClinicianLoginPage`/`FacilityLoginPage` do neither — visiting either login page while signed in
  just re-renders the sign-in form. Nothing to test.
- **A "Job title is required." validation message.** the therapy board's job editor has its own
  validation with real error text. This platform's `FacilityJobEditPage` uses plain HTML5
  `required` attributes with no custom message — `facility-flows.spec.ts`'s validation test
  asserts on `checkValidity()` instead.
- **A "Contact this facility" action from a job card.** the therapy board's job cards open a message
  thread before applying. Here, applying *is* what opens the thread (`JobDetailPage.tsx`: "Applying
  opens a direct message thread with the facility's recruiter") — there is no separate contact
  action to click.

## Running it

You need two things running first:

1. **The real API**, with the demo dataset seeded, from `src/`:
   ```
   dotnet run --project Nullref.LocumTenens.WebsiteApi
   ```
   It listens on **6244** — the front end proxies `/api` there (see the front end's own
   `AGENTS.md`). The suite signs in as `clinician1@test.com` / `facility1@test.com` (password
   `test`).
2. **This project's dev server**, from this directory:
   ```
   npm run dev
   ```
   (Vite on :5684 — see `vite.config.ts`.)

Then, once (installs the Chromium build Playwright drives):
```
npm run test:e2e:install
```

And to run the suite:
```
npm run test:e2e            # headless, the way CI would run it
npm run test:e2e:ui         # Playwright's interactive UI — best for writing/debugging a test
npm run test:e2e:headed     # headless off, watch the browser
npm run test:e2e:report     # open the HTML report from the last run
```

Run one file or one test by name:
```
npx playwright test e2e/tests/pipeline.spec.ts
npx playwright test -g "can publish a new job"
```

### Pointing it at a different environment

`BASE_URL` points the browser at a different front end (e.g. a deployed environment) and
`API_BASE_URL` points `routes.ts`'s dynamic-route resolver at a different API — both default to
localhost. Neither assumes anything beyond "the API is reachable and has at least one job, one
job-location state, and one news article," the same "nothing hard-coded" spirit `smoke/routes.mjs`
already uses for its own dynamic routes.
```
BASE_URL=https://staging.locumtenens.example API_BASE_URL=https://staging.locumtenens.example npm run test:e2e
```

## Adding coverage

- **A new public route** → add it to `PUBLIC_ROUTES`/`CLINICIAN_ROUTES`/`FACILITY_ROUTES` in
  `routes.ts` (or `resolveDynamicRoutes()` if it needs a real id) and `smoke.spec.ts` picks it up
  automatically — keep this list in step with `smoke/routes.mjs`'s own by hand, same as
  the therapy board keeps its `routes.ts` in step with `smoke/smoke.tsx`.
- **A new write action** (a new mutation, a new form) → add a test to the relevant flow file,
  following the existing pattern: sign in via `loginAsClinician`/`loginAsFacility` in `fixtures.ts`,
  act, assert on the result. A cross-role action (something one side does that the other side must
  then see) belongs in `pipeline.spec.ts` instead, in its `describe.serial` block, in the order it
  actually happens.
- **Selectors**: prefer `getByRole`/`getByLabel` — this codebase has no `data-testid` attributes.
  Two known sharp edges, both worked around in `fixtures.ts`:
  - `.job-row` is also the loading-skeleton's class (`JobListSkeleton` in `components/ui.tsx`) —
    use the `loadedJobRow()` helper, not a bare `.job-row` locator.
  - `Field` (`components/ui.tsx`) wraps a control in a `<label>` alongside its hint text, so two
    fields whose hints mention each other's names (Specialty/"Credential required" on the job
    editor) get overlapping accessible names and `getByLabel` matches both. Use the `fieldControl()`
    helper, which scopes to the exact `.field-label` span instead — the same trap and the same fix
    `smoke/flows.mjs`'s own `field()` helper documents.
  - A sent message shows up twice on the page (the conversation-list preview and the thread
    itself) — scope `getByText()` on message content to `.msg-thread-body`, or it is a strict-mode
    violation.

## Small fixes made along the way

Porting this suite touched two things beyond the tests themselves, both small and both because the
app as written was untestable in a specific, narrow way — not general hardening:

- **`smoke/mock-api.mjs` accepted any password.** Its login handler "accepts any credentials and
  returns a fixed demo identity" (see the file's own comment) — there was no way to exercise a
  wrong-password error against it at all. Added one check: `/login` (not `/register`) now rejects
  a password other than `test` with a 401 and `errorMessage: 'Incorrect email or password.'`,
  matching the shape `src/lib/api.ts` already expects from a real error response. Registration is
  unaffected — a new account can still pick any password.
- **`AlertsPage.tsx`'s delete button was icon-only with no accessible name.** `<button
  onClick={...}><Icon name="trash" /></button>` has no text and no `aria-label`, so it was not
  reachable by role — and not reachable by a screen reader either. Gave it
  `aria-label={\`Delete "${search.name}"\`}` rather than writing a DOM-position-based locator to
  work around it; this codebase's own convention (see the front end's `AGENTS.md`) is real ARIA
  roles and labels, not test hooks.

## Known gaps

### Second run against a live server (2026-09-19)

### Third run, same day, ~20 minutes later

Re-ran again after the second run's fixes: 131 of 147 passed. Two real bugs in the previous
round's own fixes, one genuine flakiness theory worth recording, and the rest were more of the
same two already-tracked classes (flaky redirect-to-login, backend write latency).

- **`fieldControl`'s new `Page | Locator` scoping (added in the second round, for
  `facility-team-seats.spec.ts`) built its own `has:` filter wrong.** Playwright re-queries a
  `.filter({ has })` locator's selector chain starting from each *outer* candidate, not from
  wherever the `has` locator itself was built — so `scope.locator('label.field').filter({ has:
  scope.locator('span.field-label', ...) })` was asking each `label.field` candidate to contain a
  full second `form.scheduling-form` (the chain baked into `scope`) followed by the span, which is
  never true (the form is the label's ancestor, not its descendant) — permanent zero matches,
  hence the timeout. Fixed by always building the `has:` locator from the top-level `Page`
  (`scope.page()` when `scope` is a `Locator`) — a plain CSS-only locator like that is re-rooted
  correctly against any outer candidate regardless of how it was constructed, which is exactly why
  the original page-only version worked in the first place.
- **`pipeline.spec.ts` still had one `<tr>` locator** (`facility: sees the new applicant on the
  board`) from before `JobsPage.tsx`'s table-to-card-grid rework — missed in the earlier pass
  because `facility-flows.spec.ts`/`job-lifecycle.spec.ts` were fixed directly against their own
  failures and this file's version of the same bug hadn't surfaced yet (it's the fourth test in a
  `describe.serial` block, gated behind three earlier steps succeeding). Fixed to `.posting-card`.
- **`clinician-flows.spec.ts`'s "apply and withdraw" failed the same way two runs in a row**: the
  first `.applicant` row was already `Withdrawn` and dated "Applied Today," even though the test's
  own withdraw click hadn't run yet (it times out *trying* to click a `Withdraw` button that
  isn't on that row). `JobApplicationService.GetClinicianApplications` does sort
  `OrderByDescending(CreatedTimestamp)` correctly; the likely explanation is
  `MockDataSeeder.RebaseTimestampsToToday` (see `MockData/AGENTS.md`) — if a reseed ran more
  recently than this test's own apply click, a pre-existing withdrawn application rebased to
  "today" can genuinely have a newer timestamp than one just created. Rather than chase the seeder
  (out of scope for this pass, and it's a real, working feature — rebasing seeded data to "today"
  is the point of it), made the test immune to ordering entirely: it now locates the row by the
  job title it just applied to instead of assuming position `.first()`.



The first real run of the interviews/offers/credentials/templates/seats/analytics work (see
`AGENTS.md`'s own "Known gaps" for the full breakdown) surfaced its own batch of stale-test and
real-bug fixes. Re-ran after those; 116 of 147 passed, and this run's own new failures split the
same way the 2026-09-10 run's did:

- **`SaveSearchButton`'s "saved" state read "Saved — manage alerts", not "Search saved — manage
  alerts".** `index.css`'s own comment two lines above the CSS rule that collapses this text at
  phone widths already named the intended copy correctly; the component just never said "Search".
  Fixed in the component, matching both the CSS comment and `alerts.spec.ts`'s own doc comment,
  which references the same string.
- **A job's status *badge* reads "Live", not "Published".** `StatusPills.tsx` says why in its own
  comment: `"Live" rather than "Published" everywhere a recruiter reads it — it answers the
  question they have.` The *button* that moves a posting into that status is still labeled
  "Publish" (already correct in the tests after the previous run's fixes) — only the resulting
  badge text was wrong in `job-lifecycle.spec.ts`. Fixed to check for "Live".
- **Two more `getByRole`/`getByText` calls matched more than one element once real content was
  involved** — same class of bug as the 2026-09-10 run's own entry above, different call sites now
  that the postings list carries more per-card links:
  - `facility-flows.spec.ts` and `pipeline.spec.ts` both matched a posting's title link *and* its
    `Applicants for ${title}` / `Edit ${title}` action links (`JobsPage.tsx`'s own aria-labels also
    carry the title) — fixed with `exact: true`.
  - `job-lifecycle.spec.ts`'s own "marked filled" test named its own fixture job
    `Playwright filled posting ...` — a title that itself contains the word being searched for
    (`getByText('Filled')`), so it matched its own title link as well as the status chip. Fixed
    with `exact: true`, matching the sibling "Published"/"Live" check's own existing pattern.
- **`facility-team-seats.spec.ts`'s "admin seat can invite" test filled `fieldControl(page, 'First
  name')` unscoped**, which now also matches the account page's own "Your details" self-profile
  form sitting on the same page — a strict-mode violation once the invite-permission race (see
  below) was fixed and this test actually got to run its fill steps instead of silently skipping.
  `fieldControl` (`fixtures.ts`) now accepts a `Page | Locator` so tests can scope it, and this test
  scopes to `form.scheduling-form` (the invite form's own class, distinct from the account forms).
- **Both of `facility-team-seats.spec.ts`'s conditional tests read `Invite someone`'s visibility to
  infer the signed-in seat's permission level immediately after `page.goto`, before the section's
  own async load resolved** — always read "not visible", which made "an admin seat can invite"
  silently skip (masking the bug above) and made "a non-admin seat can see the team but not manage
  it" run its assertions against the wrong branch. Fixed by waiting for the "Team" heading first in
  both.
- **Real backend latency, not a code bug, confirmed by what was actually on screen at the
  timeout**, distinct from the flaky-login-redirect entry below because the session was intact and
  the right page was showing — just still waiting on a write:
  - `facility-flows.spec.ts`'s "can edit an existing posting" timed out with the "Save changes"
    button still reading "Saving…" (disabled) ten seconds after being clicked — the request itself
    never came back in time, not a navigation or app logic problem.
  - `job-lifecycle.spec.ts`'s "bulk-moving two selected postings" timed out inside its own second
    `publishJob()` call (for the second of the two postings the test creates) waiting on the
    post-publish redirect, the same shape.
  - `clinician-flows.spec.ts`'s "can apply to a job and then withdraw it" timed out waiting for a
    `Withdraw` button on `.applicant`'s first row — the row shown was already `Withdrawn` and dated
    "Applied Today", i.e. debris from an earlier run against this same persistent demo account
    today, not the application this run had just submitted. `JobApplicationService
    .GetClinicianApplications` does sort `OrderByDescending(CreatedTimestamp)`, so the ordering
    logic itself is correct; this looks like the shared-demo-account accumulation this suite has
    flagged before (see `AGENTS.md`'s "smoke.spec.ts"/flaky-login notes) rather than a new bug —
    worth revisiting if it keeps recurring, but not chased further this run.

See the flaky redirect-to-login entry just below for this run's own additions to that
already-tracked issue (facility `/facility/jobs/new`, `/facility/messages`; clinician `/clinician`,
`/clinician/resume`, `/clinician/credentials` — five more routes on both sides, same signature).

### First run against a live server (2026-09-10)

Ran once against a real, running server for the first time — 62 of 85 passed on the first try, 16
failed, and 7 more were skipped as a consequence (`pipeline.spec.ts` is one `describe.serial`
block; once `clinician: applies to the job` failed, every step after it that depends on an
application existing was skipped rather than run against state that was never reached — that's
Playwright's serial semantics working as intended, not a separate bug). All 16 failures turned out
to be this suite's own mistakes, not app bugs, and all but one were fixed outright:

- **A job's `referenceId` is an alphanumeric code (`LWXU5IQ9`), not numeric.** `pipeline.spec.ts`
  asserted `/\/job-\d+$/` — true of the mock's own simple shared counter, never a real contract.
  Fixed to `/\/job-[A-Za-z0-9]+$/`.
- **The state filter's URL param is `state`, not `stateIds`.** `stateIds` is only the in-memory
  filters object's own field name (`jobSearch.ts`); `toSearchParams`/`fromSearchParams` read and
  write it as a repeated `state` param. Fixed `search.spec.ts` to match.
- **`NotFoundPage` had no `<h1>` at all.** Its title renders through `EmptyState`, which uses an
  `<h3>` — correct everywhere else `EmptyState` appears (an inline empty result inside a page that
  already has its own `<h1>`), wrong here, where it's the only heading on the page. That silently
  broke every "unresolvable slug 404s cleanly" assertion in both `smoke.spec.ts` and
  `facilities.spec.ts`, and, incidentally, violated this repo's own "every page has exactly one
  `<h1>`" convention (`AGENTS.md`) for real. Fixed in the app itself: a visually-hidden
  `<h1 className="sr-only">{title}</h1>` alongside the existing visible `<h3>`.
- **Two `getByRole` calls matched more than one element once real content was involved.**
  `alerts.spec.ts` matched a saved search's name *and* its delete button, because the delete
  button's new `aria-label` (`Delete "${name}"`) contains the search name as a substring and
  Playwright's role-name matching is substring by default — fixed with `exact: true`.
  `smoke.spec.ts`'s home-nav test matched "Sign in" in the header *and* twice more in the footer's
  own clinician/facility columns — fixed by scoping to `getByRole('banner')`.
- **`SaveSearchButton`'s save doesn't settle synchronously.** `alerts.spec.ts` navigated to
  `/clinician/alerts` immediately after clicking "Save", which can cancel the in-flight request
  before it completes. Fixed to wait for the button's own success state (it turns into a "Search
  saved — manage alerts" link) first — all three tests in that file shared the bug, since all three
  shared the same save-a-search setup.
- **A trivial synthetic CV can legitimately fail to parse against a real parser.** `mock-api.mjs`'s
  CV endpoint always returns the same fixed, fully-populated result no matter what's uploaded; the
  real parser has no such obligation and correctly returned "nothing could be read" for a three-line
  text file. Reshaped the test file to look like an actual resume (headed sections, real-looking
  dates) to give a real parser a fair chance, and made the section-heading assertions conditional on
  the parse actually succeeding — this is exercising real, uncertain parsing behavior now, not a
  fixture with one guaranteed shape.
- **Two dynamic route tests failed with "Test not found in the worker process."** `@playwright/test`
  spawns several worker *processes*, each importing `routes.ts` independently; `resolveDynamicRoutes`
  used to fetch `/jobs/search?pageSize=1` fresh in every one of them. Under real concurrency —
  `pipeline.spec.ts` posting jobs while other files were still being collected — two workers could
  resolve two different "first" jobs and disagree about which tests even exist. One of the two
  failures was literally `/facilities/qa-pipeline-medical-center-<run-id>`: a facility created by
  `pipeline.spec.ts`'s *own* run showing up as another worker's "first" job mid-collection. Fixed
  architecturally: `global-setup.ts` now resolves this exactly once, in one process, before any
  worker starts, and caches it to `e2e/.cache/dynamic-routes.json` (gitignored) for every worker to
  read identically. `routes.ts`'s `resolveDynamicRoutes()` is a synchronous cache read now, not a
  fetch.
- **The real API answers a wrong password with a bare 401 ("Unauthorized"), not a friendly
  message.** `smoke/mock-api.mjs`'s own login check (added while porting this suite, see above)
  returns `"Incorrect email or password."`; the real `WebsiteApi` apparently doesn't customize this
  case at all, and `src/lib/api.ts` falls back to the framework's own `body.title`. Widened
  `clinician-auth.spec.ts`/`facility-auth.spec.ts`'s assertion to accept either message rather than
  assert on wording this repo doesn't consistently produce — but this is arguably a real product
  gap (a clinician or facility user typing the wrong password deserves better than "Unauthorized"),
  worth a real fix on the API side someday, not just a wider regex here.

- **A flaky redirect-to-login, seen across multiple runs and on both sides of the app, still not
  reproduced in isolation.** Two separate real runs against the real `WebsiteApi` hit
  `smoke.spec.ts`'s "facility routes render" case with the facility session apparently gone — the
  page rendered the facility login form instead of the target route. The first time this ran with
  Playwright's default 4 workers, and the leading suspect was two workers colliding on the one
  shared demo facility identity (`auth.tsx` clears the session on any 401 from an authenticated
  request — see `playwright.config.ts`'s `workers` comment for the full theory). Workers were
  dropped to 1 to remove that race and the rate-limiter pile-up it was also causing (see that same
  comment) — everything else in the suite went green, but this one test still failed the same way
  on the very next full run, which rules out cross-worker collision as the (sole) explanation.
  Manually reproducing the identical steps by hand afterwards — sign in as facility1@test.com,
  hard-navigate to `/facility/jobs` — rendered correctly every time, and calling `GET /jobs/mine`
  directly with a freshly issued token also returns 200 with this account's full 892 postings. So
  the route, its `Protected` gate, `JobsPage.tsx`'s data fetch, and the API's own authorization are
  all individually confirmed correct; whatever produces the occasional 401 here does not persist
  and does not reproduce outside a full serial suite run.

  **2026-09-19 run:** recurred four times in one serial run — `smoke.spec.ts`'s
  `/facility/jobs/new` and `/facility/templates/:id` cases (bounced to `/facility/login`
  immediately on `page.goto`), `facility-flows.spec.ts`'s "can publish a new job" (bounced mid-test,
  while `fillRequiredJobFields` was filling the freshly loaded `/facility/jobs/new` form), and —
  new — `clinician-interviews-offers.spec.ts`'s first test, on the **clinician** side: `page.goto('/clinician/interviews')`
  landed on `ClinicianLoginPage` ("Welcome back") instead. Same signature (an authenticated
  navigation renders that side's login form instead of the target page) on an account this suite
  had never exercised at that point in the run, which weakens the "something specific about the
  facility demo identity" reading and strengthens a shared-cause theory: something time- or
  request-count-based across the whole serial run, not specific to one account or one route. Still
  no trace captured — `trace: 'on-first-retry'` in `playwright.config.ts` produces nothing without a
  retry, and this keeps happening on the first attempt. Turn `trace: 'on'` on for one full run
  rather than guessing again from source alone; also worth logging the API's actual response
  (status + body) for the request each affected page's own data fetch makes right after the bounce,
  since `auth.tsx` only knows it saw a 401/403, not what produced it.

  **Next run the same day (2026-09-19, ~2 hours later):** recurred five more times, on both sides
  again — `smoke.spec.ts`'s `/facility/jobs/new`\-equivalent this run (`/facility/messages`'s
  `beforeEach` login itself, plus a bare `loadsspec` failure for the facility-nav check landing on
  "Facility sign in"), and on the clinician side `/clinician`, `/clinician/resume` (both in
  `smoke.spec.ts`) and `/clinician/credentials` (`clinician-credentials.spec.ts`, landing on
  `ClinicianLoginPage`'s "Welcome back" again). Ten occurrences across two runs now, split evenly
  facility/clinician, on nine different routes — reinforces the shared-cause theory over anything
  route- or account-specific. Still no trace; still the next thing to actually do about it.

  **Resolved 2026-09-20**, from source, no live server needed once the shape of it was clear
  from `playwright-report`'s own `error-context.md` page snapshots: a real 20:56 run that day
  left three failures with the **login form itself** rendered at the target URL — not a 401/403
  bounce after render, but the page never getting past the gate at all. `auth.tsx`'s `signIn`
  called `setSession(next)` and left the actual `localStorage.setItem` to a `useEffect` keyed on
  `session`, which fires after React commits and paints — asynchronously relative to whatever the
  caller does right after `signIn()` returns. Both login pages call `signIn()` immediately
  followed by `navigate()`, which is client-side and doesn't care about localStorage at all, so
  that path always looked fine. But every one of this suite's own login helpers
  (`loginAsClinician`/`loginAsFacility` in `fixtures.ts`) is immediately followed, in the very
  next test step, by a real `page.goto(...)` — `checkRendered()` in `smoke.spec.ts`,
  `facility-flows.spec.ts`'s `can publish a new job`, `job-lifecycle.spec.ts`'s `publishJob()`.
  `page.goto` is a full browser navigation: it reloads the page, tears down the whole React tree
  (so the pending effect never runs), and the fresh load's `AuthProvider` reads `readStored()`
  from `localStorage` from scratch. Land there before the effect flushed, and `readStored()` sees
  nothing — the app renders exactly as if no one had signed in, which is precisely what every
  captured `error-context.md` for this bug shows. Fixed by writing to `localStorage`
  synchronously wherever `session` changes (`signIn`, `signOut`, `setDisplayName`), inside the
  same function that calls `setSession`, rather than only from the effect — see `auth.tsx`'s own
  comment on `persist()`. This also explains the "gets worse across a run" pattern the entries
  above kept circling: nothing about it was actually request-count- or time-based, but a busier
  page (more DOM, more in-flight work, the demo accounts' data quietly growing across repeated
  runs — see `MaxReferencesPerClinician` and the postings-pagination note above) widens the same
  fixed race window, so it fires more often the longer a serial run goes and the more state past
  runs left behind. Nothing here needed a trace after all; the page snapshots already in
  `error-context.md` had the answer (the login form, not the target page) the whole time.
- **Registration is only ever tested in `pipeline.spec.ts`.** A real, multi-tenant `WebsiteApi`
  might behave differently under concurrent registration from parallel workers; if
  `pipeline.spec.ts` gets flaky against the real API specifically around registration, that is the
  first place to look, not the test itself.
- **No credential-document download coverage.** `ResumePage.tsx`'s per-document download
  (`downloadClinicianDocument`, which fetches bytes and hands them to an object URL rather than a
  plain `<a href>`, since the route needs a bearer token) isn't exercised — the therapy board's own
  suite lists the equivalent as a known gap too, for the same reason: it is a thin, low-traffic
  surface. Worth adding here the same way if it starts seeing real use.

### Fourth/fifth run, same day (2026-09-19, ~20:40)

Down to 9 failures from the prior run's 16. Most of them turned out to share one root cause, found
while digging into the one that didn't fit any prior pattern:

- **The global per-test `timeout` in `playwright.config.ts` was shorter than the suite's own inner
  assertion timeouts, silently capping them.** `job-lifecycle.spec.ts`'s "bulk-moving two selected
  postings" test failed identically three runs in a row — `publishJob()`'s second call timed out
  waiting for the post-publish navigation, despite `error-context.md` showing a fully and correctly
  filled form with "Publish now" already clicked. That assertion is written as
  `expect(page).toHaveURL('/facility/jobs', { timeout: 15_000 })` — a deliberately generous wait for
  a real write under real backend latency. But `playwright.config.ts` set `timeout: 10_000` (the
  *global, whole-test* timeout), and Playwright's per-test timeout is a hard ceiling on the entire
  test function — it is not extended by a longer timeout on an inner `expect()` call. So that 15s
  assertion, and the ~40 others like it throughout `alerts.spec.ts`, `facility-flows.spec.ts`,
  `facility-templates.spec.ts`, `pipeline.spec.ts`, `search.spec.ts`, `news.spec.ts`,
  `clinician-flows.spec.ts`, `facilities.spec.ts` and `fixtures.ts`'s own login helpers, never got
  to run anywhere near its written duration — the test was already being killed at 10s. The
  "bulk-moving" test makes this unmissable: it calls `publishJob()` *twice* in sequence, each with
  its own 15s nav-wait budget, so it needed up to 30s of legitimate wait time alone and could never
  have passed under a 10s ceiling regardless of backend speed. Raised `timeout` to `45_000` (comfortably
  above the largest single inner timeout plus headroom for more than one in sequence, and for the
  synchronous form-filling around them); left `expect.timeout` (the *default* used when a call sites
  don't specify their own) at `8_000`. This was previously misdiagnosed run-over-run as plain
  "real backend latency" on affected tests (`facility-flows.spec.ts`'s "can edit an existing
  posting" among them) — that may still be a contributing factor, but the config bug means the
  suite was never actually giving the backend the time its own tests asked for. Worth a clean re-run
  to see how many of the "confirmed backend latency" items below actually clear up now.
- **`ResumePage.tsx` had the same skeleton-stuck-on-error bug already fixed in five sibling pages
  in the first pass of this cleanup** (`InterviewsPage.tsx`, `OffersPage.tsx`,
  `CredentialsPage.tsx`, `TeamSeats.tsx`, `ApplicationScheduling.tsx`): `if (!resume) return
  <SkeletonLines />` gated on a `load().catch()` that only set the error message and never fell the
  gating state back to non-null, so any fetch failure left the page stuck on the skeleton forever
  with the error swallowed. This run's actual `resume.spec.ts` failure was the tracked flaky-login
  issue below, not this bug, but the bug is real and matches the exact pattern already fixed
  elsewhere, so it's fixed now too — falls back to the same empty shape (`document: null`, all
  lists `[]`) the API returns for "nothing uploaded yet", so the page renders its real empty state
  next to the error `Notice` instead of hanging.
- **`CredentialsPage.tsx`'s referee-add flow could silently do nothing.** Both referee tests
  (`clinician-credentials.spec.ts`) failed with the dialog fully filled out and "Add referee" never
  changing to "Saving…" — no error, nothing changed, `error-context.md` showing an inert, fully-valid
  form. Every write on this page funnels through `run()`, which started with `if (!token) return` —
  a silent no-op if `token` is momentarily falsy. Given `auth.tsx`'s documented behavior ("A 401 on
  an authenticated request means the token died mid-session. Clearing it...") and `src/lib/api.ts`
  calling `notifyUnauthorized()` on any 401/403, this is plausibly the *same* underlying cause as
  the flaky-login-redirect issue tracked below, just surfacing as a dead dialog instead of a
  redirect. Changed `run()`'s guard to set a visible error ("Your session has expired. Sign in
  again to save this.") instead of silently returning — doesn't fix the underlying spurious-401
  cause, but turns an untestable, unexplainable silent no-op into a visible, debuggable state.
- **`alerts.spec.ts`'s "deleting an alert" failure**: `error-context.md` showed only the page's own
  static heading and "Save a new search" link — no skeleton, no list, no empty-state content —
  consistent with `AlertsPage.tsx` still sitting in its `searches === null` loading state at the
  assertion timeout. No code bug found in this page; most likely another instance of the timeout-cap
  bug above rather than a page defect. Worth re-checking after a clean run with the raised
  `timeout`.
- Remaining failures this run (`smoke.spec.ts` `/clinician/account`, `facility-templates.spec.ts`
  "can create a template", `facility-flows.spec.ts` "can update organization details") were
  confirmed via `error-context.md` as the tracked flaky redirect-to-login below, showing that
  page's login form instead of the target route — no new occurrences data beyond what's already
  logged there.
