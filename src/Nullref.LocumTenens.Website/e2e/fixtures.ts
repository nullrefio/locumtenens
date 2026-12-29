import { test as base, expect, type Locator, type Page } from '@playwright/test'

/**
 * The real API's two seeded demo identities — one demo clinician and one demo
 * facility user. Both sign in with the password `test`.
 */
export const DEMO_CLINICIAN = { email: 'clinician1@test.com', password: 'test' }
export const DEMO_FACILITY = { email: 'facility1@test.com', password: 'test' }

export async function loginAsClinician(
  page: Page,
  creds: { email: string; password: string } = DEMO_CLINICIAN,
) {
  await page.goto('/clinician/login')
  await fieldControl(page, 'Email').fill(creds.email)
  await fieldControl(page, 'Password').fill(creds.password)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/clinician(\/|$)(?!login)/, { timeout: 15_000 })
}

export async function loginAsFacility(
  page: Page,
  creds: { email: string; password: string } = DEMO_FACILITY,
) {
  await page.goto('/facility/login')
  await fieldControl(page, 'Work email').fill(creds.email)
  await fieldControl(page, 'Password').fill(creds.password)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/facility(\/|$)(?!login)/, { timeout: 15_000 })
}

/**
 * A page with no unhandled console errors and no uncaught page-level exception.
 * Attach in a test with `const problems = collectPageErrors(page)` at the top,
 * act, then `expect(problems()).toEqual([])`. Ignores the handful of noisy,
 * harmless entries every browser emits (favicon 404s, ResizeObserver loop
 * warnings, a failed *resource* load such as a webfont) so it only flags things
 * worth looking at — a real app bug still shows up as a thrown exception or a
 * console.error from the app's own code.
 */
export function collectPageErrors(page: Page): () => string[] {
  const problems: string[] = []
  page.on('pageerror', (err) => problems.push(`pageerror: ${err.message}`))
  page.on('console', (msg) => {
    if (msg.type() !== 'error') return
    const text = msg.text()
    if (/favicon/i.test(text)) return
    if (/ResizeObserver loop/i.test(text)) return
    if (/Failed to load resource/i.test(text)) return
    problems.push(`console.error: ${text}`)
  })
  return () => problems
}

/**
 * `.job-row` is also the loading-skeleton's class (`JobListSkeleton` in
 * `components/ui.tsx` renders one `<div className="job-row">` per skeleton row),
 * so a bare `.job-row` locator can match a skeleton that never grows a title.
 * Real rows always have an `.job-row-title` link; scope to that — the same trap
 * the therapy board's `loadedJobCard()` works around for its own `.job-card` class.
 */
export function loadedJobRow(page: Page) {
  return page.locator('.job-row').filter({ has: page.locator('.job-row-title') })
}

function escapeRegExp(s: string) {
  return s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
}

/**
 * `components/ui.tsx`'s `Field` wraps the label text, the control, *and* the
 * hint text in one `<label>`, so the browser's computed accessible name for the
 * control is the label plus every rendered `<option>` plus the hint concatenated
 * together — on the job editor, "Credential required"'s hint text ("A specialty
 * and a credential are separate filters here.") contains the word "specialty",
 * so `getByLabel('Specialty')` matches that field too once real options have
 * loaded. This scopes to the exact `.field-label` span instead of the control's
 * accessible name, sidestepping that entirely — see the front end's own
 * `AGENTS.md` ("Traps worth knowing before touching it") and `smoke/flows.mjs`'s
 * `field()` helper, which this mirrors.
 */
export function fieldControl(scope: Page | Locator, label: string) {
  const exact = new RegExp(`^${escapeRegExp(label)}$`)
  // `.filter({ has })` re-queries the inner locator's own selector chain
  // starting from each outer candidate, not from wherever the inner locator
  // was originally built — so when `scope` is itself a Locator (a form we've
  // scoped down to), building the inner locator off `scope` too doubles up
  // that chain (`form.x >> label.field` filtered by `has: form.x >> span...`,
  // which then looks for a *nested* `form.x` inside each label — never
  // there, so this timed out matching nothing). The inner `has` locator only
  // needs the right selector text; building it from the page root works
  // correctly against any outer scope, so always do that.
  const page = 'page' in scope ? scope.page() : scope
  return scope
    .locator('label.field')
    .filter({ has: page.locator('span.field-label', { hasText: exact }) })
    .locator('input, select, textarea')
}

export const test = base
export { expect }
