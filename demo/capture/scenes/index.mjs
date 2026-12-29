// One entry per scene in scenes.json. First pass written from the site's source, not from watching it run:
// every locator marked TUNE is a guess to confirm on the first --headed rehearsal.
import fs from 'node:fs'
import path from 'node:path'
import { cfg, outRoot, baseUrl, contextFor, show, settled, clickOn, typeSlow, smoothScroll, applyToJob, futureSlot, assertNoLocalhost, ask, sleep } from '../lib.mjs'

export const scenes = {}
const scene = (id, role, run, extra = {}) => { scenes[id] = { role, run, ...extra } }
const manual = (id, how) => { scenes[id] = { manual: how } }

const statePath = path.join(outRoot, 'state.json')
const saveState = (patch) => fs.writeFileSync(statePath, JSON.stringify({ ...loadState(), ...patch }, null, 2))
const loadState = () => (fs.existsSync(statePath) ? JSON.parse(fs.readFileSync(statePath, 'utf8')) : {})
const applicationPath = () => {
  const url = loadState().applicationUrl
  if (!url) throw new Error('No application yet: run s9 and s12 first (they find and open it)')
  return new URL(url).pathname
}
/** Clicks the primary button of the confirm dialog that just opened. TUNE: the dialog's own markup. */
const confirmDialog = async (page, rec) => {
  const dialog = page.locator('dialog[open], [role=dialog]').last()
  // the site may confirm straight away without a dialog (interviews do); then there is nothing to click
  if (!(await dialog.waitFor({ timeout: 1200 }).then(() => true, () => false))) { await settled(page, 800); await rec.resume(); return }
  await rec.hold(900)
  await clickOn(rec, dialog.locator('button.btn-primary, button.btn-go, button.btn-danger').last(), 700, { cut: true })
  await settled(page, 800)
  await rec.resume()
}

// ---- Site cut -------------------------------------------------------------------------------------------
scene('s1', 'public', async ({ page, rec }) => {
  await show(page, rec, '/')
  await assertNoLocalhost(page, 's1')
  await rec.hold(1800)
  await smoothScroll(page, 700, 2500)
  await rec.hold(1200)
  await smoothScroll(page, 0, 1500)
})

scene('s2', 'public', async ({ page, rec }) => {
  await show(page, rec, '/jobs')
  await typeSlow(rec, page.getByPlaceholder('e.g. Little Rock, AR or 72201'), cfg.search.location)
  await page.keyboard.press('Enter')
  await settled(page, 800)
  const radius = page.getByLabel('Search radius')
  await clickOn(rec, radius, 700)
  await page.keyboard.press('Escape')
  await radius.selectOption({ label: cfg.search.radius })
  await settled(page, 1000)
  await rec.hold(3000)
})

scene('s3', 'clinician', async ({ page, rec }) => {
  await show(page, rec, '/jobs')
  await clickOn(rec, page.locator('a[href*="/job-"]').first(), 900, { cut: true })
  await settled(page)
  await rec.resume()
  await rec.hold(1500)
  await smoothScroll(page, 650, 2000)
  await rec.hold(1200)
  await smoothScroll(page, 0, 1200)
  const save = page.getByRole('button', { name: 'Save this job' })
  if (await save.count()) await clickOn(rec, save, 800)
  await rec.hold(1500)
})

scene('s4', 'clinician', async ({ page, rec }) => {
  await show(page, rec, '/clinician')
  await assertNoLocalhost(page, 's4')
  await rec.hold(2500)
  await smoothScroll(page, 500, 2000)
  await rec.hold(1500)
})

scene('s5', 'clinician', async ({ page, rec }) => {
  await show(page, rec, '/clinician/resume')
  if (process.env.DEMO_CV) {
    // Optional: DEMO_CV=C:\path\to\a-sample-cv.pdf shows a real upload. Without it the page shows the CV already on file.
    await rec.hold(1500)
    await page.locator('input[type=file]').setInputFiles(process.env.DEMO_CV)
    await page.waitForTimeout(1500)
    rec.pause()
    await page.getByText(/Reading your CV/i).waitFor({ state: 'hidden', timeout: 120000 }).catch(() => {})
    await settled(page)
    await rec.resume()
  }
  await rec.hold(1200)
  await smoothScroll(page, 700, 1800)
  await rec.hold(800)
  await smoothScroll(page, 1500, 1800)
  await rec.hold(800)
})

