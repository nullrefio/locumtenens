// Demo-video capture for LocumTenens. Companion to capture.mjs (which feeds the platform-tour
// document); this one feeds documentation/video/script-site.md and, with the HireHub screens,
// script-hirehub.md.
//
// Differences from capture.mjs, on purpose:
//   * Every frame is exactly 1920x1080 CSS pixels at 2x (3840x2160 files) - true 16:9, with room
//     to zoom and pan in the edit. The tour shots are mixed sizes and cannot be used as video.
//   * It WALKS THE STORY of script-site.md: it creates a posting from a template, applies as a
//     clinician, proposes an interview, picks a slot, extends and accepts an offer, taking a
//     frame at each step. So it WRITES to the database. Run it against a freshly seeded one.
//   * Files are numbered d01, d02 ... in script order, so a folder listing is the storyboard.
//
// Env: LT_BASE (default http://localhost:5684), LT_OUT (default ..\video\shots),
//      LT_READONLY=1 skips every step that writes (no interview/offer/application frames).
//      LT_ONLY_NEW=1 takes only the pay / license-planner frames (e01-e08), which write nothing -
//      use it to add them to an existing shots folder without re-running the whole story.
//      LT_LIC_DISCIPLINE (default nurse-practitioner), LT_LIC_STATE (texas), LT_LIC_HELD (TX,CA)
//      choose what the license-planner frames show.
import { chromium } from 'playwright-core'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const HERE = path.dirname(fileURLToPath(import.meta.url))
const BASE = process.env.LT_BASE || 'http://localhost:5684'
const OUT = path.resolve(process.env.LT_OUT || path.join(HERE, '..', 'video', 'shots'))
const READONLY = process.env.LT_READONLY === '1'
fs.mkdirSync(OUT, { recursive: true })

const PW = 'test'
const STORAGE_KEY = 'locumtenens.session'
const CLINICIAN = process.env.LT_CLINICIAN || 'clinician1@test.com'
const FACILITY = process.env.LT_FACILITY || 'facility1@test.com' // the seed's site admin

const log = (...a) => console.log(...a)
const failed = []
const skipped = []

async function launch() {
  const tries = [
    { channel: 'msedge' }, { channel: 'chrome' },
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
    } catch { /* next */ }
  }
  throw new Error('No Edge or Chrome found. Install one, or set an executablePath in capture-demo.mjs.')
}

// ------------------------------------------------------------------ API helpers
// One generic call from inside the page, so it carries the page's origin and proxy.
async function api(page, method, url, token, body) {
  return page.evaluate(async ([method, url, token, body]) => {
    const headers = {}
    if (token) headers.Authorization = 'Bearer ' + token
    if (body !== undefined) headers['Content-Type'] = 'application/json'
    const r = await fetch('/api/v1' + url, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) })
    let json = null
    try { json = await r.json() } catch { /* empty body */ }
    return { ok: r.ok, status: r.status, json }
  }, [method, url, token, body])
}
const get = async (page, url, token) => { const r = await api(page, 'GET', url, token); return r.ok ? r.json : null }

async function signIn(page, kind, email) {
  const url = kind === 'clinician' ? '/clinician/login' : '/facility-user/login'
  const r = await api(page, 'POST', url, null, { email, password: PW })
  if (!r.ok || !r.json || !r.json.accessToken) {
    throw new Error(`[${kind}] sign-in failed for ${email} (HTTP ${r.status}) - is the API up and the database seeded?`)
  }
  const result = r.json
  await page.evaluate(([key, result, kind, email]) => {
    window.localStorage.setItem(key, JSON.stringify({
      token: result.accessToken, userType: kind, userId: result.userId || result.id || '',
      expiresAtUtc: result.expiresAtUtc || new Date(Date.now() + 3600_000).toISOString(), displayName: email,
    }))
  }, [STORAGE_KEY, result, kind, email])
  return result.accessToken
}

