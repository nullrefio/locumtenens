<div align="center">

# LocumTenens

**Every job shows the pay, the dates and the facility before you click.**

A two-sided job board for locum tenens and permanent medical staffing:<br>
facilities post assignments, clinicians search, apply and get hired.

Designed and built by **Chris Davis**.

![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![React](https://img.shields.io/badge/React-18-61DAFB?logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-5-3178C6?logo=typescript&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)
![License](https://img.shields.io/badge/license-PolyForm%20Noncommercial-orange)

<img src="documentation/readme/home.png" width="820" alt="LocumTenens home page with job search, open position counts and featured assignments">

</div>

> **A demonstration project.** This is a mock site that shows what a locum tenens job board could be.
> Its company, people, awards, news, facilities, clinicians, jobs and pay figures are made up.

---

## The problem

Staffing sites often hide the pay, send you to a generic search page from a specialty page, and put a
recruiter between you and the facility. Here the URL **is** the filter: `/{specialty}-jobs/{state}`
opens straight onto matching jobs, and each one states its rate, dates, schedule and facility.

## Screenshots

### For clinicians

| Search | Job detail |
|---|---|
| <img src="documentation/readme/search.png" alt="Job search with filters and pay on every result"> | <img src="documentation/readme/job-detail.png" alt="Job page with compensation, schedule and apply button"> |
| **Dashboard** | **License planner** |
| <img src="documentation/readme/clinician-dashboard.png" alt="Clinician dashboard with applications, interviews and offers"> | <img src="documentation/readme/license-planner.png" alt="State tile map showing where a nurse practitioner can work"> |

### For facilities

| Dashboard | Applicant board |
|---|---|
| <img src="documentation/readme/facility-dashboard.png" alt="Facility dashboard with latest applicants and pipeline"> | <img src="documentation/readme/applicant-board.png" alt="Applicant board with five hiring stages"> |
| **Applicant record** | **Messaging** |
| <img src="documentation/readme/applicant-detail.png" alt="Applicant profile with licenses, interviews and offers"> | <img src="documentation/readme/messages.png" alt="Message threads between a facility and clinicians"> |

### Pay data

<img src="documentation/readme/pay.png" width="820" alt="Typical advertised pay for a specialty, with the weekly median over time">

## What it does

**Clinicians**
- Search by specialty, credential, state, pay, duration and distance, with a shareable page for each.
- Apply in one step, then follow each application through interviews and offers.
- Upload a CV once; it is parsed into work history, training, licenses and references.
- Save jobs and searches, get job alerts, and message facilities directly.
- See where you can work next, including interstate compact routes, and compare pay by market.

**Facilities**
- Post jobs from scratch, from a template or by duplicating an earlier one.
- Move applicants across a five-stage board: New, Reviewed, Interviewing, Offer, Hired.
- Propose interview times, draft offers and keep private notes.
- Add team seats and read hiring analytics.
- Check whether a rate is low, typical or high before posting it.

**Also in the box**
- Real public market data (wages, shortage areas, hospital contract-labor spend) on `/market`.
- [NPI registry lookup](#npi-data-registry-lookup), and an optional [push to HireHub](#hirehub-hand-the-hiring-pipeline-to-an-applicant-tracking-system).

The full feature tour is [documentation/index.html](documentation/index.html), a 39-page walkthrough
(download the repository and open it in a browser).

## Run it locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js](https://nodejs.org) 22 or
later, and PostgreSQL 16 (the commands below use Docker).

> **Private dependency.** The shared `Nullref.*` libraries come from <https://nuget.nullref.io>, except the
> `Nullref.Docuparse.*` résumé-parsing library, which is private and not distributed. `src/nuget.config`
> expects it in a local folder, so **without access to it the solution does not restore or build**.

**1. Start a database**

```powershell
docker run -d --name locumtenens-db -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=locumtenens -p 5432:5432 postgres:16-alpine
```

**2. Point the apps at it** (in the terminal you use for steps 3 to 5)

```powershell
$env:ConnectionStrings__Default = "Host=localhost;Database=locumtenens;Username=postgres;Password=postgres"
```

**3. Create the schema**

```powershell
dotnet run --project src/Nullref.LocumTenens.DataStorage.Migrations
```

**4. Load the demo data** (about a minute; it **deletes** existing data in that database first)

```powershell
dotnet run --project src/Nullref.LocumTenens.MockData.TestHarness
```

**5. Start the API** (Swagger at <http://localhost:6244/api/swagger>)

```powershell
dotnet run --project src/Nullref.LocumTenens.WebsiteApi
```

**6. Start the website** in a second terminal, then open <http://localhost:5684>

```powershell
cd src/Nullref.LocumTenens.Website; npm ci; npm run dev
```

### Sign in

| Role | Email | Password |
|---|---|---|
| Clinician | `clinician1@test.com` to `clinician120@test.com` | `test` |
| Facility | `facility1@test.com`, `facility2@test.com`, … | `test` |

`facility1@test.com` is also the site administrator. These accounts exist only in seeded demo data.

### Optional services

The site runs without these. Set them in configuration to switch features on.

| Setting | Used for |
|---|---|
| `GeoLocation__BaseUrl` | Geocoding jobs and searching within a distance |
| `NpiData__BaseUrl` | NPI registry checks and supply briefs (defaults to `https://npidata.cc`) |
| `Hirehub__Enabled`, `Hirehub__ApiToken` | Sending jobs and candidates to HireHub |

## Integrations

Both are server-side only (the browser never calls either service), and the site works without them.

### HireHub: hand the hiring pipeline to an applicant tracking system

<table>
<tr>
<td width="88" align="center"><a href="https://github.com/nullrefio/hirehub"><img src="https://github.com/nullrefio/hirehub/raw/main/src/Nullref.HireHub.Website/public/brand/hirehub-mark.svg" width="64" height="64" alt="HireHub logo"></a></td>
<td><strong><a href="https://github.com/nullrefio/hirehub">HireHub on GitHub</a></strong><br>The applicant tracking platform this site can hand its hiring pipeline to.</td>
</tr>
</table>

A facility can push its jobs, candidates and applications to HireHub and have recruiters work them there.

```mermaid
flowchart LR
    Admin["Admin > HireHub<br/>Sync button or schedule"] --> Queue["Queued sync run"]
    Queue --> Worker["Background worker"]
    Worker --> Api["HireHub<br/>Integration API"]
```

| On this site | Becomes in HireHub | What goes across |
|---|---|---|
| Facility team members | Users | Role and facility |
| Clinicians | Candidates | Name, email, phone, and the CV (PDF, DOC or DOCX up to 10 MB) |
| Jobs | Jobs | Title, location, specialty, dates, pay and description, with a link back. Drafts are never sent |
| Applications | Applications | Cover letter, source and a professional summary (credential, specialty, experience, NPI, licensed states) |

Private facility notes, interviews, offers and pipeline stages stay here. So do passwords and DEA,
Medicaid and visa details. A sync is safe to repeat, and a HireHub outage never blocks a save on the site.

**To switch it on**

1. In HireHub, create an integration client and copy its API token (`hh_...`).
2. Point the API at your HireHub integration host with `Hirehub__BaseUrl`, and set `Hirehub__SiteBaseUrl`
   to your site's address so the links back are right.
3. Sign in as a site administrator, open **Admin > HireHub**, save the token, turn the integration on,
   test the connection and press **Sync**. The token is stored encrypted and never sent back to the browser.

After the first sync, changes are sent every 15 minutes (`Hirehub__AutoSyncIntervalMinutes`, 0 turns that off).

> A sync creates a HireHub account for every active team member, and HireHub emails each new one a
> set-password link. Try it with test data first. The integration is covered by tests against a faked
> client and has not yet been verified against a live HireHub.

---

### NPI data: registry lookup

<table>
<tr>
<td><strong><a href="https://github.com/nullrefio/npi">NpiData on GitHub</a></strong><br>The API and site behind the registry lookup, live at <a href="https://npidata.cc">npidata.cc</a>.</td>
</tr>
</table>

The NpiData API serves the public US National Provider Identifier registry.

| Where | What you get |
|---|---|
| Clinician account | An optional check of NPI number and last name against the registry |
| Applicant record | The result as a status only: matched, not matched or not checked |
| Pay pages | How many NPI holders a specialty has in each state, per 100,000 people, beside the postings |
| Admin > Buyer targets | Hospitals and nursing homes in a market, with registry employer data |

The check is not a license or credential verification. It confirms that the NPI exists and carries that
surname. If the registry is unreachable nobody is marked as "not matched": the status is left as it was,
and pages show the last stored figures. A background worker refreshes them.

It is on by default against `https://npidata.cc`. Use `NpiData__BaseUrl` to point somewhere else, and
`NpiData__WorkerEnabled=false` to stop the background refresh.

## How it is built

```mermaid
flowchart LR
    Web["Website<br/>React + Vite"] --> Api["WebsiteApi<br/>ASP.NET Core"]
    Api --> Core["Services<br/>MediatR / CQRS"]
    Core --> Data["DataStorage<br/>EF Core"]
    Data --> Db[(PostgreSQL)]
    Core --> Ats["HireHub integration"]
```

The API contract is generated from the running API and checked by a test, so the website cannot drift
from it unnoticed.

```powershell
dotnet test src/LocumTenens.slnx
```

```powershell
cd src/Nullref.LocumTenens.Website; npm run verify
```

## Documentation

| Where | What |
|---|---|
| [documentation/tech-docs](documentation/tech-docs/index.html) | Architecture, data model, API, security, testing and known gaps (open in a browser) |
| [src/AGENTS.md](src/AGENTS.md) | Working rules: build commands, conventions, database and migration rules |
| [documentation/index.html](documentation/index.html) | The platform tour, without the technical detail |

Deployment scripts are specific to one private server and are not part of the repository.

## License

Copyright (c) 2026 Chris Davis. Free for noncommercial use under the
[PolyForm Noncommercial License 1.0.0](LICENSE). For commercial use, get in touch.
