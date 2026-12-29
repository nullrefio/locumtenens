// Screenshot capture for the LocumTenens platform tour document.
// Drives a headless Edge/Chrome against the local dev server and writes PNGs
// into documentation/shots/. Read-only in intent: it signs in as seeded demo
// accounts and navigates. It picks whichever seeded clinician/facility account
// actually has data (applications, saved jobs, postings) rather than assuming
// a specific account number, since the seeder assigns activity pseudo-randomly.
// Opening a facility's applicant does stamp it "viewed" (New -> Reviewed), which
// is the API behaving normally on a read.
import { chromium } from 'playwright-core'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const HERE = path.dirname(fileURLToPath(import.meta.url))
const BASE = process.env.LT_BASE || 'http://localhost:5684'
const OUT = path.resolve(process.env.LT_OUT || path.join(HERE, '..', 'shots'))
fs.mkdirSync(OUT, { recursive: true })

const PW = 'test'
const STORAGE_KEY = 'locumtenens.session'

const log = (...a) => console.log(...a)
let failures = 0

async function launch() {
  const tries = [
    { channel: 'msedge' },
    { channel: 'chrome' },
    { executablePath: 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe' },
    { executablePath: 'C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe' },
    { executablePath: 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe' },
    { executablePath: 'C:\\Program Files (x86)\\Google\\Chrome\\Application\\chrome.exe' },
  ]
  for (const t of tries) {
    try {
      const b = await chromium.launch({ ...t, headless: true, args: ['--force-color-profile=srgb', '--hide-scrollbars'] })
      log('launched with', JSON.stringify(t))
      return b
    } catch (e) { /* try the next one */ }
  }
  throw new Error('No Edge or Chrome found. Install one, or set an executablePath in capture.mjs.')
}

// ------------------------------------------------------------------ API helpers
async function apiLogin(page, kind, email) {
  const url = kind === 'clinician' ? '/api/v1/clinician/login' : '/api/v1/facility-user/login'
  return page.evaluate(async ([url, email, pw]) => {
    const r = await fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ email, password: pw }) })
    if (!r.ok) return null
    return r.json()
  }, [url, email, PW])
}

async function apiGet(page, url, token) {
  return page.evaluate(async ([url, token]) => {
    const r = await fetch(url, { headers: token ? { Authorization: 'Bearer ' + token } : {} })
    if (!r.ok) return null
    return r.json()
  }, [url, token])
}

// Signs in via the API only (no UI), and stashes the session the same shape
// auth.tsx expects in localStorage, so a following page.goto() is already
// authenticated. Returns { token, result } or null.
async function apiSignInAndStash(page, kind, email, displayName) {
  const result = await apiLogin(page, kind, email)
  if (!result || !result.accessToken) return null
  await page.evaluate(([key, result, kind, displayName]) => {
    const session = {
      token: result.accessToken,
      userType: kind,
      userId: result.userId || result.id || '',
      expiresAtUtc: result.expiresAtUtc || new Date(Date.now() + 3600_000).toISOString(),
      displayName: displayName || email,
    }
    window.localStorage.setItem(key, JSON.stringify(session))
  }, [STORAGE_KEY, result, kind, displayName])
  return result
}

// Finds the first seeded account (starting at #1) whose data looks worth
// screenshotting. `probe(token)` returns a truthy "score" if the account is good.
async function pickAccount(page, kind, prefix, max, probe) {
  for (let i = 1; i <= max; i++) {
    const email = `${prefix}${i}@test.com`
    const result = await apiLogin(page, kind, email)
    if (!result || !result.accessToken) continue
    const score = await probe(result.accessToken)
    if (score) {
      log(`  using ${email} (${kind}) - ${score}`)
      return { email, result }
    }
  }
  log(`  WARNING: no ${kind} account 1..${max} scored - falling back to ${prefix}1@test.com`)
  const email = `${prefix}1@test.com`
  return { email, result: await apiLogin(page, kind, email) }
}