async function settle(page, ms) {
  try { await page.waitForLoadState('networkidle', { timeout: 12000 }) } catch { /* long-poll */ }
  await page.waitForTimeout(ms)
  await page.evaluate(() => {
    const s = document.createElement('style')
    s.textContent = '*,*::before,*::after{animation-play-state:paused!important;transition:none!important}'
    document.head.appendChild(s)
  }).catch(() => {})
}

let n = 0
// `name` becomes d<NN>-<name>.png. `step` is the human label printed in the log.
async function shot(page, name, opts = {}) {
  const { url = null, wait = 2200, scrollFrac = null, before = null, fullPage = false, eNo = null } = opts
  // eNo: the pay / license frames are numbered e01.. by hand, so they never shift the d-numbers
  // that beats.json points at, and a skipped frame cannot renumber the others.
  const file = eNo ? `e${String(eNo).padStart(2, '0')}-${name}.png` : `d${String(++n).padStart(2, '0')}-${name}.png`
  try {
    if (url) await page.goto(BASE + url, { waitUntil: 'domcontentloaded', timeout: 45000 })
    await settle(page, wait)
    if (before) { await before(page); await page.waitForTimeout(900) }
    if (scrollFrac != null) {
      const scrollable = await page.evaluate(() => document.documentElement.scrollHeight - window.innerHeight > 40)
      if (!scrollable) { if (!eNo) n--; log('  skip ', file, '- page is not taller than the screen, same as the frame before'); return false }
      await page.evaluate((f) => {
        const max = document.documentElement.scrollHeight - window.innerHeight
        window.scrollTo(0, Math.max(0, max * f))
      }, scrollFrac)
      await page.waitForTimeout(700)
    }
    await page.screenshot({ path: path.join(OUT, file), fullPage })
    log('  ok  ', file)
    return true
  } catch (e) {
    failed.push(file)
    log('  FAIL', file, '-', e.message.split('\n')[0])
    return false
  }
}

// Scrolls the first element whose text matches `re` to the top third of the viewport.
const scrollToText = (re) => async (page) => {
  const el = page.getByRole('heading', { name: re }).first()
  const target = (await el.count()) ? el : page.getByText(re).first()
  await target.scrollIntoViewIfNeeded({ timeout: 4000 })
  await page.evaluate(() => window.scrollBy(0, -140))
}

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

const iso = (d) => d.toISOString().slice(0, 10)
const daysFromNow = (k) => { const d = new Date(); d.setUTCDate(d.getUTCDate() + k); return d }
function nextWeekday(k) { // k days out, nudged forward to Mon-Fri
  const d = daysFromNow(k)
  while ([0, 6].includes(d.getUTCDay())) d.setUTCDate(d.getUTCDate() + 1)
  return iso(d)
}
const skip = (what, why) => { skipped.push(`${what} - ${why}`); log('  SKIP', what, '-', why) }

