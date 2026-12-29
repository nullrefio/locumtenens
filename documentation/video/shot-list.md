# Demo video — shot list and what is still a recording

`_capture/capture-demo.mjs` (run with `_capture\run-capture-demo.bat`) writes numbered frames to
`video/shots/`, 1920x1080 CSS pixels at 2x = 3840x2160 files, so a slow zoom or pan in the edit stays
sharp. It walks the story in `script-site.md`, so it **writes to the database**: run it on a freshly
seeded one. `LT_READONLY=1` skips every step that writes.

The frames are cutaways and fallbacks. The script's interactions (typing a search, ticking a radius,
uploading a CV, switching windows) are **screen recordings**; stills cannot show them.

## Frames the script produces

| Script time | Frames (`video/shots/d##-...`) |
|---|---|
| 0:00 Home | `home-hero`, `home-search-and-specialties` |
| 0:15 Search | `search-all`, `search-radius-50`, `search-radius-50-scrolled`, `search-specialty-page` |
| 0:45 Job detail | `job-detail`, `job-detail-pay-and-requirements` |
| 1:10 Pay | **`e01-pay-specialty-range`, `e02-pay-trend`, `e03-job-weekly-calculator`** |
| 1:10 Dashboard | `clinician-dashboard`, `clinician-dashboard-completeness` |
| 1:30 Resume | `clinician-resume`, `clinician-resume-scrolled` |
| 2:05 Credentials | `clinician-credentials`, `clinician-credentials-scrolled` |
| 3:00 License planner | **`e04-licensing-planner`, `e05-licensing-state-page`, `e06-clinician-where-can-i-work`** |
| 2:30 Facility jobs | `facility-dashboard`, `facility-jobs`, `facility-templates`, `facility-template-edit` |
| 2:50 Rate check, publish | **`e07-facility-rate-check`**, `facility-new-posting-editor`, `facility-jobs-with-new-posting` |
| 3:15 Apply | `clinician-finds-new-job`, `clinician-apply-form` (note typed in) |
| 3:40 My applications | `clinician-my-applications` |
| 3:55 Facility applications | `facility-applications-board`, `facility-application-detail`, `...-credentials` |
| 4:15 Detail, public profile | `clinician-public-profile`, `facility-application-moved-stage` |
| 4:45 Interview | `facility-interview-proposed`, `clinician-interview-awaiting`, `clinician-interview-confirmed`, `facility-interview-confirmed` |
| 5:25 Offer | `facility-offer-extended`, `clinician-offer-received`, `clinician-offer-accepted`, `facility-application-hired`, `facility-board-hired` |
| 6:00 Messages | `facility-messages`, `clinician-messages` |
| 6:20 Analytics | `facility-analytics`, `facility-analytics-scrolled`, **`e08-facility-underpriced-jobs`** |
| 6:40 Team | `facility-team-seats` |
| 6:55 Close | `home-closing` |
| HireHub add-on | `hirehub-admin-tab-empty` (the disconnected state only) |

## Pay and license planner frames (e01-e08)

Bold above. They are numbered `e01`-`e08` by hand, so they never shift the `d##` numbers in `build/beats.json`.
`capture-demo.mjs` takes them at the end of a full run, or alone with `LT_ONLY_NEW=1` (they only open pages, so this
needs no reseed): `set LT_ONLY_NEW=1` and then `run-capture-demo.bat`. `LT_LIC_DISCIPLINE`, `LT_LIC_STATE` and
`LT_LIC_HELD` choose what the planner frames show.

## What stills cannot cover — record these

1. Typing in search and the radius control; clicking Save on a job.
2. The CV upload and the parsed sections appearing (and how long it takes).
3. Adding a reference on the credentials page.
4. Starting a posting from a template and filling it.
   - Also worth recording: typing a rate in the editor and watching the rate check change; ticking states on the license
     planner; changing a value in the job-page calculator.
5. The window switches (clinician and facility) in chapters 4–7.
6. Everything in `script-hirehub.md` past the empty tab: paste the token, Test connection, the four
   sync bars filling, the job/candidate/application inside HireHub, the automatic run.

## Check before trusting the script

- **"Every posting is placed on the map" (0:15).** I found no map in `SearchPage.tsx`. Look at the
  live search and job pages; if there is no map, cut the sentence.
- Team seats (6:40) is captured from the facility account page. If the seats list lives elsewhere,
  the frame will show the wrong part of the page.
- The facility needs at least one job template for the template frames and the template-based
  posting. Without one the run falls back to copying a job and publishing the copy.
- Re-running adds another posting, application, interview and offer each time. Reseed between runs.

## Capture notes (first full run, 2026-10-23)

- 41 frames in `shots/` (d01-d44, minus frames dropped as duplicates; copies are in `_dupes/`).
- `LT_ONLY_OFFER=1` re-runs only the offer chapter (frames d40+) on the application the run created.
  An offer on a seeded application is refused with 403 because those belong to other facilities.
- The seeded interview note reads "Thursday works well" but the slot it picks is a Monday. Re-record
  that moment live, or crop it out of d29/d31/d32/d40/d43.
- The hired applicant carries an amber "Not yet licensed in LA" badge, because the demo clinician
  applies to a Louisiana posting. Pick a posting in a state the clinician is licensed in for a cleaner take.
- Team seats (d36) shows one seat only; invite a second person on camera.

## Capture notes (pay and license planner, written 2026-10-25, not yet run)

- The e-frames were written from the page code and have **not** been captured. Look at each when it lands.
- `e01` goes to `/pay/{specialty}/{state}` using the first search result's specialty and state; if the job carries no state
  it falls back to the specialty page. A market with too few postings shows "not enough data": pick another specialty
  or state and retake.
- `e02` scrolls the same page to the trend chart; `e03` opens the collapsed calculator on a job page.
- `e06` is signed in as the demo clinician; the panel is empty-looking if that clinician has no licensed states.
- `e07` opens the facility's first job in the editor and scrolls to Compensation; `e08` is the foot of facility analytics.
- The pay pages show a demo-data note when the site is built with `VITE_DEMO_DATA=true`. That is intended.