async function logout(page) {
  await page.evaluate((key) => window.localStorage.removeItem(key), STORAGE_KEY)
  await page.goto(`${BASE}/`, { waitUntil: 'domcontentloaded' })
  await page.waitForTimeout(500)
}

// Signs in and stashes the session, then navigates to homePath and verifies the
// app actually treated it as logged in (didn't bounce to the login screen). This
// used to fail silently - apiSignInAndStash could return null (bad credentials,
// API shape mismatch, etc.) and the caller would carry on regardless, capturing
// a full set of login-screen screenshots with no indication anything was wrong.
// Now a failed sign-in aborts the run instead of quietly producing bad shots.
async function loginAndGoto(page, kind, email, homePath, loginPath) {
  const auth = await apiSignInAndStash(page, kind, email, email)
  if (!auth) {
    throw new Error(`[${kind}] sign-in failed for ${email} - check the API is reachable on ${BASE} and the seeded credentials are valid`)
  }
  await page.goto(BASE + homePath, { waitUntil: 'domcontentloaded' })
  await settle(page, 1200)
  if (page.url().includes(loginPath)) {
    throw new Error(`[${kind}] navigated to ${homePath} but landed on the login screen (${page.url()}) - the stashed session was not accepted`)
  }
  return auth
}

async function settle(page, ms) {
  try { await page.waitForLoadState('networkidle', { timeout: 12000 }) } catch { /* long-poll pages */ }
  await page.waitForTimeout(ms)
  // Freeze shimmer skeletons and any bobbing animation so shots are deterministic.
  await page.evaluate(() => {
    const s = document.createElement('style')
    s.textContent = '*,*::before,*::after{animation-play-state:paused!important;transition:none!important}'
    document.head.appendChild(s)
  }).catch(() => {})
}

// scrollFrac is a 0..1 fraction of the page's total scrollable height - robust
// to layout changes, unlike a hardcoded pixel offset.
async function shot(page, name, opts = {}) {
  const { url = null, w = 1440, h = 900, wait = 1500, scrollFrac = null, scrollTo = null, before = null } = opts
  try {
    await page.setViewportSize({ width: w, height: h })
    if (url) await page.goto(BASE + url, { waitUntil: 'domcontentloaded', timeout: 45000 })
    await settle(page, wait)
    if (before) { await before(page); await page.waitForTimeout(900) }
    if (scrollFrac != null) {
      await page.evaluate((f) => {
        const max = document.documentElement.scrollHeight - window.innerHeight
        window.scrollTo(0, Math.max(0, max * f))
      }, scrollFrac)
      await page.waitForTimeout(700)
    } else if (scrollTo != null) {
      if (typeof scrollTo === 'number') await page.evaluate((y) => window.scrollTo(0, y), scrollTo)
      else await page.evaluate((sel) => { const el = document.querySelector(sel); if (el) window.scrollTo(0, el.getBoundingClientRect().top + window.scrollY - 24) }, scrollTo)
      await page.waitForTimeout(700)
    }
    await page.screenshot({ path: path.join(OUT, name + '.png') })
    log('  ok  ', name)
  } catch (e) {
    failures++
    log('  FAIL', name, '-', e.message.split('\n')[0])
  }
}

// Clicks the first matching link/button and waits for navigation, returning
// true on success. Used instead of guessing a URL for a detail page.
async function clickThrough(page, selector, waitMs = 2400) {
  try {
    await page.locator(selector).first().click({ timeout: 5000 })
    await page.waitForTimeout(waitMs)
    await settle(page, 600)
    return true
  } catch (e) {
    log('  (click-through failed:', selector, '-', e.message.split('\n')[0], ')')
    return false
  }
}

const browser = await launch()
const ctx = await browser.newContext({ viewport: { width: 1440, height: 900 }, deviceScaleFactor: 2, colorScheme: 'light' })
const page = await ctx.newPage()
await page.goto(BASE + '/', { waitUntil: 'domcontentloaded' })

// ---------------------------------------------------------------- public site
log('\n[public]')
await settle(page, 1500)