// ------------------------------------------------ pay, license planner, rate check (e01-e08)
// Read-only: it only opens pages. Public pages first (signed out), then the clinician, then the facility.
async function newFeatureFrames() {
  log('\n[pay and license planner - frames e01-e08]')
  const sr = await get(page, '/jobs/search?pageNumber=1&pageSize=6&order=posteddate,desc')
  const job = sr && sr.items && sr.items[0]
  const spec = job && job.specialtySlug
  const stateSlug = job && (job.stateSlug || (job.state && job.state.slug))
  await page.evaluate((k) => window.localStorage.removeItem(k), STORAGE_KEY) // public pages, signed out

  if (spec) {
    await shot(page, 'pay-specialty-range', { eNo: 1, url: stateSlug ? `/pay/${spec}/${stateSlug}` : `/pay/${spec}`, wait: 3200 })
    await shot(page, 'pay-trend', { eNo: 2, scrollFrac: 0.45, wait: 300 })
    // The job page's collapsed calculator, opened. Pre-filled from the posting.
    await page.goto(BASE + `/${spec}-jobs`, { waitUntil: 'domcontentloaded' })
    await settle(page, 2200)
    if (await clickThrough(page, 'a[href*="/job-"]')) {
      await shot(page, 'job-weekly-calculator', {
        eNo: 3, wait: 800,
        before: async (p) => {
          await p.getByText('Work out the weekly package').first().click({ timeout: 4000 })
          await p.waitForTimeout(1600) // the calculator waits 450 ms, then asks the API
          await scrollToText(/from this posting/i)(p)
        },
      })
    } else skip('e03 job calculator', 'could not open a job from the specialty page')
  } else skip('e01-e03 pay frames', 'the search returned no job to take a specialty from')

  const disc = process.env.LT_LIC_DISCIPLINE || 'nurse-practitioner'
  const lstate = process.env.LT_LIC_STATE || 'texas'
  const held = process.env.LT_LIC_HELD || 'TX,CA'
  await shot(page, 'licensing-planner', { eNo: 4, url: `/licensing?discipline=${disc}&held=${held}&home=TX`, wait: 3200 })
  await shot(page, 'licensing-state-page', { eNo: 5, url: `/licensing/${disc}/${lstate}`, wait: 2800 })

  await signIn(page, 'clinician', CLINICIAN)
  await shot(page, 'clinician-where-can-i-work', {
    eNo: 6, url: '/clinician/credentials', wait: 3000, before: scrollToText(/where can i work/i),
  })

  const ft = await signIn(page, 'facility', FACILITY)
  const mine = await get(page, '/jobs/mine?pageNumber=1&pageSize=1', ft)
  const first = mine && mine.items && mine.items[0]
  if (first) {
    await shot(page, 'facility-rate-check', {
      eNo: 7, url: '/facility/jobs/' + first.jobId, wait: 2500,
      before: async (p) => { await scrollToText(/compensation/i)(p); await p.waitForTimeout(1800) },
    })
  } else skip('e07 rate check', 'the facility has no job to open in the editor')
  await shot(page, 'facility-underpriced-jobs', { eNo: 8, url: '/facility/analytics', wait: 3200, scrollFrac: 1 })
}

// ------------------------------------------------------------------------ run
const browser = await launch()
const ctx = await browser.newContext({ viewport: { width: 1920, height: 1080 }, deviceScaleFactor: 2, colorScheme: 'light' })
const page = await ctx.newPage()
await page.goto(BASE + '/', { waitUntil: 'domcontentloaded' })
await settle(page, 1500)

// LT_ONLY_NEW=1: take only the pay / license-planner frames (e01-e08). Writes nothing.
if (process.env.LT_ONLY_NEW === '1') {
  await newFeatureFrames()
  await browser.close()
  if (skipped.length) skipped.forEach((x) => log('SKIPPED:', x))
  process.exit(failed.length || skipped.length ? 1 : 0)
}

// LT_ONLY_OFFER=1: re-run just the offer chapter on the clinician's newest application, numbering
// on from LT_START_N (default 39). Use it after fixing an offer failure, without reseeding.
if (process.env.LT_ONLY_OFFER === '1') {
  n = Number(process.env.LT_START_N || 39)
  const c = await signIn(page, 'clinician', CLINICIAN)
  const mine = await get(page, '/application/clinician', c)
  const apps = (mine && mine.items) || []
  // The demo's own application: the one whose note this script wrote. Seeded applications
  // belong to other facilities, and an offer on those is refused with 403.
  const target = apps.find((a) => (a.text || '').startsWith('I am available from the start date')) 
    || apps.find((a) => a.status === 'Interviewing') || apps[0]
  if (!target) { log('No application found for', CLINICIAN); process.exit(1) }
  log('  using application', target.applicationId, '-', target.status)
  await runOffer(target.applicationId)
  await browser.close()
  if (skipped.length) skipped.forEach((x) => log('SKIPPED:', x))
  process.exit(failed.length || skipped.length ? 1 : 0)
}

// LT_ONLY_SEARCH=1: re-take just the three search frames (d03-d05). Use it if the radius frame
// shows "No jobs match" - the place is LT_PLACE, default Jersey City, NJ.
if (process.env.LT_ONLY_SEARCH === '1') {
  n = 2
  const PLACE = process.env.LT_PLACE || 'Jersey City, NJ'
  await shot(page, 'search-all', { url: '/jobs' })
  await shot(page, 'search-radius-50', { url: `/jobs?city=${encodeURIComponent(PLACE)}&radius=50` })
  await shot(page, 'search-radius-50-scrolled', { scrollFrac: 0.3 })
  await browser.close()
  process.exit(failed.length ? 1 : 0)
}

