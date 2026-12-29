# HireHub add-on — script (about 3 minutes 30)

Optional. A separate piece for audiences who use HireHub as their applicant tracking system. It
picks up where `script-site.md` leaves off and can be dropped, or shown on its own after a one-line
recap. Narration is about 430 words at 130 words a minute.

As with the site script, the lines were written from the source rather than from watching it run:
**read each against the live screens at rehearsal.**

## Choose the environment first

| | Local (your machine) | The live site (locumtenens.cc) |
|---|---|---|
| Works today | Yes, with the API, site and HireHub all running | Only if the build with the HireHub tab and automatic syncing has been deployed; not confirmed |
| Where it sends | Local HireHub (`http://localhost:56190`) | `https://integration.hirehub.cc` unless `Hirehub__BaseUrl` is changed, which is HireHub's **production** host |
| Risk | None | The first sync sends the seeded users and jobs into that HireHub company, and HireHub **emails every new user** (the seed's `@test.com` addresses) |
| Automatic sync | 2 minutes in Development | 15 minutes unless `HIREHUB_AUTO_SYNC_MINUTES` is set in the server's `.env` |

Recommendation: record against a local or staging copy. Use the live site only with a throwaway
HireHub company, a mail sink, and the interval set to 1 for the day. The Admin > HireHub tab is for
site admins; `facility1@test.com` is the seeded one.

## Setup

- A HireHub integration client and a `hh_...` token (HireHub: Admin > Integrations). Keep the token
  off screen: paste it with the field masked, never from a visible file.
- Seeded data present, and a second job ready to publish (or a clinician ready to apply) for the
  automatic-sync moment.
- **Run one manual sync before recording** if you want the automatic run to appear: automatic
  syncing never starts the first one. Do the on-camera sync with *Send everything again* ticked, or
  use a fresh database so the first on-camera sync really is the first.
- Two windows, the site and HireHub, both signed in.

## Script

| Time | Screen | On screen | Narration |
|---|---|---|---|
| 0:00 | Site, facility window | A short flash of the applications list | "Many facilities run their hiring in an applicant tracking system. LocumTenens connects to HireHub, so the jobs and applicants on the board show up where recruiters already work." |
| **1. Connect** | | | |
| 0:20 | Admin > HireHub | The Connection card; paste the token (masked), Save | "A site administrator connects it once. The token is stored encrypted and is never shown again, only its last four characters." |
| 0:45 | Admin > HireHub | Press Test connection; the green "Connected as ..." line | "One click confirms HireHub accepts it." |
| **2. First sync** | | | |
| 1:00 | Admin > HireHub | Press Sync; confirm; the four progress bars fill | "Sync sends users first, then clinicians, jobs and applications, in that order, so everything points at something HireHub already has. It runs in the background and can be repeated safely: records already sent are updated, never duplicated." |
| **3. In HireHub** | | | |
| 1:40 | HireHub, jobs | The job, with the link back to its LocumTenens page | "The job arrives with its pay, dates and location, and a link back to the posting." |
| 1:55 | HireHub, candidate | The candidate and their CV attached | "The clinician arrives as a candidate, with their CV." |
| 2:10 | HireHub, application | The application with licensed states, board status, years of experience | "And the application carries what a recruiter needs to screen: licensed states, board status, specialty, experience." |
| **4. It keeps itself current** | | | |
| 2:30 | Site, then Admin > HireHub | Clinician applies to a new job; switch to the tab, wait for a new run marked "automatically" | "From then on nobody needs to press anything. Changes go across on their own, a few minutes after they happen. This run was not started by anyone." |
| 3:00 | HireHub | The new application is there | "And there it is." |
| **5. Close** | | | |
| 3:10 | Admin > HireHub | The earlier-syncs list | "Every run is listed, with what was sent and anything HireHub refused." |
| 3:20 | Admin > HireHub | The switch "Integration switched on" | "And a switch stops all sending without removing the connection." |

## What stays out, and why

- **Never sent:** DEA, Medicaid, FCVS and visa details, passwords, draft jobs, and invitations not yet
  accepted. Worth one spoken line if the audience is compliance-minded; not included above to keep
  the pace.
- **Nothing comes back from HireHub yet.** Do not imply a candidate hired in HireHub updates the
  site. The narration only claims what is built: board to HireHub, one way.
- A new user in HireHub is emailed a set-password link by HireHub itself; the site cannot stop that.

## Open points for rehearsal

- Check the exact wording of the Test result and the confirm dialog against the live screen.
- Confirm where HireHub shows an application's supplemental answers.
- Time the wait for the automatic run: at a 2-minute interval, plan to cut or speed it up in the edit.
