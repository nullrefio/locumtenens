# Platform tour

`index.html` is a scrollable, 39-page tour of the LocumTenens platform, written for the president
and directors. Every screenshot in it is a photograph of the working system running against the
seeded demonstration dataset. Six pages carry diagrams rather than screenshots — see **Pages without
screenshots** below.

It is deliberately a **feature document, not a technical one**: it covers what the platform does for
clinicians and for facilities, and says nothing about the stack, the test suites, the deployment
target or outstanding engineering work. Keep it that way when editing. The technical counterpart is
`tech-docs/` (see `tech-docs/AGENTS.md`), which shares this folder's `shots/`.

## Reading it

Open `index.html` in a browser. Every section is exactly one page and is scaled to fit whatever
window it is opened in, so a whole page is always visible.

| Key | Does |
|---|---|
| `↓` `→` `PageDown` `Space` `Enter` | Next page |
| `↑` `←` `PageUp` `Backspace` | Previous page |
| `Home` / `End` | First / last page |
| `P` | Print (see below) |

The contents page is clickable, and the counter and progress bar track where you are.

## Making the PDF

Press `P`, or `Ctrl+P`, and choose **Save as PDF**. Two settings matter:

- **Margins: None**
- **Background graphics: On**

Leave the paper size alone — the document declares its own page size and Chrome and Edge honor it.
The result is 39 pages at **13.33 × 7.5 inches** (960 × 540 pt), which is exactly 16:9 and the same
page size as a widescreen slide. It is a screen-reading size, not a printing one, which is what the
document was designed for.

## What is in the folder

```
index.html    The document. Self-contained apart from the screenshots.
shots/        The screenshots. index.html references them relatively, so the
              folder has to travel with the file.
_capture/     The tooling that produced shots/. Not part of the document.
video/        Demo-video scripts, shot-list.md, and shots/ (frames from _capture/capture-demo.mjs).
              Not part of the document.
```

## What the 39 pages cover

| Pages | Section |
|---|---|
| 1–2 | Cover and contents |
| 3–6 | Executive summary, the problem being replaced, the taxonomy, the two journeys |
| 7–18 | The public board: home, search, the landing-page network, job detail, directories, facilities, pay and news |
| 19–24 | The clinician portal: dashboard, applying, applications, saved jobs and alerts, the CV, the profile |
| 25–32 | The facility portal: the applicant board, the five stages, the list view, the applicant record, the dashboard, postings, the posting form, messaging |
| 33–38 | Running it: where a job actually is, the posting lifecycle, templates and duplication, interviews and offers, credentials, seats and the hiring report |
| 39 | Closing |

Page 25 is a full-bleed spread of the applicant board, and page 26 argues the five-stage pipeline —
those two are the centerpiece of the facility half.

## Editing it

Each page is one self-contained `<div class="slot">`. To add or remove one, edit the slot, then fix
the two places that count pages by hand: the **Length** figure on the cover and the initial
`01 / 39` in the on-screen counter (the live counter derives the total from the slots, so only the
placeholder text needs changing). Contents entries link to the `id="pN"` on each section, and the
contents page is balanced by hand across its three columns — adding entries usually means moving a
few between columns so none of them runs past the callout.

An earlier revision carried three further pages — brand and accessibility, the stack, and an
engineering readiness list. They were removed on purpose: this document is for an audience deciding
*whether* to proceed, and implementation detail and outstanding work both belong in a separate
document written for the team that would do it. `index.html.bak` holds the last version that had
them.

## A note on fonts

The document uses the same font stack the platform does
(`'Inter', 'Segoe UI Variable Text', 'Segoe UI', …`) and embeds nothing, so it renders in Segoe UI
on a Windows machine with no network. Nothing in it is loaded from a CDN.

## Pages without screenshots

Pages 33–38 are deliberately screenshot-free. They were written after the features on them had been
built but before anything had been captured of them, so they are argued the way pages 3–6 and 26 are
— a rail, a table, a two-column case, one diagram — rather than built around a picture. They are
complete as they stand and nothing on them is waiting for anything.

If you would like them illustrated, the next capture run is the moment. Here is exactly what to
shoot and where each one belongs:

| Page | Shot to capture |
|---|---|
| 33 — Where a job actually is | The job search with a radius applied — "within 50 miles of Springfield, IL", or a ZIP typed straight in — showing the radius control and the results ordered by distance |
| 34 — A posting has a life | The facility postings list showing the status column with drafts, published, paused, filled and closed rows; and a second shot with rows selected and the bulk status change open |
| 35 — Templates and duplication | The templates list, and the pre-filled draft that comes out of duplicating a posting |
| 36 — Interviews and offers | The proposed-times panel on an applicant record with several times on it, and an offer with its terms and expiry as the clinician sees it |
| 37 — Credentials | The clinician's credentials page — licenses, references and documents with their states — and the profile-completeness panel with its outstanding items named |
| 38 — Seats and the report | The facility's seats screen with the four roles, and the hiring report showing the funnel and time to fill |

Each of those pages has room for one shot in the `cols` / `col-shot` pattern the rest of the
document uses; the argument on the page is what would move to the narrow column, not be replaced.

## Re-capturing the screenshots

Needs the API on `:6244` and the front end on `:5684`:

```
dotnet run --project Nullref.LocumTenens.WebsiteApi     # API, from the repo root
npm run dev                                              # front end, from Nullref.LocumTenens.Website
```

(The API must point at a database seeded by `MockData.TestHarness`. The Node mock API this line
used to offer as an alternative no longer exists.)

Then double-click `_capture/run-capture.bat`. It installs `playwright-core` into `%TEMP%\lt-shots`
on first run and drives whichever of Edge or Chrome is installed, headlessly.

It signs in as seeded clinician and facility accounts and walks the public site, both portals, and
the SEO job-search URLs. It never submits an application, offer, or message — opening a facility's
applicant does stamp it "viewed" and promote `New → Reviewed`, which is the API behaving normally on
a read.

Unlike the therapy board's script, this one does not hardcode which seeded account to use:
`MockDataSeeder` spreads applications, saved jobs and postings across `clinician1@test.com` …
`clinician120@test.com` and `facility1@test.com` … pseudo-randomly, so the script logs in as each in
turn (capped at 120 / 24) until it finds one with enough activity to be worth screenshotting, then
uses that one for every clinician/facility shot. Password is `test` for every seeded account.
Whichever accounts it picked are printed at the top of the run.

**If you re-capture, fix the two empty-state shots.** `cand-resume.png` and `pub-pay.png` both came
back empty — the CV page before an upload, and the pay page before a specialty is chosen. Pages 23
and 18 read better with populated shots, so upload a CV as the chosen clinician before the run, and
add a `before:` step to the `pub-pay` shot that picks a specialty from the dropdown.
