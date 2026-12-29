// Screenshots of the public market data page (/market), light and dark. Read-only: it writes nothing to the
// database. Feeds documentation/_capture/market/ and is the evidence that every panel renders in both themes.
//
// Env: LT_BASE (default http://localhost:5684), LT_OUT (default .\market),
//      LT_CHROMIUM (path to a Chromium/Chrome/Edge executable; default tries Edge then Chrome).
//      LT_PROFESSION / LT_YEAR choose the view (default nurse-practitioners, 2038).
//      LT_JOB is the path of a job detail page in a shortage county (default the Texas posting named below);
//      LT_STATE is the state for the county map (default texas).
//      LT_PAY_SPECIALTY is a specialty that maps to a BLS occupation (default obstetrics-and-gynecology); LT_LOW_STATE is a
//      state where its staff wage is published and below the national one (default alabama).
// Writes market-{theme}.png, market-state-{theme}.png, job-location-{theme}.png, search-shortage-{theme}.png and, for the
// pay context: pay-state-{theme}.png, pay-low-state-{theme}.png, job-pay-context-{theme}.png, job-calculator-{theme}.png and
// market-state-projection-{theme}.png.
// The buyer panels add: market-state-hospitals-{theme}.png and market-state-nursing-{theme}.png (V5 and V6 on /market/{state}),
// and, signed in as the seeded site admin (facility1@test.com, password test): admin-buyer-targets-{theme}.png (the admin Buyer
// targets tab for LT_STATE, with LT_PAY_SPECIALTY's registry list asked for) and facility-your-market-{theme}.png (V10).
import { chromium } from 'playwright-core'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const HERE = path.dirname(fileURLToPath(import.meta.url))
const BASE = process.env.LT_BASE || 'http://localhost:5684'
const OUT = path.resolve(process.env.LT_OUT || path.join(HERE, 'market'))
const PROFESSION = process.env.LT_PROFESSION || 'nurse-practitioners'
const YEAR = process.env.LT_YEAR || '2038'
const STATE = process.env.LT_STATE || 'texas'
const JOB = process.env.LT_JOB || '/obstetrics-and-gynecology-jobs/physician/texas/job-0HQ8QI9H'
const PAY_SPECIALTY = process.env.LT_PAY_SPECIALTY || 'obstetrics-and-gynecology'
const LOW_STATE = process.env.LT_LOW_STATE || 'alabama'
const THEME_KEY = 'locumtenens.theme'
fs.mkdirSync(OUT, { recursive: true })