scene('s6', 'clinician', async ({ page, rec }) => {
  await show(page, rec, '/clinician/credentials')
  await rec.hold(2500)
  await smoothScroll(page, 600, 2000)
  await rec.hold(1500)
})

scene('s7', 'facility', async ({ page, rec }) => {
  await show(page, rec, '/facility/jobs')
  await rec.hold(2500)
  await smoothScroll(page, 500, 1800)
  await rec.hold(1500)
})

scene('s8', 'facility', async ({ page, rec }) => {
  await show(page, rec, '/facility/templates')
  await rec.hold(1200)
  await clickOn(rec, page.locator('a[href*="/facility/jobs/new?template="]').first(), 900, { cut: true })
  await settled(page)
  await rec.resume()
  await rec.hold(1500)
  const title = page.getByLabel('Job title')
  await clickOn(rec, title, 700)
  await title.fill('')
  await title.pressSequentially(cfg.job.title, { delay: 45 })
  await smoothScroll(page, 600, 1800)
  // State is required and some templates leave it blank (seen 2026-10-23): pick Arkansas, with a Little Rock city and
  // ZIP so the job also shows up in the "near Little Rock" search; fall back to the first state in the list.
  // each control sits inside <label class="field"><span class="field-label">Name</span>…</label>, so a select's
  // accessible name is the label plus all its options and an "exact" label match never hits; find it by the span
  const control = (name, tag) => page.locator('label.field', { has: page.locator('span.field-label', { hasText: new RegExp(`^${name}$`) }) }).locator(tag).first()
  const state = control('State', 'select')
  if (!(await state.inputValue())) {
    await clickOn(rec, state, 700)
    await page.keyboard.press('Escape')
    await state.selectOption({ label: 'Arkansas' }).catch(() => state.selectOption({ index: 1 }))
    const city = control('City', 'input')
    if (!(await city.inputValue())) await city.fill('Little Rock')
    const zip = control('ZIP code', 'input')
    if (!(await zip.inputValue())) await zip.fill('72201')
    await rec.hold(500)
  }
  // the template leaves Start date blank and the form refuses to publish without it (seen 2026-10-21)
  await control('Start date', 'input').fill(futureSlot(30, 8).slice(0, 10))
  await rec.hold(900)
  await smoothScroll(page, 1300, 1800)
  await rec.hold(1200)
  // remember the new posting's id so s12 opens exactly that job's applicant (not whichever row is first)
  // Read the body inside a route handler: after the save the app navigates away at once, and by then
  // Playwright can no longer read the response ("body unavailable"), which is why the id used to go missing.
  const uuid = /[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/i
  let body = ''
  const createUrl = /\/(jobs|job-template\/[^/]+\/create-job)\/?(\?.*)?$/i
  await page.route((u) => createUrl.test(u.pathname + u.search), async (route) => {
    if (route.request().method() !== 'POST') return route.continue()
    const response = await route.fetch()
    body = await response.text().catch(() => '')
    await route.fulfill({ response, body })
  })
  await clickOn(rec, page.getByRole('button', { name: /publish now/i }), 900, { cut: true })
  // the form goes back to the postings list when the save worked; if it stays put, the site refused the post
  const saved = await page.waitForURL(/\/facility\/jobs\/?(\?.*)?$/, { timeout: 10000 }).then(() => true, () => false)
  if (!saved) {
    const why = (await page.locator('[role=alert]').allTextContents().catch(() => [])).join(' | ').trim()
    throw new Error(`s8: the posting was not saved (still on ${new URL(page.url()).pathname}). The site says: ${why || '(no message; see capture/out/s8-failure.png)'}`)
  }
  await settled(page, 1000)
  // the id comes from the API's response only: the page address holds the template's id, not the job's
  const jobId = body.match(uuid)?.[0]
  let made = {}
  try { made = JSON.parse(body) } catch { /* not JSON */ }
  console.log(`s8: posted "${made.title ?? '?'}" status=${made.status ?? '?'} id=${jobId ?? '?'} (a clinician can only find it if status is Published)`)
  if (jobId) saveState({ jobId })
  else console.warn('s8: could not read the new job id from the publish response (' + body.slice(0, 120) + '); s12 will fall back to the first applicant')
  await rec.resume()
  await rec.hold(1500)
})

scene('s9', 'clinician', async ({ page, rec }) => {
  await applyToJob(page, rec, cfg.job.title)
})

scene('s10', 'clinician', async ({ page, rec }) => {
  await show(page, rec, '/clinician/applications')
  await rec.hold(3500)
})

scene('s11', 'facility', async ({ page, rec }) => {
  await show(page, rec, '/facility/applications')
  await rec.hold(3500)
})

scene('s12', 'facility', async ({ page, rec }) => {
  const jobId = loadState().jobId
  await show(page, rec, jobId ? `/facility/applications?jobFilter=${jobId}` : '/facility/applications')
  await rec.hold(800)
  // with the job filter the demo clinician's application (made by s9) is the only row
  await clickOn(rec, page.locator('a[href^="/facility/applications/"]').first(), 900, { cut: true })
  await settled(page)
  await rec.resume()
  saveState({ applicationUrl: page.url() })
  await rec.hold(2000)
  await smoothScroll(page, 600, 2200)
  await rec.hold(1500)
  await smoothScroll(page, 1300, 2200)
  await rec.hold(1500)
})

scene('s13', 'facility', async ({ page, rec }) => {
  await show(page, rec, applicationPath())
  await clickOn(rec, page.getByRole('button', { name: /propose times/i }), 900)
  for (const i of [1, 2, 3]) {
    const slot = page.getByLabel(`Proposed time ${i}`)
    if (!(await slot.count())) await clickOn(rec, page.getByRole('button', { name: /another time/i }), 700) // checked live: two time boxes, then "Another time"
    await slot.fill(futureSlot(i, 10))
    await rec.hold(300)
  }
  await rec.hold(400)
  await clickOn(rec, page.getByRole('button', { name: /send the invitation/i }), 900, { cut: true })
  await settled(page, 1000)
  await rec.resume()
  await rec.hold(1500)
})

scene('s14', 'clinician', async ({ page, rec }) => {
  await show(page, rec, '/clinician/interviews')
  await rec.hold(800)
  // the page can hold several invitations (seeded ones, earlier takes): answer the one for the job s8 posted
  const card = page.locator('section.card', { has: page.getByRole('heading', { name: cfg.job.title }) }).first()
  await clickOn(rec, card.getByRole('radio').first(), 800) // checked live 2026-10-21: three radio inputs under "Pick a time"
  await clickOn(rec, card.getByRole('button', { name: /confirm this time/i }), 900)
  await confirmDialog(page, rec)
  await rec.hold(1500)
})

scene('s15', 'facility', async ({ page, rec }) => {
  await show(page, rec, applicationPath())
  await clickOn(rec, page.getByRole('button', { name: /draft an offer/i }), 900) // checked live
  await page.getByLabel('Quoted per').selectOption({ label: 'Per hour' })
  await page.getByLabel('Rate').fill('95')
  await page.getByLabel('Starts').fill(futureSlot(10, 8).slice(0, 10))
  await page.getByLabel('Length in weeks').fill('13')
  await page.getByLabel('Terms').fill('Thirteen weeks, nights, housing provided.')
  await rec.hold(1500)
  await clickOn(rec, page.getByRole('button', { name: /save draft/i }).first(), 900) // checked live: the offer form saves as a draft first
  await rec.hold(1200)
  await clickOn(rec, page.getByRole('button', { name: /extend to the clinician/i }).first(), 900)
  await confirmDialog(page, rec) // extending asks to confirm; skipped automatically if the site does not
  await page.getByText(/awaiting|extended|sent/i).first().waitFor({ timeout: 8000 }).catch(() => {})
  await rec.hold(2500)
})

scene('s16', 'clinician', async ({ page, rec }) => {
  await show(page, rec, '/clinician/offers')
  await rec.hold(2000)
  await clickOn(rec, page.getByRole('button', { name: /^accept/i }).first(), 900)
  await confirmDialog(page, rec)
  await rec.hold(2500)
})

scene('s17', 'facility', async ({ page, rec }) => {
  await show(page, rec, '/facility/messages')
  await rec.hold(1000)
  await clickOn(rec, page.locator("[role=button]").first(), 700) // checked live 2026-10-21 (clinician side: 26 conversation rows)
  await rec.hold(600)
  await typeSlow(rec, page.getByPlaceholder('Type a message…'), 'Thanks for applying. We would like to set up a call this week.', 25)
  await clickOn(rec, page.locator('form', { has: page.getByPlaceholder('Type a message…') }).locator('button[type=submit]'), 600)
  await rec.hold(1200)
})

scene('s18', 'facility', async ({ page, rec }) => {
  await show(page, rec, '/facility/analytics')
  await rec.hold(2500)
  await smoothScroll(page, 700, 2200)
  await rec.hold(1800)
})

scene('s19', 'facility', async ({ page, rec }) => {
  await show(page, rec, '/facility/account')
  await rec.hold(1200)
  // checked live: the account page has a "Team" heading above the seat list
  await page.getByRole('heading', { name: /team|seats/i }).first().scrollIntoViewIfNeeded()
  await rec.hold(3500)
})

scene('s20', 'public', async ({ page, rec }) => {
  await show(page, rec, '/')
  await rec.hold(3500)
})

// ---- HireHub add-on cut (optional) ----------------------------------------------------------------------
scene('h1', 'facility', async ({ page, rec }) => {
  await show(page, rec, '/facility/applications')
  await rec.hold(3000)
})

scene('h2', 'facility', async ({ page, rec }) => {
  await show(page, rec, '/admin/hirehub')
  await rec.hold(1500)
  // The token is typed by a person, never by this script, and the paste is cut out of the clip.
  rec.pause()
  await ask('In the browser, paste the HireHub token into the masked field and press Save token (skip if one is already saved).')
  await settled(page)
  await rec.resume()
  await rec.hold(3500)
}, {})

scene('h3', 'facility', async ({ page, rec }) => {
  await show(page, rec, '/admin/hirehub')
  await clickOn(rec, page.getByRole('button', { name: /test connection/i }), 900)
  await page.getByText(/Connected as|did not accept/i).first().waitFor({ timeout: 30000 })
  await rec.hold(3000)
})

scene('h4', 'facility', async ({ page, rec }) => {
  await show(page, rec, '/admin/hirehub')
  await clickOn(rec, page.locator('button', { hasText: /^\s*Sync\s*$/ }).first(), 900)
  const again = page.getByLabel(/send everything again/i)
  if (await again.count()) await again.check()
  await rec.hold(800)
  await clickOn(rec, page.getByRole('button', { name: 'Start sync' }), 900)
  await rec.hold(25000) // the progress bars filling
  rec.pause()
  await page.locator('.status', { hasText: /Finished|Stopped|Failed/ }).first().waitFor({ timeout: 600000 })
  await rec.resume()
  await rec.hold(3500)
})

manual('h5', 'In the Hire Hub app: open the job that was just sent, showing its pay, dates and the link back.')
manual('h6', 'In the Hire Hub app: open the clinician as a candidate, with the C V attached.')
manual('h7', 'In the Hire Hub app: open the application and show the licensed states, board status, specialty and experience.')

scene('h8', 'facility', async ({ page, rec, env }) => {
  // Off camera: a clinician applies to another job, which is the change the automatic sync will carry.
  rec.pause()
  const cpage = await (await contextFor(env, 'clinician')).newPage()
  await cpage.goto(baseUrl + '/jobs', { waitUntil: 'domcontentloaded' })
  await settled(cpage)
  await cpage.locator('a[href*="/job-"]').nth(1).click() // TUNE: a job this clinician has not applied to yet
  await settled(cpage)
  await cpage.locator('a, button', { hasText: /apply now/i }).first().click()
  await settled(cpage)
  await cpage.getByRole('button', { name: /start from a draft/i }).click()
  await cpage.locator('form button[type=submit]').last().click()
  await settled(cpage, 1500)
  await cpage.close()
  // On camera: the admin tab, then the wait (cut out) until a run marked "automatically" appears.
  await page.goto(baseUrl + '/admin/hirehub', { waitUntil: 'domcontentloaded' })
  await settled(page)
  const before = await page.getByText('automatically').count()
  await rec.resume()
  await rec.hold(2500)
  rec.pause()
  const deadline = Date.now() + 10 * 60 * 1000
  while (Date.now() < deadline) {
    await sleep(15000)
    await page.reload({ waitUntil: 'domcontentloaded' })
    await settled(page)
    if ((await page.getByText('automatically').count()) > before) break
  }
  await rec.resume()
  await rec.hold(4500)
})

manual('h9', 'In the Hire Hub app: show the new application that the automatic run just sent.')

scene('h10', 'facility', async ({ page, rec }) => {
  await show(page, rec, '/admin/hirehub')
  await page.getByRole('heading', { name: /earlier syncs/i }).scrollIntoViewIfNeeded().catch(() => {})
  await rec.hold(3500)
  await page.getByText(/Integration switched on/i).scrollIntoViewIfNeeded()
  await rec.hold(3500)
})