const search = await apiGet(page, '/api/v1/jobs/search?pageNumber=1&pageSize=6&order=posteddate,desc')
const someJob = search && search.items && search.items[0]
log('  sample job:', someJob ? someJob.referenceId : '(none)')

await shot(page, 'pub-home-hero', { url: '/', h: 940 })
await shot(page, 'pub-home-specialties', { scrollFrac: 0.22, h: 940 })
await shot(page, 'pub-home-jobs', { scrollFrac: 0.45, h: 940 })
await shot(page, 'pub-home-howitworks', { scrollFrac: 0.75, h: 940 })

await shot(page, 'pub-search', { url: '/jobs', h: 1080, wait: 2400 })
await shot(page, 'pub-search-scrolled', { scrollFrac: 0.3, h: 1080 })

await shot(page, 'pub-specialties', { url: '/specialties', h: 1080, wait: 2000 })
await shot(page, 'pub-professions', { url: '/professions', h: 940, wait: 2000 })
await shot(page, 'pub-locations', { url: '/locations', h: 1080, wait: 2000 })
if (someJob && someJob.stateSlug) {
  await shot(page, 'pub-location-state', { url: `/locations/${someJob.stateSlug}`, h: 1080, wait: 2400 })
}
await shot(page, 'pub-facilities', { url: '/facilities', h: 1080, wait: 2000 })
if (await clickThrough(page, '.container a[href^="/facilities/"]')) {
  await page.screenshot({ path: path.join(OUT, 'pub-facility-detail.png') }); log('  ok   pub-facility-detail')
}

await shot(page, 'pub-pay', { url: '/pay', h: 940, wait: 2000 })
await shot(page, 'pub-news', { url: '/news', h: 940, wait: 2000 })
if (await clickThrough(page, '.container a[href^="/news/"]')) {
  await page.screenshot({ path: path.join(OUT, 'pub-news-article.png') }); log('  ok   pub-news-article')
}
await shot(page, 'pub-employers', { url: '/employers', h: 940, wait: 1800 })

if (someJob) {
  await shot(page, 'pub-seo-specialty', { url: `/${someJob.specialtySlug}-jobs`, h: 1080, wait: 2400 })
  await shot(page, 'pub-seo-specialty-state', { url: `/${someJob.specialtySlug}-jobs/${someJob.stateSlug}`, h: 1080, wait: 2400 })
  await shot(page, 'pub-seo-discipline', { url: `/${someJob.disciplineSlug}-jobs`, h: 1080, wait: 2400 })

  await page.goto(BASE + `/${someJob.specialtySlug}-jobs`, { waitUntil: 'domcontentloaded' })
  await settle(page, 2200)
  if (await clickThrough(page, 'a[href*="/job-"]')) {
    await page.screenshot({ path: path.join(OUT, 'pub-job-detail.png') }); log('  ok   pub-job-detail')
    await shot(page, 'pub-job-detail-scrolled', { scrollFrac: 0.4, h: 1080 })
  }
}

await shot(page, 'auth-clinician-login', { url: '/clinician/login', h: 940 })
await shot(page, 'auth-facility-login', { url: '/facility/login', h: 940 })

// ------------------------------------------------------------- clinician side
log('\n[clinician]')
const clinicianPick = await pickAccount(page, 'clinician', 'clinician', 120, async (token) => {
  const apps = await apiGet(page, '/api/v1/application/clinician', token)
  const saved = await apiGet(page, '/api/v1/clinician/jobs/saved', token)
  const nApps = apps && apps.items ? apps.items.length : 0
  const nSaved = saved && saved.items ? saved.items.length : 0
  return nApps >= 2 && nSaved >= 1 ? `${nApps} applications, ${nSaved} saved` : null
})
await loginAndGoto(page, 'clinician', clinicianPick.email, '/clinician', '/clinician/login')
const ctok = clinicianPick.result && clinicianPick.result.accessToken
const capps = await apiGet(page, '/api/v1/application/clinician', ctok)
const capp = capps && capps.items && capps.items[0]
log('  clinician application:', capp ? capp.applicationId : '(none)')

