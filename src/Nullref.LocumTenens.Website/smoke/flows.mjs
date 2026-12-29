/**
 * Interactive flow test.
 *
 * `npm run smoke` (routes.mjs) proves every route renders. It never clicks
 * anything, so it cannot catch a broken "Apply" button, a save that 404s, or a
 * pipeline move that silently fails. This script does: it drives one coherent
 * story — a facility posts a job, a clinician finds it and applies, both sides
 * message and the facility moves the applicant through the pipeline — through
 * the real UI, in two separate browser contexts (one per side), and asserts
 * what should be true after each step.
 *
 * It needs the API's write endpoints (save/apply/withdraw, job
 * create/edit/delete, application status/note/archive, messages, saved
 * searches, profile updates), all of which the real .NET API supports.
 *
 * Requires the real Nullref.LocumTenens.WebsiteApi to already be running (seeded with its demo
 * dataset) at API_PORT, and starts Vite itself if it is not already up.
 *
 *   npm run flows                 # starts Vite itself, then tears it down
 *   npm run flows -- --keep       # leaves it running (useful when iterating)
 *   SMOKE_BASE=http://localhost:5684 npm run flows   # use servers you already have up
 *
 * Requires Playwright's Chromium, exactly like routes.mjs.
 */
import { spawn } from 'node:child_process'
import { setTimeout as sleep } from 'node:timers/promises'
import { writeFileSync, mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'

const API_PORT = Number(process.env.API_PORT ?? 6244)
const WEB_PORT = Number(process.env.SMOKE_PORT ?? 5684)
const BASE = process.env.SMOKE_BASE ?? `http://127.0.0.1:${WEB_PORT}`
const KEEP = process.argv.includes('--keep')
const RUN = Date.now().toString(36)

let chromium
try {
  ;({ chromium } = await import('playwright'))
} catch {
  console.error(
    'The flow test needs Playwright.\n' + '  npm i -D playwright && npx playwright install chromium',
  )
  process.exit(1)
}

// --------------------------------------------------------------------------------- servers
// Same pattern as routes.mjs: reuse servers that are already up, otherwise start Vite and
// tear it down afterwards. The API is expected to already be running.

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

// ------------------------------------------------------------------------------------ util

let failures = 0
let passes = 0

/** Runs one labeled step. Failures are recorded and reported at the end rather than
 * stopping the run — later steps that depend on a failed one will fail too and say so,
 * which is more informative than a single stack trace and a blank screen. */
async function step(label, fn) {
  try {
    await fn()
    passes++
    console.log(`ok    ${label}`)
  } catch (err) {
    failures++
    console.log(`FAIL  ${label}\n        ${err.message.split('\n')[0]}`)
  }
}

// Not page.getByLabel(): the site's <Field> component wraps the label text, the
// control, AND the hint text in one <label> element, so the browser's computed
// accessible name for the control is the label plus every <option> plus the
// hint concatenated together ("Credential required"'s hint — "A specialty and
// a credential are separate filters here." — makes getByLabel('Specialty')
// match that field too). Matching on the .field-label span's own exact text
// instead sidesteps all of that.
function escapeRegExp(s) {
  return s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
}
function field(page, label) {
  const exact = new RegExp(`^${escapeRegExp(label)}$`)
  return page.locator('label.field').filter({ has: page.locator('span.field-label', { hasText: exact }) }).locator('input, select, textarea')
}

function futureDate(daysFromNow) {
  return new Date(Date.now() + daysFromNow * 86_400_000).toISOString().slice(0, 10)
}

// Vite's dev server occasionally needs a moment to cold-compile a route the browser
// hasn't hit yet (or to restart after discovering a new dependency to pre-bundle), and
// once in a while that leaves the page looking navigated-to but with nothing mounted
// under #root yet — a plain goto() + networkidle doesn't catch that, since the network
// really has gone idle, React just hasn't rendered. Wait for real content and, if it
// doesn't show up promptly, reload once before giving up — cheaper than every caller
// guessing at a bigger timeout.
async function ready(page) {
  try {
    await page.locator('main, [role=main], .container').first().waitFor({ timeout: 8000 })
  } catch {
    await page.reload({ waitUntil: 'networkidle' })
    await page.locator('main, [role=main], .container').first().waitFor({ timeout: 20000 })
  }
}

async function open(page, url) {
  await page.goto(url, { waitUntil: 'networkidle' })
  await ready(page)
}

async function assert(condition, message) {
  if (!condition) throw new Error(message)
}

// ------------------------------------------------------------------------------------ main

async function main() {
  await ensureServers()

  const browser = await chromium.launch({
    executablePath: process.env.PLAYWRIGHT_CHROMIUM_PATH || undefined,
  })

  // Two contexts, two independent sessions (own cookies and localStorage) — a facility
  // recruiter and a clinician, open at the same time, exactly like the real thing.
  const facilityCtx = await browser.newContext({ viewport: { width: 1440, height: 900 } })
  const clinicianCtx = await browser.newContext({ viewport: { width: 1440, height: 900 } })
  const fp = await facilityCtx.newPage()
  const cp = await clinicianCtx.newPage()

  const jobTitle = `QA Flow Hospitalist ${RUN}`
  const facilityEmail = `qa-facility-${RUN}@test.com`
  const clinicianEmail = `qa-clinician-${RUN}@test.com`
  const searchName = `QA alert ${RUN}`

  // ---------------------------------------------------------------- facility: sign up

  await step('facility: register a new account', async () => {
    await open(fp, `${BASE}/facility/register`)
    await field(fp, 'First name').fill('Quinn')
    await field(fp, 'Last name').fill('Recruiter')
    await field(fp, 'Your job title').fill('Director of Provider Recruitment')
    await field(fp, 'Work email').fill(facilityEmail)
    await field(fp, 'Password').fill('TestPass123')
    await field(fp, 'Facility or organization name').fill(`QA Flow Medical Center ${RUN}`)
    await field(fp, 'City').fill('Austin')
    await field(fp, 'State').selectOption({ index: 1 })
    await fp.getByRole('button', { name: 'Create account' }).click()
    await fp.waitForURL((url) => url.pathname === '/facility', { timeout: 15000 })
    await ready(fp)
  })

  // ---------------------------------------------------------------- facility: post a job

  await step('facility: post a job', async () => {
    await open(fp, `${BASE}/facility/jobs/new`)
    await field(fp, 'Job title').fill(jobTitle)
    await field(fp, 'Specialty').selectOption({ index: 1 })
    await field(fp, 'Credential required').selectOption({ index: 1 })
    await field(fp, 'Duration type').selectOption({ index: 1 })
    await field(fp, 'State').selectOption({ index: 1 })
    await field(fp, 'City').fill('Austin')
    await field(fp, 'Summary').fill('Automated flow-test posting — safe to ignore.')
    await field(fp, 'Start date').fill(futureDate(21))
    await field(fp, 'Length in weeks').fill('13')
    await field(fp, 'Rate').fill('120')
    await fp.getByRole('button', { name: 'Publish posting' }).click()
    await fp.waitForURL((url) => url.pathname === '/facility/jobs', { timeout: 15000 })
    await ready(fp)
    await fp.getByRole('link', { name: new RegExp(jobTitle) }).waitFor({ timeout: 20000 })
  })

  await step('facility: edit the posting', async () => {
    // The title link goes to the public job page (jobPath()); the pencil icon is the
    // one that opens the facility's own edit form at /facility/jobs/:id.
    const row = fp.locator('tr', { hasText: jobTitle })
    await row.getByTitle('Edit').click()
    await fp.waitForURL((url) => /\/facility\/jobs\/[^/]+$/.test(url.pathname), { timeout: 20000 })
    await ready(fp)
    await field(fp, 'Summary').fill('Edited by the flow test — summary changed.')
    await fp.getByRole('button', { name: 'Save changes' }).click()
    await fp.waitForURL((url) => url.pathname === '/facility/jobs', { timeout: 15000 })
    await ready(fp)
  })

  // ------------------------------------------------------------- clinician: sign up

  await step('clinician: register a new account', async () => {
    await open(cp, `${BASE}/clinician/register`)
    await field(cp, 'First name').fill('Casey')
    await field(cp, 'Last name').fill('Clinician')
    await field(cp, 'Email').fill(clinicianEmail)
    await field(cp, 'Password').fill('TestPass123')
    await field(cp, 'Your credential').selectOption({ index: 1 })
    await field(cp, 'Primary specialty').selectOption({ index: 1 })
    await field(cp, 'Where you are based').selectOption({ index: 1 })
    await cp.getByRole('button', { name: 'Create account' }).click()
    await cp.waitForURL((url) => url.pathname === '/clinician', { timeout: 15000 })
    await ready(cp)
  })

  await step('clinician: fill out the profile', async () => {
    await open(cp, `${BASE}/clinician/account`)
    await field(cp, 'Headline').fill(`Flow-test clinician ${RUN}`)
    // Toggle on the first state-license chip, scoped to that section so it can't
    // collide with any other button on the page.
    await cp.locator('section', { hasText: 'State licenses' }).getByRole('button').first().click()
    await cp.getByRole('button', { name: 'Save profile' }).click()
    await cp.getByText('Profile saved.').waitFor({ timeout: 20000 })
  })

  // ------------------------------------------------------- clinician: find & save the job

  await step('clinician: search finds the new posting', async () => {
    await open(cp, `${BASE}/jobs?q=${encodeURIComponent(RUN)}`)
    await cp.getByText(/1 job\b/).waitFor({ timeout: 20000 })
    await cp.getByRole('link', { name: jobTitle }).waitFor()
  })

  await step('clinician: save the job from the results list', async () => {
    const row = cp.locator('.job-row', { hasText: jobTitle })
    await row.locator('.save-btn').click()
    await cp.locator('.save-btn.on').waitFor({ timeout: 20000 })
    await open(cp, `${BASE}/clinician/saved`)
    await cp.getByRole('link', { name: jobTitle }).waitFor({ timeout: 20000 })
  })

  await step('clinician: save this search as an alert', async () => {
    await open(cp, `${BASE}/jobs?q=${encodeURIComponent(RUN)}`)
    await cp.getByRole('button', { name: 'Save this search' }).click()
    await cp.getByPlaceholder('Name this search').fill(searchName)
    await cp.getByRole('button', { name: 'Save', exact: true }).click()
    await cp.getByRole('link', { name: 'Search saved — manage alerts' }).waitFor({ timeout: 20000 })
    await open(cp, `${BASE}/clinician/alerts`)
    await cp.getByText(searchName).waitFor({ timeout: 20000 })
    await cp.getByText(searchName).click()
    await cp.getByRole('link', { name: jobTitle }).waitFor({ timeout: 20000 })
  })

  // -------------------------------------------------------------------- clinician: apply

  await step('clinician: apply to the job', async () => {
    await open(cp, `${BASE}/jobs?q=${encodeURIComponent(RUN)}`)
    await cp.getByRole('link', { name: jobTitle }).click()
    await cp.waitForURL((url) => /\/job-\d+$/.test(url.pathname), { timeout: 20000 })
    await ready(cp)
    await cp.getByRole('link', { name: 'Apply now' }).click()
    await cp.waitForURL((url) => /\/clinician\/apply\//.test(url.pathname), { timeout: 20000 })
    await ready(cp)
    await cp.getByRole('button', { name: 'Start from a draft' }).click()
    await cp.getByRole('button', { name: 'Submit application' }).click()
    await cp.waitForURL((url) => url.pathname === '/clinician/applications', { timeout: 15000 })
    await ready(cp)
    await cp.getByRole('link', { name: jobTitle }).waitFor({ timeout: 20000 })
  })

  await step('clinician: resume upload', async () => {
    await open(cp, `${BASE}/clinician/resume`)
    const dir = mkdtempSync(path.join(tmpdir(), 'lt-flow-'))
    const file = path.join(dir, 'flow-test-cv.txt')
    writeFileSync(file, `Flow-test CV for run ${RUN}.\n\nWork history, education and skills go here.\n`)
    await cp.locator('input[type=file]').setInputFiles(file)
    await cp.getByText(/Read \d+ entr|was saved, but nothing could be read/).waitFor({ timeout: 15000 })
    rmSync(dir, { recursive: true, force: true })
  })

  // -------------------------------------------------------------- facility: work the pipeline

  let applicationHref = null

  await step('facility: sees the new applicant on the board', async () => {
    await open(fp, `${BASE}/facility/jobs`)
    const row = fp.locator('tr', { hasText: jobTitle })
    await row.getByTitle('Applicants for this posting').click()
    await fp.waitForURL((url) => url.pathname === '/facility/applications', { timeout: 20000 })
    await ready(fp)
    const card = fp.locator('.board-card', { hasText: 'Casey Clinician' })
    await card.waitFor({ timeout: 20000 })
    applicationHref = await card.locator('a').getAttribute('href')
    await assert(applicationHref, 'the applicant card has no link to its detail page')
  })

  await step('facility: application detail shows the profile and adds a note', async () => {
    await open(fp, `${BASE}${applicationHref}`)
    await fp.getByRole('heading', { name: 'Casey Clinician' }).waitFor({ timeout: 20000 })
    // "Private note" is a plain heading, not a <label> — its textarea is found by placeholder instead.
    await fp.getByPlaceholder('Screening notes, references chased, anything the next person needs to know.').fill(
      `Screened by the flow test, run ${RUN}.`,
    )
    await fp.getByRole('button', { name: 'Save note' }).click()
    await fp.getByRole('button', { name: 'Saved' }).waitFor({ timeout: 20000 })
  })

  await step('facility: messages the applicant', async () => {
    await fp.getByPlaceholder('Ask about availability, licensure or references…').fill('Are you available to start sooner?')
    await fp.getByRole('button', { name: 'Send message' }).click()
    await fp.waitForURL((url) => /\/facility\/messages\//.test(url.pathname), { timeout: 15000 })
    await ready(fp)
    await fp.locator('.msg-thread-body').getByText('Are you available to start sooner?').waitFor({ timeout: 20000 })
  })

  await step('facility: moves the applicant to Interviewing', async () => {
    await open(fp, `${BASE}${applicationHref}`)
    await fp.getByLabel('Pipeline stage', { exact: true }).selectOption('Interviewing')
    await fp.getByText('Last moved').waitFor({ timeout: 20000 })
    await assert(
      (await fp.getByLabel('Pipeline stage', { exact: true }).inputValue()) === 'Interviewing',
      'the pipeline select did not stick on Interviewing',
    )
  })

  // ------------------------------------------------------- clinician: sees the reply & status

  await step('clinician: reads the facility message and replies', async () => {
    await open(cp, `${BASE}/clinician/messages`)
    await cp.locator('.msg-thread-body').getByText('Are you available to start sooner?').waitFor({ timeout: 20000 })
    await cp.locator('.msg-compose-input').fill('Yes, I can start the week of the 20th.')
    await cp.getByRole('button', { name: 'Send' }).click()
    await cp.locator('.msg-thread-body').getByText('Yes, I can start the week of the 20th.').waitFor({ timeout: 20000 })
  })

  await step('clinician: sees the application move to Interviewing', async () => {
    await open(cp, `${BASE}/clinician/applications`)
    const row = cp.locator('.applicant', { hasText: jobTitle })
    await row.getByText('Interviewing').first().waitFor({ timeout: 20000 })
  })

  // --------------------------------------------------------------- facility: second reply

  await step('facility: sees the clinician reply', async () => {
    await open(fp, `${BASE}/facility/messages`)
    await fp.locator('.msg-thread-body').getByText('Yes, I can start the week of the 20th.').waitFor({ timeout: 20000 })
  })

  // --------------------------------------------------- clinician: withdraw a second application

  await step('clinician: apply to a second job, then withdraw it', async () => {
    await open(cp, `${BASE}/jobs`)
    // The first result that is not our own posting and has not been applied to yet.
    const applyLink = cp.locator('.job-row', { hasNotText: jobTitle }).getByRole('link', { name: 'View job' }).first()
    await applyLink.click()
    await cp.waitForURL((url) => /\/job-\d+$/.test(url.pathname), { timeout: 20000 })
    await ready(cp)
    const applyNow = cp.getByRole('link', { name: 'Apply now' })
    if (await applyNow.count()) {
      await applyNow.click()
      await cp.waitForURL((url) => /\/clinician\/apply\//.test(url.pathname), { timeout: 20000 })
      await ready(cp)
      await cp.getByRole('button', { name: 'Start from a draft' }).click()
      await cp.getByRole('button', { name: 'Submit application' }).click()
      await cp.waitForURL((url) => url.pathname === '/clinician/applications', { timeout: 15000 })
      await ready(cp)
    } else {
      // Already applied on an earlier run against a kept server — fine, the row exists either way.
      await open(cp, `${BASE}/clinician/applications`)
    }
    const rows = cp.locator('.applicant', { hasNotText: jobTitle })
    const withdrawButton = rows.getByRole('button', { name: 'Withdraw' }).first()
    await withdrawButton.click()
    await cp.getByRole('button', { name: 'Withdraw', exact: true }).last().click()
    await cp.getByText('Withdrawn').first().waitFor({ timeout: 20000 })
  })

  // ----------------------------------------------------------- facility: account & cleanup

  await step('facility: updates organization details', async () => {
    await open(fp, `${BASE}/facility/account`)
    await field(fp, 'About').fill(`Updated by the flow test, run ${RUN}.`)
    await fp.getByRole('button', { name: 'Save organization' }).click()
  })

  await step('facility: takes the posting down', async () => {
    await open(fp, `${BASE}/facility/jobs`)
    const row = fp.locator('tr', { hasText: jobTitle })
    await row.getByTitle('Take down').click()
    await fp.getByRole('button', { name: 'Take it down' }).click()
    await fp.locator('tr', { hasText: jobTitle }).waitFor({ state: 'detached', timeout: 10000 })
  })

  await browser.close()

  console.log(
    failures === 0 ? `\nAll ${passes} flow steps passed.` : `\n${failures} of ${passes + failures} flow steps failed.`,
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

// Not process.exit(): stdout is a pipe when this runs under `npm run` with
// output redirected to a file, and an immediate exit can truncate whatever
// hasn't flushed yet — including the one line that says how the run went, or
// a crash's own stack trace. Setting exitCode and letting the event loop drain
// (nothing is left holding it open once the browser and servers are down)
// gets the same exit status without the risk.
process.exitCode = exitCode