// ------------------------------------------------- 0:00 home, 1. finding work
log('\n[0:00 home]')
const search = await get(page, '/jobs/search?pageNumber=1&pageSize=6&order=posteddate,desc')
const someJob = search && search.items && search.items[0]
await shot(page, 'home-hero', { url: '/' })
await shot(page, 'home-search-and-specialties', { scrollFrac: 0.22 })

log('\n[0:15 search]')
// "Search by specialty and place, 50-mile radius". The URL carries what the filter UI would set.
const place = process.env.LT_PLACE || 'Jersey City, NJ' // a place the seed has plenty of postings around
const spec = someJob && someJob.specialtySlug ? someJob.specialtySlug : null
await shot(page, 'search-all', { url: '/jobs' })
await shot(page, 'search-radius-50', { url: `/jobs?city=${encodeURIComponent(place)}&radius=50` })
await shot(page, 'search-radius-50-scrolled', { scrollFrac: 0.3 })
if (spec) await shot(page, 'search-specialty-page', { url: `/${spec}-jobs` })

log('\n[0:45 job detail]')
if (spec) {
  await page.goto(BASE + `/${spec}-jobs`, { waitUntil: 'domcontentloaded' })
  await settle(page, 2200)
  if (await clickThrough(page, 'a[href*="/job-"]')) {
    await shot(page, 'job-detail', { wait: 800 })
    await shot(page, 'job-detail-pay-and-requirements', { scrollFrac: 0.4, wait: 300 })
  }
}

// ------------------------------------------------ 2. the clinician's profile
log('\n[1:10 clinician profile]')
let ctok = await signIn(page, 'clinician', CLINICIAN)
await shot(page, 'clinician-dashboard', { url: '/clinician' })
await shot(page, 'clinician-dashboard-completeness', { scrollFrac: 0.5 })
await shot(page, 'clinician-resume', { url: '/clinician/resume' })
await shot(page, 'clinician-resume-scrolled', { scrollFrac: 0.5 })
await shot(page, 'clinician-credentials', { url: '/clinician/credentials' })
await shot(page, 'clinician-credentials-scrolled', { scrollFrac: 0.5 })


// ------------------------------------------------------------- 7. offer
// Dates go as full date-times: the API's LocalDateTime refuses a bare yyyy-MM-dd.
async function runOffer(appId) {
  log('\n[5:25 offer]')
  let ftok = await signIn(page, 'facility', FACILITY)
  const of = await api(page, 'POST', `/offer/application/${appId}`, ftok, {
    compValue: 2400, compUnit: 'Day', startDate: nextWeekday(30) + 'T00:00:00', durationWeeks: 13,
    hoursPerWeek: '40', expiresOn: nextWeekday(14) + 'T00:00:00', terms: 'Housing and travel provided. Malpractice coverage included.',
  })
  if (!of.ok) { skip('offer frames', `create refused (HTTP ${of.status}): ${JSON.stringify(of.json).slice(0, 200)}`); return }
  const ex = await api(page, 'POST', `/offer/${of.json.offerId}/extend`, ftok)
  if (!ex.ok) log('  extend refused:', ex.status, JSON.stringify(ex.json).slice(0, 200))
  await shot(page, 'facility-offer-extended', { url: '/facility/applications/' + appId, before: scrollToText(/offer/i) })
  const ctok = await signIn(page, 'clinician', CLINICIAN)
  await shot(page, 'clinician-offer-received', { url: '/clinician/offers' })
  const ac = await api(page, 'POST', `/offer/${of.json.offerId}/accept`, ctok, { clinicianResponseNote: 'Delighted to accept.' })
  if (!ac.ok) log('  accept refused:', ac.status, JSON.stringify(ac.json).slice(0, 200))
  await shot(page, 'clinician-offer-accepted', { url: '/clinician/offers' })
  ftok = await signIn(page, 'facility', FACILITY)
  await shot(page, 'facility-application-hired', { url: '/facility/applications/' + appId })
  await shot(page, 'facility-board-hired', { url: '/facility/applications', wait: 3200 })
}

