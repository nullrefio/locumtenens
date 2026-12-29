/**
 * Route smoke test.
 *
 * Loads every route the router defines, in a real browser, and asserts three things per page:
 * it renders, it has exactly one <h1>, and nothing threw. That is a deliberately low bar — this
 * is not a test suite, it is the check that catches the class of breakage a type-checker cannot
 * see: a route that renders nothing, a null dereference on a field the API stopped sending, a
 * component that throws only once real data reaches it.
 *
 * The single-h1 rule is doing double duty. It is the accessibility requirement, and it is also
 * the cheapest possible proof that the page rendered its own content rather than a shell, an
 * error boundary, or a redirect to somewhere else.
 *
 * Requires the real Nullref.LocumTenens.WebsiteApi to already be running (seeded with its demo
 * dataset) at API_PORT, and starts Vite itself if it is not already up.
 *
 *   npm run smoke                 # starts Vite itself, then tears it down
 *   npm run smoke -- --keep       # leaves it running (useful when iterating)
 *   SMOKE_BASE=http://localhost:5684 npm run smoke   # use servers you already have up
 *
 * Requires Playwright's Chromium. If it is missing the script says so and exits 1 rather than
 * failing with a stack trace about a module id.
 */
import { spawn } from 'node:child_process'
import { setTimeout as sleep } from 'node:timers/promises'

const API_PORT = Number(process.env.API_PORT ?? 6244)
const WEB_PORT = Number(process.env.SMOKE_PORT ?? 5684)
const BASE = process.env.SMOKE_BASE ?? `http://127.0.0.1:${WEB_PORT}`
const KEEP = process.argv.includes('--keep')

/**
 * The routes, in the order a person would meet them.
 *
 * `auth` says which session the route needs; the runner signs in once per session type rather
 * than per page. Routes with a `:param` are listed with a concrete value resolved from the API at
 * run time — a hard-coded id would rot the first time the seeder changes.
 */
const PUBLIC_ROUTES = [
  '/',
  '/jobs',
  '/jobs?search=hospitalist',
  '/specialties',
  '/professions',
  '/locations',
  '/facilities',
  '/pay',
  '/market',
  '/market/texas',
  '/pay/calculator',
  '/pay/nurse-practitioner',
  '/pay/nurse-practitioner/texas',
  '/news',
  '/employers',
  '/about',
  '/walkthrough',
  '/contact',
  '/privacy',
  '/terms',
  '/sitemap',
  // License Planner (tool, one credential, one credential in one state).
  '/licensing',
  '/licensing/nurse-practitioner',
  '/licensing/nurse-practitioner/texas',
  '/clinician/forgot-password',
  '/clinician/reset-password',
  '/facility/forgot-password',
  '/facility/reset-password',
  // The seat-invitation link — the reset page redeeming its token through the route that
  // also activates the seat. Anonymous, fixture-free (see PasswordPages.tsx).
  '/facility/reset-password?invitation=1',
  '/locum-agency',
  '/locum-agency/emergency-medicine',
  '/locum-agency/hospital-medicine',
  '/online-experience',
  '/career-center',
  '/advanced-practitioners',
  '/residents',
  '/facilities/solution-suite',
  '/facilities/solution-suite/physician-staffing',
  '/facilities/solution-suite/consultative-services',
  '/about-us/senior-leadership',
  '/about-us/partner-companies',
  '/about-us/awards-recognition',
  '/clinician/login',
  '/clinician/register',
  '/facility/login',
  '/facility/register',
]

const CLINICIAN_ROUTES = [
  '/clinician',
  '/clinician/applications',
  '/clinician/interviews',
  '/clinician/offers',
  '/clinician/saved',
  '/clinician/alerts',
  '/clinician/resume',
  '/clinician/credentials',
  '/clinician/messages',
  '/clinician/account',
]

const FACILITY_ROUTES = [
  '/facility',
  '/facility/applications',
  '/facility/jobs',
  '/facility/jobs/new',
  '/facility/templates',
  '/facility/templates/new',
  '/facility/analytics',
  // The analytics window lives in the query string — a second, distinct render
  // path from the default ninety days (see AnalyticsPage.tsx).
  '/facility/analytics?from=2026-01-01&to=2026-03-31',
  '/facility/messages',
  '/facility/account',
]

let chromium
try {
  ;({ chromium } = await import('playwright'))
} catch {
  console.error(
    'The route smoke test needs Playwright.\n' +
      '  npm i -D playwright && npx playwright install chromium',
  )
  process.exit(1)
}

// --------------------------------------------------------------------------------- servers

const children = []

function start(command, args, label) {
  const child = spawn(command, args, { stdio: 'ignore', shell: process.platform === 'win32' })
  child.on('error', (err) => console.error(`${label} failed to start: ${err.message}`))
  children.push(child)
  return child
}