await shot(page, 'cand-dashboard', { h: 1080, wait: 2400 })
await shot(page, 'cand-dashboard-lower', { scrollFrac: 0.5, h: 1080 })
await shot(page, 'cand-applications', { url: '/clinician/applications', h: 1080, wait: 2400 })
await shot(page, 'cand-saved', { url: '/clinician/saved', h: 1080, wait: 2400 })
await shot(page, 'cand-alerts', { url: '/clinician/alerts', h: 940, wait: 2200 })
await shot(page, 'cand-resume', { url: '/clinician/resume', h: 1080, wait: 2400 })
await shot(page, 'cand-messages', { url: '/clinician/messages', h: 940, wait: 2400 })
await shot(page, 'cand-account', { url: '/clinician/account', h: 1080, wait: 2200 })

if (someJob) {
  await shot(page, 'cand-apply', { url: `/clinician/apply/${someJob.referenceId}`, h: 1080, wait: 2400 })
}

// -------------------------------------------------------------- facility side
log('\n[facility]')
await logout(page)
const facilityPick = await pickAccount(page, 'facility', 'facility', 24, async (token) => {
  const apps = await apiGet(page, '/api/v1/application?pageNumber=1&pageSize=5', token)
  const jobs = await apiGet(page, '/api/v1/jobs/mine?pageNumber=1&pageSize=5', token)
  const nApps = apps && apps.totalItems ? apps.totalItems : 0
  const nJobs = jobs && jobs.totalItems ? jobs.totalItems : 0
  return nApps >= 4 && nJobs >= 3 ? `${nApps} applications, ${nJobs} postings` : null
})
await loginAndGoto(page, 'facility', facilityPick.email, '/facility', '/facility/login')
const ftok = facilityPick.result && facilityPick.result.accessToken
const fapps = await apiGet(page, '/api/v1/application?pageNumber=1&pageSize=8', ftok)
const fapp = fapps && fapps.items && fapps.items[0]
const fjobs = await apiGet(page, '/api/v1/jobs/mine?pageNumber=1&pageSize=8', ftok)
const fjob = fjobs && fjobs.items && fjobs.items[0]
log('  application:', fapp && fapp.applicationId, ' job:', fjob && fjob.jobId)

await shot(page, 'emp-dashboard', { w: 1600, h: 1080, wait: 2600 })
await shot(page, 'emp-dashboard-lower', { scrollFrac: 0.5, w: 1600, h: 1080 })

await shot(page, 'emp-applications-board', { url: '/facility/applications', w: 1920, h: 1080, wait: 3200 })
await shot(page, 'emp-applications-list', {
  w: 1600, h: 1080,
  before: async (p) => { try { await p.locator('button:has-text("List")').first().click({ timeout: 3000 }) } catch {} },
})
if (fapp) {
  await shot(page, 'emp-application-detail', { url: '/facility/applications/' + fapp.applicationId, w: 1600, h: 1120, wait: 2800 })
  await shot(page, 'emp-application-detail-scrolled', { scrollFrac: 0.4, w: 1600, h: 1120 })
}

await shot(page, 'emp-jobs', { url: '/facility/jobs', w: 1600, h: 1080, wait: 2800 })
if (fjob) {
  await shot(page, 'emp-job-edit', { url: '/facility/jobs/' + fjob.jobId, w: 1500, h: 1200, wait: 2800 })
  await shot(page, 'emp-job-edit-scrolled', { scrollFrac: 0.5, w: 1500, h: 1200 })
}
await shot(page, 'emp-job-new', { url: '/facility/jobs/new', w: 1500, h: 1200, wait: 2600 })

await shot(page, 'emp-messages', { url: '/facility/messages', w: 1500, h: 940, wait: 2400 })
await shot(page, 'emp-account', { url: '/facility/account', w: 1500, h: 1000, wait: 2200 })

await logout(page)
await browser.close()

const files = fs.readdirSync(OUT).filter((f) => f.endsWith('.png'))
log(`\nDone. ${files.length} screenshots in ${OUT}. ${failures} failed.`)