// ------------------------------------------------ 3. the facility posts a job
log('\n[2:30 facility jobs and templates]')
let ftok = await signIn(page, 'facility', FACILITY)
await shot(page, 'facility-dashboard', { url: '/facility' })
await shot(page, 'facility-jobs', { url: '/facility/jobs' })
await shot(page, 'facility-templates', { url: '/facility/templates' })
const tpls = await get(page, '/job-template?pageNumber=1&pageSize=5', ftok)
const tpl = tpls && tpls.items && tpls.items[0]
if (tpl) await shot(page, 'facility-template-edit', { url: '/facility/templates/' + tpl.jobTemplateId })
else skip('template frames', 'the facility has no job template - add one, or the posting below falls back to a copy')

let newJob = null
if (READONLY) {
  skip('new posting, application, interview, offer', 'LT_READONLY=1')
} else {
  log('\n[2:50 publish a posting]')
  const start = nextWeekday(30)
  if (tpl) {
    const r = await api(page, 'POST', `/job-template/${tpl.jobTemplateId}/create-job`, ftok, {
      startDate: start + 'T00:00:00', openPositions: 1, isFeatured: false, isHot: false, publishImmediately: true,
    })
    if (r.ok) newJob = r.json
    else log('  create-from-template refused:', r.status, JSON.stringify(r.json).slice(0, 200))
  }
  if (!newJob) {
    const mine = await get(page, '/jobs/mine?pageNumber=1&pageSize=1', ftok)
    const first = mine && mine.items && mine.items[0]
    if (first) {
      const dup = await api(page, 'POST', `/jobs/${first.jobId}/duplicate`, ftok)
      if (dup.ok) {
        const pub = await api(page, 'POST', `/jobs/${dup.json.jobId}/status/Published`, ftok)
        newJob = pub.ok ? pub.json : dup.json
      }
    }
  }
  if (newJob) {
    log('  posting:', newJob.referenceId, newJob.jobId)
    await shot(page, 'facility-new-posting-editor', { url: '/facility/jobs/' + newJob.jobId })
    await shot(page, 'facility-jobs-with-new-posting', { url: '/facility/jobs' })
  } else skip('new posting', 'could not create one from a template or by copying a job')
}

// ------------------------------------------------------------- 4. applying
let appId = null
if (newJob) {
  log('\n[3:15 clinician applies]')
  ctok = await signIn(page, 'clinician', CLINICIAN)
  await shot(page, 'clinician-finds-new-job', { url: `/jobs?search=${encodeURIComponent(newJob.referenceId)}` })
  await shot(page, 'clinician-apply-form', {
    url: `/clinician/apply/${newJob.referenceId}`,
    before: async (p) => {
      const t = p.locator('textarea').first()
      await t.fill('I am available from the start date and have covered this service before. Happy to talk any time this week.', { timeout: 4000 })
    },
  })
  const ap = await api(page, 'POST', `/clinician/jobs/${newJob.jobId}/apply`, ctok, {
    text: 'I am available from the start date and have covered this service before. Happy to talk any time this week.',
  })
  if (!ap.ok) log('  apply refused:', ap.status, JSON.stringify(ap.json).slice(0, 200))
  const mine = await get(page, '/application/clinician', ctok)
  const mineApp = mine && mine.items && mine.items.find((a) => a.job && a.job.jobId === newJob.jobId)
  appId = mineApp ? mineApp.applicationId : null
  await shot(page, 'clinician-my-applications', { url: '/clinician/applications' })
  if (!appId) skip('interview and offer frames', 'the application was not created, so there is nothing to interview or offer on')
}