async function waitFor(url, label, timeoutMs = 30000) {
  const deadline = Date.now() + timeoutMs
  while (Date.now() < deadline) {
    try {
      const res = await fetch(url)
      if (res.ok) return true
    } catch {
      // Not up yet.
    }
    await sleep(300)
  }
  throw new Error(`${label} did not come up at ${url} within ${timeoutMs / 1000}s`)
}

function stopServers() {
  if (KEEP) return
  for (const child of children) {
    try {
      child.kill()
    } catch {
      // Already gone.
    }
  }
}

async function ensureServers() {
  // Reuse whatever is already running.
  const webUp = await fetch(BASE)
    .then((r) => r.ok)
    .catch(() => false)

  if (webUp) {
    console.log(`Using the servers already running at ${BASE}`)
    return
  }

  const apiUp = await fetch(`http://127.0.0.1:${API_PORT}/api/v1/data/state`)
    .then((r) => r.ok)
    .catch(() => false)

  if (!apiUp) {
    throw new Error(
      `No API is reachable at http://127.0.0.1:${API_PORT}. Start Nullref.LocumTenens.WebsiteApi first.`,
    )
  }

  start('npx', ['vite', '--port', String(WEB_PORT), '--strictPort'], 'Vite')
  await waitFor(BASE, 'Vite dev server')
}

// ----------------------------------------------------------------------------------- run

/**
 * Resolves the routes that need a real id — a job detail URL, a facility page — from the API
 * rather than hard-coding one, so the list survives a reseed.
 */
