import { mkdirSync, writeFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

// package.json has "type": "module" — no bare `__dirname` here.
const dirname = path.dirname(fileURLToPath(import.meta.url))

/**
 * Runs exactly once, in one process, before any test worker starts (see
 * `playwright.config.ts`'s `globalSetup`). Its only job is computing the
 * dynamic, id-dependent routes `smoke.spec.ts` needs — a job's four-segment SEO
 * URL, a job-location state's landing page, a facility profile, a news article,
 * a clinician's public profile slug, a facility-owned application, and a
 * facility-owned job template — and writing them to a cache file every worker
 * process reads identically.
 *
 * This has to happen exactly once and be shared, not fetched fresh by each
 * worker: `@playwright/test` workers are separate OS processes, each of which
 * imports `routes.ts` on its own, so fetching "the first job in search
 * results" independently per worker used to mean two workers could disagree
 * about which job that was the moment anything else in the suite mutated data
 * concurrently (see `routes.ts`'s own comment on `resolveDynamicRoutes` for
 * the exact failure this caused — "Test not found in the worker process").
 * Resolving once here and caching removes the race entirely: every worker sees
 * the same file.
 */

export const DYNAMIC_ROUTES_CACHE_PATH = path.join(dirname, '.cache', 'dynamic-routes.json')

interface DynamicRoutes {
  /** Every dynamic PUBLIC route resolved below, flattened into one list. */
  publicRoutes: string[]
  /** Needs the facility session — an application this facility owns. */
  facilityApplicationRoute: string | null
  /** Needs the facility session — a job template this facility owns. */
  facilityTemplateRoute: string | null
}

async function computeDynamicRoutes(): Promise<DynamicRoutes> {
  const apiBase = process.env.API_BASE_URL ?? 'http://localhost:6244'
  const api = `${apiBase}/api/v1`
  const publicRoutes: string[] = []
  let facilityApplicationRoute: string | null = null
  let facilityTemplateRoute: string | null = null

  try {
    const search = await fetch(`${api}/jobs/search?pageSize=1`).then((r) => r.json())
    const job = search.items?.[0]
    if (job) {
      publicRoutes.push(`/${job.specialtySlug}-jobs`)
      publicRoutes.push(`/${job.specialtySlug}-jobs/${job.stateSlug}`)
      publicRoutes.push(`/${job.disciplineSlug}-jobs`)
      publicRoutes.push(
        `/${job.specialtySlug}-jobs/${job.disciplineSlug}/${job.stateSlug}/job-${job.referenceId}`,
      )
    }

    const states = await fetch(`${api}/data/state`).then((r) => r.json())
    const state = states.items?.find((x: { isJobLocation: boolean }) => x.isJobLocation)
    if (state) publicRoutes.push(`/locations/${state.slug}`)

    // There is no facility-directory list endpoint (`FacilityPage` itself is
    // reached via `fetchFacilityBySlug`, never a browse-all call). `facilitySlug`
    // is on the job *detail* shape, not the search row (see `types.ts`'s `Job`
    // vs `JobListItem`), so fetch the one job's detail rather than inventing an
    // endpoint the real API doesn't have either.
    if (job) {
      const detail = await fetch(`${api}/jobs/${job.jobId}`).then((r) => r.json())
      if (detail?.facilitySlug) publicRoutes.push(`/facilities/${detail.facilitySlug}`)
    }

    const news = await fetch(`${api}/news?pageSize=1`).then((r) => r.json())
    const article = news.items?.[0]
    if (article?.slug) publicRoutes.push(`/news/${article.slug}`)

    // /lt/{slug} is public content, but the slug itself is only readable from
    // the clinician's own authenticated profile — there is no public "list
    // clinicians" endpoint, deliberately, same as there is no "get clinician by
    // id" one. A throwaway API-level login (not a page sign-in — this route
    // needs no session at all) gets the seeded clinician's slug. Mirrors
    // `smoke/routes.mjs`'s own resolution of the same route.
    const clinicianLogin = await fetch(`${api}/clinician/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: 'clinician1@test.com', password: 'test' }),
    }).then((r) => r.json())
    const clinicianProfile = await fetch(`${api}/clinician/profile`, {
      headers: { Authorization: `Bearer ${clinicianLogin.accessToken}` },
    }).then((r) => r.json())
    if (clinicianProfile?.slug) publicRoutes.push(`/lt/${clinicianProfile.slug}`)

    // A facility-owned application and job template, for
    // `/facility/applications/:applicationId` and `/facility/templates/:templateId`
    // — both gated, so resolved with the same demo facility login the page-level
    // tests sign in as, rather than a second, throwaway account.
    const facilityLogin = await fetch(`${api}/facility-user/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: 'facility1@test.com', password: 'test' }),
    }).then((r) => r.json())
    const facilityAuth = { Authorization: `Bearer ${facilityLogin.accessToken}` }

    const applications = await fetch(`${api}/application?pageSize=1`, { headers: facilityAuth }).then((r) =>
      r.json(),
    )
    const application = applications.items?.[0]
    if (application?.applicationId) {
      facilityApplicationRoute = `/facility/applications/${application.applicationId}`
    }

    const templates = await fetch(`${api}/job-template?pageSize=1`, { headers: facilityAuth }).then((r) => r.json())
    const template = templates.items?.[0]
    if (template?.jobTemplateId) {
      facilityTemplateRoute = `/facility/templates/${template.jobTemplateId}`
    }
  } catch {
    // The API is not up yet — routes.mjs handles the same case by starting it
    // itself; this suite instead assumes a server is already running (see
    // e2e/README.md) and just falls back to fewer dynamic cases.
  }

  return { publicRoutes, facilityApplicationRoute, facilityTemplateRoute }
}