async function launch() {
  const args = ['--force-color-profile=srgb', '--hide-scrollbars']
  const tries = process.env.LT_CHROMIUM
    ? [{ executablePath: process.env.LT_CHROMIUM }]
    : [
        { channel: 'msedge' },
        { channel: 'chrome' },
        { executablePath: 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe' },
        { executablePath: 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe' },
      ]
  for (const t of tries) {
    try {
      return await chromium.launch({ ...t, headless: true, args })
    } catch { /* next */ }
  }
  throw new Error('No browser found. Set LT_CHROMIUM to an executable.')
}

const browser = await launch()
for (const theme of ['light', 'dark']) {
  const context = await browser.newContext({ viewport: { width: 1280, height: 900 }, deviceScaleFactor: 1, colorScheme: theme })
  await context.addInitScript(([k, v]) => localStorage.setItem(k, v), [THEME_KEY, theme])
  const page = await context.newPage()
  const failures = []
  page.on('response', (r) => { if (r.url().includes('/api/') && r.status() >= 400) failures.push(`${r.status()} ${r.url()}`) })
  page.on('pageerror', (e) => failures.push(`pageerror ${e.message}`))
  await page.goto(`${BASE}/market?profession=${PROFESSION}&year=${YEAR}`, { waitUntil: 'networkidle' })
  await page.waitForSelector('[data-testid="market-shortage-pay"] svg', { timeout: 20000 })
  await page.waitForSelector('[data-testid="market-postings-trend"] svg.mk-lines', { timeout: 20000 })
  await page.waitForSelector('[data-testid="market-sources"] li', { timeout: 20000 })
  const shown = await page.evaluate(() => document.documentElement.getAttribute('data-theme'))
  await page.screenshot({ path: path.join(OUT, `market-${theme}.png`), fullPage: true })
  console.log(theme, 'theme attr:', shown, 'sources:', await page.locator('[data-testid="source-note"]').count())

  // The county shortage map for one state, then each of its other tabs once so they are known to draw.
  await page.goto(`${BASE}/market/${STATE}`, { waitUntil: 'networkidle' })
  await page.waitForSelector('[data-testid="county-map"] svg.mk-county-map path.mk-county', { timeout: 20000 })
  for (const tab of ['Mental health', 'Dental health']) {
    await page.getByRole('button', { name: tab, exact: true }).click()
    await page.waitForFunction((t) => document.querySelector('#county-map-title')?.textContent?.startsWith(t), tab, { timeout: 20000 })
    await page.waitForSelector('[data-testid="county-map-summary"]')
  }
  await page.getByRole('button', { name: 'Primary care', exact: true }).click()
  await page.waitForFunction(() => document.querySelector('#county-map-title')?.textContent?.startsWith('Primary care'))
  await page.waitForTimeout(300)
  console.log(theme, 'counties drawn:', await page.locator('path.mk-county').count(), 'shaded:', await page.locator('path.mk-county:not(.mk-county-none)').count())
  await page.screenshot({ path: path.join(OUT, `market-state-${theme}.png`), fullPage: true })

  // A posting in a shortage county: the badge in the header and the location card.
  await page.goto(`${BASE}${JOB}`, { waitUntil: 'networkidle' })
  await page.waitForSelector('[data-testid="location-insight"] dl', { timeout: 20000 })
  console.log(theme, 'job badge:', await page.locator('.job-row-chips .chip-green').first().textContent())
  await page.screenshot({ path: path.join(OUT, `job-location-${theme}.png`), fullPage: true })

  // The projection chart on the state page, below the county map.
  await page.goto(`${BASE}/market/${STATE}`, { waitUntil: 'networkidle' })
  await page.waitForSelector('[data-testid="projection-explorer"] [data-testid="projection-headline"]', { timeout: 20000 })
  console.log(theme, 'projection:', await page.locator('[data-testid="projection-headline"]').first().textContent())
  await page.locator('[data-testid="projection-explorer"]').screenshot({ path: path.join(OUT, `market-state-projection-${theme}.png`) })

  // V5 and V6: who buys contract labor in the state. Counts and shares, no names.
  await page.goto(`${BASE}/market/${STATE}`, { waitUntil: 'networkidle' })
  await page.waitForSelector('[data-testid="buyers-hospitals"] svg', { timeout: 20000 })
  await page.waitForSelector('[data-testid="buyers-nursing-homes"] svg', { timeout: 20000 })
  console.log(theme, 'buyers:', (await page.locator('[data-testid="buyers-hospitals"] dd').first().textContent()))
  await page.locator('[data-testid="buyers-hospitals"]').screenshot({ path: path.join(OUT, `market-state-hospitals-${theme}.png`) })
  await page.locator('[data-testid="buyers-nursing-homes"]').screenshot({ path: path.join(OUT, `market-state-nursing-${theme}.png`) })

  // Pay context on /pay/{specialty}/{state}: a typical state, then a lower-wage one.
  for (const [state, file] of [[STATE, 'pay-state'], [LOW_STATE, 'pay-low-state']]) {
    await page.goto(`${BASE}/pay/${PAY_SPECIALTY}/${state}`, { waitUntil: 'networkidle' })
    await page.waitForSelector('[data-testid="pay-context"] svg', { timeout: 20000 })
    await page.waitForSelector('[data-testid="projection-panel"] svg', { timeout: 20000 })
    console.log(theme, state, 'factor:', await page.locator('[data-testid="pay-demo-factor"]').first().textContent())
    await page.screenshot({ path: path.join(OUT, `${file}-${theme}.png`), fullPage: true })
  }

  // The job page: pay context with the posting's own pay marked, and the calculator pre-filled from it.
  await page.goto(`${BASE}${JOB}`, { waitUntil: 'networkidle' })
  await page.waitForSelector('[data-testid="job-pay-context"] [data-testid="pay-band-own"]', { timeout: 20000 })
  await page.locator('[data-testid="job-pay-context"]').screenshot({ path: path.join(OUT, `job-pay-context-${theme}.png`) })
  await page.locator('[data-testid="job-pay-calculator"] summary').click()
  await page.waitForSelector('[data-testid="pay-calculator-parity"]', { timeout: 20000 })
  await page.waitForSelector('[data-testid="pay-calculator-rent"]', { timeout: 20000 })
  await page.waitForSelector('[data-testid="pay-weekly-gross"]', { timeout: 20000 })
  console.log(theme, 'calculator rent:', await page.locator('[data-testid="pay-calculator-rent"]').textContent())
  await page.locator('[data-testid="job-pay-calculator"]').screenshot({ path: path.join(OUT, `job-calculator-${theme}.png`) })

  // Signed in as the site admin: the Buyer targets tab, then the facility's own market on its analytics page.
  await page.goto(`${BASE}/facility/login`, { waitUntil: 'networkidle' })
  await page.getByRole('button', { name: 'Sign in', exact: true }).click()
  await page.waitForURL(/\/facility(?!\/login)/, { timeout: 20000 })
  await page.goto(`${BASE}/admin/targets`, { waitUntil: 'networkidle' })
  await page.locator('[data-testid="admin-targets"] select').nth(0).selectOption({ label: STATE.replace(/^./, (c) => c.toUpperCase()) })
  await page.locator('[data-testid="admin-targets"] select').nth(1).selectOption(PAY_SPECIALTY)
  await page.getByRole('button', { name: 'Find buyers' }).click()
  await page.waitForSelector('[data-testid="targets-hospitals"] table', { timeout: 30000 })
  await page.waitForSelector('[data-testid="targets-nursing-homes"] table', { timeout: 30000 })
  console.log(theme, 'merge:', await page.locator('[data-testid="targets-merge"]').textContent())
  await page.screenshot({ path: path.join(OUT, `admin-buyer-targets-${theme}.png`), fullPage: true })
  await page.goto(`${BASE}/facility/analytics`, { waitUntil: 'networkidle' })
  await page.waitForSelector('[data-testid="your-market"] [data-testid="your-market-nursing"]', { timeout: 20000 })
  console.log(theme, 'your market:', await page.locator('[data-testid="your-market-shortage"]').textContent())
  await page.locator('[data-testid="your-market"]').screenshot({ path: path.join(OUT, `facility-your-market-${theme}.png`) })

  // Search with the shortage-area filter on.
  await page.goto(`${BASE}/locations/${STATE}?shortage=1`, { waitUntil: 'networkidle' })
  await page.waitForSelector('.job-row', { timeout: 20000 })
  console.log(theme, 'filter checked:', await page.getByRole('checkbox', { name: 'Shortage area' }).isChecked(), 'rows with badge:', await page.locator('.job-row .chip-green').count())
  await page.screenshot({ path: path.join(OUT, `search-shortage-${theme}.png`), fullPage: false })
  if (failures.length) console.log(theme, 'FAILURES', failures)
  await context.close()
}
await browser.close()