async function resolveDynamicRoutes() {
  const api = `http://127.0.0.1:${API_PORT}/api/v1`
  const routes = []

  try {
    const search = await fetch(`${api}/jobs/search?pageSize=1`).then((r) => r.json())
    const job = search.items?.[0]
    if (job) {
      routes.push(`/${job.specialtySlug}-jobs`)
      routes.push(`/${job.specialtySlug}-jobs/${job.stateSlug}`)
      routes.push(`/${job.disciplineSlug}-jobs`)
      routes.push(
        `/${job.specialtySlug}-jobs/${job.disciplineSlug}/${job.stateSlug}/job-${job.referenceId}`,
      )
    }

    const states = await fetch(`${api}/data/state`).then((r) => r.json())
    const state = states.items?.find((x) => x.isJobLocation)
    if (state) routes.push(`/locations/${state.slug}`)

    // /lt/{slug} is public content, but the slug itself is only readable from the clinician's
    // own authenticated profile — there is no public "list clinicians" endpoint, deliberately,
    // same as there is no "get clinician by id" one. A throwaway API-level login (not a page
    // sign-in — this route needs no session at all) gets the seeded clinician's slug.
    const login = await fetch(`${api}/clinician/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: 'clinician1@test.com', password: 'test' }),
    }).then((r) => r.json())
    const clinicianProfile = await fetch(`${api}/clinician/profile`, {
      headers: { Authorization: `Bearer ${login.accessToken}` },
    }).then((r) => r.json())
    if (clinicianProfile?.slug) routes.push(`/lt/${clinicianProfile.slug}`)
  } catch (err) {
    console.error(`Could not resolve dynamic routes from the API: ${err.message}`)
  }

  return routes
}

/**
 * A facility-owned job template, for `/facility/templates/:templateId` and
 * `/facility/jobs/new?template=:id`. There may not be one in a freshly seeded database — rather
 * than skip the route silently (a gated route that quietly never gets checked is worse than one
 * that fails loudly), create one through `POST /job-template` the way `flows.mjs` creates its own
 * fixtures, and say so.
 */
async function resolveFacilityTemplateRoutes() {
  const api = `http://127.0.0.1:${API_PORT}/api/v1`
  try {
    const login = await fetch(`${api}/facility-user/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: 'facility1@test.com', password: 'test' }),
    }).then((r) => r.json())
    const auth = { Authorization: `Bearer ${login.accessToken}` }

    let templates = await fetch(`${api}/job-template?pageSize=1`, { headers: auth }).then((r) => r.json())
    let template = templates.items?.[0]

    if (!template) {
      console.warn('No job template on the seeded facility — creating a throwaway one for this run.')
      const specialties = await fetch(`${api}/data/specialty?pageSize=1`).then((r) => r.json())
      const jobTypes = await fetch(`${api}/data/job-type?pageSize=1`).then((r) => r.json())
      template = await fetch(`${api}/job-template`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', ...auth },
        body: JSON.stringify({
          name: 'Smoke test template',
          title: 'Smoke test posting',
          specialtyId: specialties.items?.[0]?.specialtyId,
          jobTypeId: jobTypes.items?.[0]?.jobTypeId,
        }),
      }).then((r) => r.json())
    }

    if (!template?.jobTemplateId) {
      console.warn('Could not resolve or create a facility job template — skipping its two routes.')
      return []
    }

    return [`/facility/templates/${template.jobTemplateId}`, `/facility/jobs/new?template=${template.jobTemplateId}`]
  } catch (err) {
    console.error(`Could not resolve the facility template routes: ${err.message}`)
    return []
  }
}

let failures = 0

async function check(page, path, label) {
  const errors = []
  const onError = (err) => errors.push(String(err))
  page.on('pageerror', onError)

  try {
    const response = await page.goto(`${BASE}${path}`, { waitUntil: 'networkidle', timeout: 30000 })
    await page.waitForTimeout(400)

    const status = response?.status() ?? 0
    const headings = await page.locator('h1').allTextContents()
    const isNotFound = await page.locator('text=Page not found').count()

    const problems = []
    if (status >= 400) problems.push(`HTTP ${status}`)
    if (headings.length === 0) problems.push('no <h1>')
    if (headings.length > 1) problems.push(`${headings.length} <h1> elements`)
    if (isNotFound > 0) problems.push('rendered the 404 page')
    if (errors.length > 0) problems.push(`page error: ${errors[0]}`)

    // A gated route that bounced to its login page still renders an h1 and still returns 200, so
    // without this the whole authenticated half of the run passes while checking nothing. Compare
    // the landing URL, not the heading — a login screen is a legitimate page, just not this one.
    const landed = new URL(page.url()).pathname
    if (label !== 'public' && landed.endsWith('/login')) {
      problems.push(`redirected to ${landed} — the session was not applied`)
    }

    if (problems.length > 0) {
      failures++
      console.log(`FAIL  ${label.padEnd(8)} ${path}\n        ${problems.join('; ')}`)
    } else {
      console.log(`ok    ${label.padEnd(8)} ${path}  —  ${headings[0].slice(0, 48)}`)
    }
  } catch (err) {
    failures++
    console.log(`FAIL  ${label.padEnd(8)} ${path}\n        ${err.message}`)
  } finally {
    page.off('pageerror', onError)
  }
}

async function signIn(page, kind, email) {
  await page.goto(`${BASE}/${kind}/login`, { waitUntil: 'networkidle' })
  await page.fill('input[type=email]', email)
  await page.fill('input[type=password]', 'test')
  await page.click('button[type=submit]')

  // Wait to leave the login page, not to arrive somewhere under /{kind} — /{kind}/login is
  // itself under /{kind}, so matching on the area would return instantly and every
  // authenticated route after this would quietly be checked while signed out.
  await page.waitForURL((url) => !url.pathname.endsWith('/login'), { timeout: 15000 })

  const session = await page.evaluate(() => localStorage.getItem('locumtenens.session'))
  if (!session) throw new Error(`Sign-in as ${email} left no session in localStorage`)
}

async function main() {
  await ensureServers()

  const browser = await chromium.launch({
    executablePath: process.env.PLAYWRIGHT_CHROMIUM_PATH || undefined,
  })
  const context = await browser.newContext({ viewport: { width: 1440, height: 900 } })
  const page = await context.newPage()

  const dynamicRoutes = await resolveDynamicRoutes()

  for (const path of [...PUBLIC_ROUTES, ...dynamicRoutes]) {
    await check(page, path, 'public')
  }

  await context.clearCookies()
  await page.evaluate(() => localStorage.clear()).catch(() => {})
  await signIn(page, 'clinician', 'clinician1@test.com')
  for (const path of CLINICIAN_ROUTES) await check(page, path, 'clinician')

  await page.evaluate(() => localStorage.clear()).catch(() => {})
  await signIn(page, 'facility', 'facility1@test.com')
  const facilityTemplateRoutes = await resolveFacilityTemplateRoutes()
  for (const path of [...FACILITY_ROUTES, ...facilityTemplateRoutes]) await check(page, path, 'facility')

  // Dark mode on one content-heavy page, because a missing token shows up as unreadable text
  // rather than as an error anywhere else.
  await page.evaluate(() => localStorage.setItem('locumtenens.theme', 'dark'))
  await check(page, '/facility/jobs', 'dark')

  await browser.close()

  const total =
    PUBLIC_ROUTES.length +
    dynamicRoutes.length +
    CLINICIAN_ROUTES.length +
    FACILITY_ROUTES.length +
    facilityTemplateRoutes.length +
    1

  console.log(
    failures === 0
      ? `\nAll ${total} routes rendered.`
      : `\n${failures} of ${total} routes failed.`,
  )

  return failures === 0 ? 0 : 1
}

let exitCode = 1
try {
  exitCode = await main()
} catch (err) {
  console.error(err)
} finally {
  stopServers()
}

process.exit(exitCode)
