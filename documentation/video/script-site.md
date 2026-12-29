# LocumTenens site video — script (about 8 minutes)

One video, one story: a clinician finds work, a facility fills it. It shows the site only and says
nothing about any outside system. Optional add-on pieces are separate files
(`script-hirehub.md`).

This is the long-form script. The version the video is built from is `build/beats.json` (see `README.md`); it is shorter, about 590 words (about 5 minutes), and only says what the captured screens show (there is no map on the search page, for one). Every line was written from the
source, not from watching the screens run, so **read each one against the live site at rehearsal**
and fix wording that has drifted.

## Setup

- Fresh seeded database, API on :6244, site on :5684.
- Two pre-signed-in browser windows, side by side or on two desktops: `clinician1@test.com` and
  `facility1@test.com`. Cutting between them is faster than logging in and out.
- 1920x1080, browser zoom 110-125 %, no bookmarks bar.
- The interview and offer in chapters 6-7 are created live (the seed does not guarantee a pending
  one), so rehearse that run-through first.

## Script

| Time | Screen | On screen | Narration |
|---|---|---|---|
| 0:00 | Home | Slow scroll of the home page, then the search box | "LocumTenens connects clinicians looking for locum work with the facilities that need them. Here is how it works, from both sides." |
| **1. Finding work** | | | |
| 0:15 | Search | Type a specialty, pick a state, set a 50-mile radius, click a result | "Clinicians search by specialty and place. Set a radius and the results narrow to jobs within that many miles." |
| 0:45 | Job detail | Scroll pay, dates, requirements; click Save | "Each posting shows the pay, the dates, the setting and what is required. Save it for later, or apply." |
| **2. The clinician's profile** | | | |
| 1:10 | Pay | The pay page for a specialty and state: the typical range, then the trend; back on a job, open "Work out the weekly package" | "What does a job usually pay? The pay page shows the typical range for a specialty and state, and how it has moved lately, from advertised rates on the site. On any posting, a calculator works out the weekly package." |
| 1:40 | Dashboard | The profile-completeness meter | "A clinician's dashboard shows how complete their profile is, and names exactly what is still missing." |
| 2:00 | Resume | Upload a CV; the parsed sections appear; edit one entry | "Upload a CV and the site reads it into sections: work history, education, licenses, references. Anything it gets wrong can be corrected by hand." |
| 2:35 | Credentials | Licenses by state with status; add a reference | "Licenses and references live in one place, each with its status, so a facility can see what is current." |
| **3. The facility posts a job** | | | |
| 3:00 | License planner | `/licensing`: pick a credential and two held states, read the map; open one state's page; then the signed-in "Where can I work?" panel on Credentials | "The license planner shows a clinician where they can work. Choose a credential and the states they hold, and the map shows where they can practise now, where a compact offers a faster route, and where they would apply to the board. The same answer is on their credentials page." |
| 3:25 | Facility jobs | The postings list, then New job | "Now the facility side. Postings are kept in one list, each marked draft, published, paused, filled or closed." |
| 3:45 | Job editor / templates | Start from a template, fill the details, pause on the rate check under Compensation, publish | "A new posting can start from a saved template, so repeat roles take a minute. While the pay is set, the editor compares it with similar open postings and says whether it is low, typical or high. Publish it and it is on the board." |
| **4. Applying** | | | |
| 4:20 | Search, then Apply | Switch to the clinician window, find the new job, apply with a note | "Back with the clinician, the new job is already searchable. Applying takes a short note, and the profile does the rest." |
| 4:45 | My applications | The application listed, status New | "Everything they have applied for stays in one list." |
| **5. Working the applications** | | | |
| 5:00 | Facility applications | The list, then the new application | "The facility sees the application the moment it arrives." |
| 5:20 | Application detail | Profile, licenses, résumé; open the public profile in a new tab; move the stage | "The detail page puts the clinician's profile, licenses and CV in one view. Move the application along as the process advances, or archive it." |
| **6. Interview** | | | |
| 5:50 | Facility, then clinician interviews | Propose three times; switch window and pick one | "To set up an interview, the facility proposes a few times. The clinician picks the one that suits them. No back-and-forth emails." |
| **7. Offer** | | | |
| 6:30 | Facility, then clinician offers | Extend an offer; switch window and accept | "Extend an offer, and the clinician answers it right there. Accepting moves the application to hired." |
| **8. Staying in touch, and the numbers** | | | |
| 7:05 | Messages | A short exchange, both sides | "Throughout, both sides can message each other inside the site." |
| 7:25 | Analytics | The hiring analytics panel; scroll to the postings priced below typical | "And the facility sees how hiring is going: how long roles take to fill, and where applications are in the process. It also lists postings priced below typical." |
| 7:55 | Team | The seats list with roles | "A whole team can share the account, each person with a role that decides what they can change." |
| 8:10 | Home | Back to the home page | "LocumTenens: find the work, fill the role." |

## What is deliberately left out

- **Job alerts and password reset.** Both are built, but nothing delivers the emails or pushes yet,
  so the video would promise something that never arrives. Add them back once delivery exists.
- Marketing and directory pages, news, the facility directory, and the clinician's saved-jobs list
  beyond one click. They are real, but not worth the seconds.
- Anything outside the site itself.
- **Parts of the License Planner that are not built.** The facility-side "licensed or close to it" chip and filter on the
  applicant list, and the clinician's saved plan, have no screen yet. Do not say or imply them.
- **The per-diem reference and the nearby-states table on the pay pages.** Real, but one more thing to explain.

## Open points for rehearsal

- **Pay pages.** Every figure is advertised pay from this site's postings, and the trend history in the seed is invented,
  which is why the page shows a demo-data note (it needs `VITE_DEMO_DATA=true` at build time). Leave the note on screen and
  say "advertised", not "paid". The pay e2e test has never run against a live API, so run through the pages once first.
- **License Planner.** Still marked work in progress in the repo. Use a credential the seed has data for (the capture
  defaults to nurse practitioner with TX and CA held) and read every result off the screen: only "licensed" and "valid here"
  are green; a compact route is "a privilege, not a license" until it is issued.

- Confirm the offer's accept step marks the application as hired on screen, as line 5:25 says.
- Check how long the résumé parse takes; if it is more than a few seconds, cut straight to the
  finished result.
- The seeded facility must have a template and a team of at least two seats for chapters 3 and 8.
