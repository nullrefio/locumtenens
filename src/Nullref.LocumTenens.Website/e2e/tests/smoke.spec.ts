import { test, expect, collectPageErrors, loginAsClinician, loginAsFacility } from '../fixtures'
import {
  PUBLIC_ROUTES,
  CLINICIAN_ROUTES,
  FACILITY_ROUTES,
  NOT_FOUND_ROUTES,
  resolveDynamicRoutes,
  resolveFacilityApplicationRoute,
  resolveFacilityTemplateRoute,
} from '../routes'

/**
 * The "hit every screen" pass — the real-browser equivalent of `smoke/routes.mjs`.
 * Every route renders real content (not an empty shell or a stuck Suspense
 * fallback), has exactly one `<h1>` (this repo's own accessibility convention —
 * see the front end's `AGENTS.md`, "Every page has exactly one `<h1>`"), leaks no
 * literal "undefined"/"NaN" into the markup, and throws nothing.
 *
 * `routes.mjs` fell into two traps worth re-stating here, because a Playwright
 * `waitForURL`/`toHaveURL` assertion can repeat either one just as easily as a
 * bare string match did: a gated route that bounces to its own `/login` page
 * still returns 200 with one `<h1>` (the login page's), so a check that only
 * looks at status and heading count passes while checking nothing; and clinician
 * and facility session state must never leak into a public-route check or the
 * public half of this run would be exercising a signed-in header/nav instead of
 * an anonymous one.
 */

const dynamicRoutes = resolveDynamicRoutes()

async function checkRendered(page: import('@playwright/test').Page, path: string) {
  const problems = collectPageErrors(page)
  const response = await page.goto(path)
  expect(response?.ok(), `${path} should respond 2xx`).toBeTruthy()

  const headings = page.locator('h1')
  await expect(headings).toHaveCount(1)

  const bodyText = await page.locator('body').innerText()
  expect(bodyText.length, 'page should render real content, not an empty shell').toBeGreaterThan(50)
  expect(bodyText).not.toMatch(/\bundefined\b/)
  expect(bodyText).not.toMatch(/\bNaN\b/)

  expect(problems(), `console/page errors on ${path}`).toEqual([])
}

test.describe('public routes render', () => {
  for (const path of [...PUBLIC_ROUTES, ...dynamicRoutes]) {
    test(`loads: ${path}`, async ({ page }) => {
      await checkRendered(page, path)
    })
  }
})

test.describe('clinician routes render for a signed-in clinician', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsClinician(page)
  })

  for (const path of CLINICIAN_ROUTES) {
    test(`loads: ${path}`, async ({ page }) => {
      await checkRendered(page, path)
      // A gated route that silently bounced to its login page still renders an
      // h1 and still returns 200 — compare the landed URL, not the heading.
      expect(new URL(page.url()).pathname.endsWith('/login'), 'should not have been redirected to login').toBe(false)
    })
  }
})

test.describe('facility routes render for a signed-in facility user', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsFacility(page)
  })

  const facilityDynamicRoutes = [resolveFacilityApplicationRoute(), resolveFacilityTemplateRoute()].filter(
    (path): path is string => path !== null,
  )

  for (const path of [...FACILITY_ROUTES, ...facilityDynamicRoutes]) {
    test(`loads: ${path}`, async ({ page }) => {
      await checkRendered(page, path)
      expect(new URL(page.url()).pathname.endsWith('/login'), 'should not have been redirected to login').toBe(false)
    })
  }
})

test.describe('unresolvable slugs render the not-found page, not a crash', () => {
  for (const path of NOT_FOUND_ROUTES) {
    test(`404s cleanly: ${path}`, async ({ page }) => {
      const problems = collectPageErrors(page)
      await page.goto(path)
      // NotFoundPage's own heading — see src/pages/NotFoundPage.tsx.
      await expect(page.getByRole('heading', { name: 'Page not found', level: 1 })).toBeVisible()
      expect(problems()).toEqual([])
    })
  }
})

test('home page has the expected primary navigation', async ({ page }) => {
  await page.goto('/')
  const nav = page.getByRole('navigation', { name: 'Main' })
  await expect(nav).toBeVisible()
  await expect(nav.getByRole('link', { name: 'Search jobs' })).toBeVisible()

  // The footer repeats "Sign in" in both its "For clinicians" and "For
  // facilities" columns (Footer.tsx), so an unscoped getByRole('link', { name:
  // 'Sign in' }) on the whole page is a strict-mode violation — scope to the
  // header itself (the <header> landmark's implicit "banner" role).
  const banner = page.getByRole('banner')
  await expect(banner.getByRole('link', { name: 'For facilities' })).toBeVisible()
  await expect(banner.getByRole('link', { name: 'Sign in' })).toBeVisible()
})

test('footer links resolve to real pages', async ({ page }) => {
  await page.goto('/')
  const footer = page.locator('footer')
  await expect(footer).toBeVisible()
  await footer.getByRole('link', { name: 'Privacy', exact: true }).click()
  await expect(page).toHaveURL(/\/privacy/)
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
})

test('dark mode toggle switches the theme without an error', async ({ page }) => {
  const problems = collectPageErrors(page)
  await page.goto('/')
  const toggle = page.getByRole('button', { name: /switch to (dark|light) mode/i })
  await toggle.click()
  await expect(page.locator('html')).toHaveAttribute('data-theme', /dark|light/)
  expect(problems()).toEqual([])
})

/**
 * A facility session removes the specialty/location menus and the "Search jobs"
 * link from the main nav entirely (`Header.tsx`'s `isFacility` branch) — a
 * facility user is never a job seeker, and a nav full of dead ends for them is
 * the exact failure the front end's own `AGENTS.md` says this two-sided split
 * exists to avoid. Worth its own assertion: a regression here would not fail
 * any `loads:` case above, since the facility nav still renders *something*.
 */
test('a signed-in facility user gets the facility nav, not the job-seeker nav', async ({ page }) => {
  await loginAsFacility(page)
  await page.goto('/facility')
  const nav = page.getByRole('navigation', { name: 'Main' })
  await expect(nav.getByRole('link', { name: 'Dashboard' })).toBeVisible()
  await expect(nav.getByRole('link', { name: 'Postings' })).toBeVisible()
  await expect(nav.getByRole('link', { name: 'Search jobs' })).toHaveCount(0)
})