/**
 * Deletes every "Playwright …"-named reference and job posting left on the
 * demo accounts by a previous run. Several specs create these rows and never
 * remove them (`clinician-credentials.spec.ts`'s two referee tests,
 * `job-lifecycle.spec.ts`'s postings) — harmless in isolation, but every real
 * run this suite has had on 2026-09-19 piled up: the demo clinician has a
 * fixed 12-reference cap (`ClinicianCredentialService.MaxReferencesPerClinician`),
 * so a stale 13th "Playwright Referee …" row makes every later
 * `createClinicianReference` call fail outright with "You can name up to 12
 * references" — the add-a-referee dialog stays open and
 * `expect(page.getByText(name)).toBeVisible()` times out, which looks like a
 * flaky UI wait but is really a full inventory. The growing postings list
 * has the same effect one step removed: enough of them and `/facility/jobs`
 * paginates, and a pager button reading "2" collides with the bulk-select
 * count bar's own "2" (see `job-lifecycle.spec.ts`'s "bulk-moving two
 * selected postings" test). Running this before every suite means a run is
 * never worse off than a from-scratch one, whatever the last run left behind.
 */
async function purgeStaleDemoData(): Promise<void> {
  const apiBase = process.env.API_BASE_URL ?? 'http://localhost:6244'
  const api = `${apiBase}/api/v1`
  const isPlaywrightRow = (name: string | null | undefined) => !!name && name.startsWith('Playwright ')

  try {
    const clinicianLogin = await fetch(`${api}/clinician/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: 'clinician1@test.com', password: 'test' }),
    }).then((r) => r.json())
    const clinicianAuth = { Authorization: `Bearer ${clinicianLogin.accessToken}` }

    const references = await fetch(`${api}/clinician-credential/reference`, { headers: clinicianAuth }).then((r) =>
      r.json(),
    )
    for (const reference of references.items ?? []) {
      if (!isPlaywrightRow(reference.name)) continue
      await fetch(`${api}/clinician-credential/reference/${reference.clinicianReferenceId}`, {
        method: 'DELETE',
        headers: clinicianAuth,
      })
    }
  } catch {
    // Same fallback as computeDynamicRoutes: no API yet, nothing to purge.
  }

  try {
    const facilityLogin = await fetch(`${api}/facility-user/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: 'facility1@test.com', password: 'test' }),
    }).then((r) => r.json())
    const facilityAuth = { Authorization: `Bearer ${facilityLogin.accessToken}` }

    // No statusFilter: `jobs/mine`'s own default is every status except
    // deleted (see `JobsController.GetMine`'s summary), and a
    // paused/filled/draft leftover still counts toward pagination just as
    // much as a published one.
    const mine = await fetch(`${api}/jobs/mine?pageSize=200`, { headers: facilityAuth }).then((r) => r.json())
    for (const job of mine.items ?? []) {
      if (!isPlaywrightRow(job.title)) continue
      await fetch(`${api}/jobs/${job.jobId}`, { method: 'DELETE', headers: facilityAuth })
    }
  } catch {
    // Same fallback as computeDynamicRoutes: no API yet, nothing to purge.
  }
}

export default async function globalSetup() {
  await purgeStaleDemoData()
  const routes = await computeDynamicRoutes()
  mkdirSync(path.dirname(DYNAMIC_ROUTES_CACHE_PATH), { recursive: true })
  writeFileSync(DYNAMIC_ROUTES_CACHE_PATH, JSON.stringify(routes))
}