// ------------------------------------------------ 5. working the application
let slug = null
if (appId) {
  log('\n[3:55 facility works the application]')
  ftok = await signIn(page, 'facility', FACILITY)
  await shot(page, 'facility-applications-board', { url: '/facility/applications', wait: 3200 })
  await shot(page, 'facility-application-detail', { url: '/facility/applications/' + appId })
  await shot(page, 'facility-application-detail-credentials', { scrollFrac: 0.45 })
  const det = await get(page, '/application/' + appId, ftok)
  slug = det && (det.clinicianSlug || (det.clinician && det.clinician.slug))
  if (slug) await shot(page, 'clinician-public-profile', { url: '/lt/' + slug })
  else skip('public profile', 'the application detail carried no clinicianSlug')
  const mv = await api(page, 'PUT', '/application/' + appId, ftok, { status: 'Reviewed', facilityNote: null })
  if (!mv.ok) log('  stage move refused:', mv.status)

  // ---------------------------------------------------------- 6. interview
  log('\n[4:45 interview]')
  const slots = [[3, '09:00:00'], [4, '11:00:00'], [5, '14:00:00']].map(([k, t]) => ({
    proposedStart: `${nextWeekday(k + 7)}T${t}`, durationMinutes: 30,
  }))
  const iv = await api(page, 'POST', `/interview/application/${appId}`, ftok, {
    mode: 'Video', durationMinutes: 30, meetingUrl: 'https://meet.example.com/locum-demo',
    facilityNote: 'Thirty minutes with our medical director. Pick whichever time suits.', slots,
  })
  if (iv.ok) {
    await shot(page, 'facility-interview-proposed', { url: '/facility/applications/' + appId, before: scrollToText(/interview/i) })
    ctok = await signIn(page, 'clinician', CLINICIAN)
    await shot(page, 'clinician-interview-awaiting', { url: '/clinician/interviews' })
    const pick = iv.json.slots && iv.json.slots[1]
    if (pick) {
      const sel = await api(page, 'POST', `/interview/${iv.json.interviewId}/select-slot`, ctok, {
        interviewSlotId: pick.interviewSlotId, clinicianNote: 'That time works well. Thank you.',
      })
      if (!sel.ok) log('  select-slot refused:', sel.status)
      await shot(page, 'clinician-interview-confirmed', { url: '/clinician/interviews' })
    }
    ftok = await signIn(page, 'facility', FACILITY)
    await shot(page, 'facility-interview-confirmed', { url: '/facility/applications/' + appId, before: scrollToText(/interview/i) })
  } else {
    skip('interview frames', `propose refused (HTTP ${iv.status}): ${JSON.stringify(iv.json).slice(0, 160)}`)
  }

  await runOffer(appId)
}

// ------------------------------------- 8. staying in touch, and the numbers
log('\n[6:00 messages, analytics, team]')
ftok = await signIn(page, 'facility', FACILITY)
await shot(page, 'facility-messages', { url: '/facility/messages' })
await shot(page, 'facility-analytics', { url: '/facility/analytics', wait: 3200 })
await shot(page, 'facility-analytics-scrolled', { scrollFrac: 0.5 })
await shot(page, 'facility-team-seats', { url: '/facility/account', before: scrollToText(/team|seats/i) })
ctok = await signIn(page, 'clinician', CLINICIAN)
await shot(page, 'clinician-messages', { url: '/clinician/messages' })
await shot(page, 'home-closing', { url: '/' })

// ------------------------------------------- pay and license planner (read-only)
await newFeatureFrames()

// --------------------------------------------- HireHub add-on (script-hirehub)
log('\n[hirehub add-on: site side only]')
ftok = await signIn(page, 'facility', FACILITY)
await shot(page, 'hirehub-admin-tab-empty', { url: '/admin/hirehub' })
log('  (the connected, syncing and in-HireHub frames need a real HireHub - see video/shot-list.md)')

await browser.close()
const files = fs.readdirSync(OUT).filter((f) => f.endsWith('.png'))
log(`\nDone. ${files.length} frames in ${OUT}.`)
if (failed.length) log(`FAILED (${failed.length}): ${failed.join(', ')}`)
if (skipped.length) { log(`SKIPPED (${skipped.length}):`); skipped.forEach((s) => log('  -', s)) }
process.exit(failed.length ? 1 : 0)
