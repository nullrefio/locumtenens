import { test, expect, fieldControl, loginAsFacility } from '../fixtures'

/**
 * `/facility/analytics` (`AnalyticsPage.tsx`), added in the hiring-workflow
 * feature port: time-to-fill and the other hiring metrics, filterable by date
 * window, specialty, credential and state. `smoke.spec.ts` already checks the
 * default and an explicit `?from=&to=` window both render (see `routes.ts`) —
 * this file checks the filter controls actually refetch, not just that the
 * page loads twice.
 */

test.describe('signed in as the demo facility user', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsFacility(page)
    await page.goto('/facility/analytics')
    await expect(page.getByRole('heading', { level: 1, name: 'Hiring analytics' })).toBeVisible()
  })

  test('the time to fill panel renders', async ({ page }) => {
    await expect(page.getByRole('heading', { name: 'Time to fill' })).toBeVisible()
  })

  test('narrowing to a specialty updates the URL and re-fetches without an error', async ({ page }) => {
    // Every filter drives `useSearchParams` + a `load` effect keyed on it
    // (`AnalyticsPage.tsx`) — no separate "apply"/"refresh" action to click.
    const requestPromise = page.waitForRequest((req) => /\/api\/.*analytic/i.test(req.url()))
    await fieldControl(page, 'Specialty').selectOption({ index: 1 })
    await requestPromise
    await expect(page).toHaveURL(/specialty=/)
  })

  test('an explicit date window is reflected back in the From/To fields', async ({ page }) => {
    await page.goto('/facility/analytics?from=2026-01-01&to=2026-03-31')
    await expect(fieldControl(page, 'From')).toHaveValue('2026-01-01')
    await expect(fieldControl(page, 'To')).toHaveValue('2026-03-31')
  })
})
