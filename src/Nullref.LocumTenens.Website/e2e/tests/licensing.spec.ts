import { test, expect, collectPageErrors, loginAsClinician } from '../fixtures'
import type { APIRequestContext, Page } from '@playwright/test'

/**
 * The License Planner (`/licensing`, `/licensing/:discipline`, `/licensing/:discipline/:state`),
 * plus its two signed-in touches: the caller's path on a job page and the "add this license"
 * link back to the credentials form.
 *
 * It needs the licensing endpoints and their seeded compacts. Every test first asks the API for
 * them and skips, rather than fails, when the build under test does not have the feature or the
 * seed is absent, the same convention as the other data-dependent specs.
 */

interface Compact {
  code: string
  kind: string
  disciplineSlugs: string[]
}

async function seededCompacts(request: APIRequestContext): Promise<Compact[]> {
  const res = await request.get('/api/v1/licensing/compact').catch(() => null)
  if (!res || !res.ok()) return []
  const body = (await res.json()) as { items?: Compact[] }
  return body.items ?? []
}

async function sessionToken(page: Page): Promise<string | null> {
  return page.evaluate(() => {
    try {
      return (JSON.parse(localStorage.getItem('locumtenens.session') ?? 'null') as { token?: string } | null)?.token ?? null
    } catch {
      return null
    }
  })
}

test.describe('the public tool', () => {
  test('shows the map, the table alternative, the legend and the disclaimer', async ({ page, request }) => {
    const compacts = await seededCompacts(request)
    test.skip(compacts.length === 0, 'No licensing seed data on this API build')

    const problems = collectPageErrors(page)
    await page.goto('/licensing')
    await expect(page.getByRole('heading', { level: 1, name: 'License Planner' })).toBeVisible()

    // The map is there once the plan arrives.
    await expect(page.locator('svg.lp-map')).toBeVisible({ timeout: 15_000 })
    await expect(page.locator('svg.lp-map .lp-tile').first()).toBeVisible()

    // The table is the accessible alternative: same states, one row each, a path chip per row.
    await page.getByRole('button', { name: 'Table', exact: true }).click()
    await expect(page.getByRole('table')).toBeVisible()
    expect(await page.locator('table.lp-table tbody tr').count()).toBeGreaterThan(40)

    // Legend wording is derived from the kind: an expedited route is explicitly not a license.
    const legend = page.getByRole('region', { name: 'Legend' })
    await expect(legend.getByText('Faster application')).toBeVisible()
    await expect(legend.getByText(/You are not licensed there yet/)).toBeVisible()

    await expect(page.getByText(/not legal advice/i).first()).toBeVisible()
    await expect(page.getByText(/As of /).first()).toBeVisible()
    expect(problems()).toEqual([])
  })

  test('ticking a state marks it licensed', async ({ page, request }) => {
    const compacts = await seededCompacts(request)
    test.skip(compacts.length === 0, 'No licensing seed data on this API build')

    await page.goto('/licensing?discipline=nurse-practitioner')
    await expect(page.locator('svg.lp-map')).toBeVisible({ timeout: 15_000 })
    await page.locator('.lp-state-picker').getByLabel('TX', { exact: true }).check()
    await expect(page).toHaveURL(/held=TX/)
    await expect(page.locator('svg.lp-map .lp-already')).toHaveCount(1, { timeout: 15_000 })
  })

  test('a compact page lists issuing and coming states separately', async ({ page, request }) => {
    const compacts = await seededCompacts(request)
    test.skip(compacts.length === 0, 'No licensing seed data on this API build')

    const slug = compacts[0].disciplineSlugs[0]
    test.skip(!slug, 'The first seeded compact covers no credential')
    await page.goto(`/licensing/${slug}`)
    await expect(page.getByRole('heading', { level: 1 })).toContainText('licensing and compacts')
    await expect(page.getByRole('heading', { name: /^Issuing now/ }).first()).toBeVisible({ timeout: 15_000 })
  })

  test('a state page shows the board and links to the open jobs', async ({ page, request }) => {
    const compacts = await seededCompacts(request)
    test.skip(compacts.length === 0, 'No licensing seed data on this API build')

    await page.goto('/licensing/nurse-practitioner/texas')
    await expect(page.getByRole('heading', { level: 1 })).toContainText('Texas')
    const jobs = page.getByRole('link', { name: /jobs in Texas/ })
    await expect(jobs).toBeVisible({ timeout: 15_000 })
    await expect(jobs).toHaveAttribute('href', '/nurse-practitioner-jobs/texas')
    await expect(page.getByText(/not legal advice/i).first()).toBeVisible()
    // Missing figures are omitted, never zero.
    await expect(page.getByText('$0', { exact: true })).toHaveCount(0)
  })

  test('/locations/:state links to the licensing page', async ({ page }) => {
    await page.goto('/locations/texas')
    const link = page.locator('a[href^="/licensing/"][href$="/texas"]').first()
    await expect(link).toBeVisible({ timeout: 15_000 })
  })
})

test.describe('signed in as the demo clinician', () => {
  test('the job page shows the caller path for a seeded compact nurse', async ({ page, request }) => {
    const compacts = await seededCompacts(request)
    test.skip(compacts.length === 0, 'No licensing seed data on this API build')

    await loginAsClinician(page)
    const token = await sessionToken(page)
    test.skip(!token, 'Could not read the clinician session')
    const auth = { Authorization: `Bearer ${token}` }

    const disciplines = ((await (await request.get('/api/v1/data/discipline')).json()) as {
      items: { id: string; slug: string }[]
    }).items

    // Find any credential where the demo clinician has a non-trivial path into a state with a job.
    let target: { job: Record<string, string>; path: string } | null = null
    for (const compact of compacts) {
      for (const slug of compact.disciplineSlugs) {
        const plan = await request.get(`/api/v1/licensing/mine?disciplineSlug=${slug}`, { headers: auth })
        if (!plan.ok()) continue
        const body = (await plan.json()) as { results: { stateId: string; path: string }[] }
        const hit = body.results.find((r) =>
          ['AlreadyLicensed', 'CoveredByMultistate', 'CompactPrivilege', 'CompactExpedited'].includes(r.path),
        )
        const discipline = disciplines.find((d) => d.slug === slug)
        if (!hit || !discipline) continue
        const jobs = await request.get(
          `/api/v1/jobs/search?disciplineFilter=${discipline.id}&stateFilter=${hit.stateId}&pageSize=1`,
        )
        if (!jobs.ok()) continue
        const items = ((await jobs.json()) as { items: Record<string, string>[] }).items
        if (items.length > 0) {
          target = { job: items[0], path: hit.path }
          break
        }
      }
      if (target) break
    }
    test.skip(!target, 'The demo clinician has no compact or license path into a state with an open job')

    const { job } = target!
    await page.goto(`/${job.specialtySlug}-jobs/${job.disciplineSlug}/${job.stateSlug}/job-${job.referenceId}`)
    const badge = page.getByTestId('job-license-path')
    await expect(badge).toBeVisible({ timeout: 15_000 })
    await expect(badge).toContainText(/licensed here|compact license covers|practice privilege|Eligible through/)
  })

  test('the add-this-license link opens the credentials form with the state and credential chosen', async ({ page, request }) => {
    const compacts = await seededCompacts(request)
    test.skip(compacts.length === 0, 'No licensing seed data on this API build')

    await loginAsClinician(page)
    await page.goto('/licensing/nurse-practitioner/texas')
    const add = page.getByRole('link', { name: /already hold this license/i })
    await expect(add).toBeVisible({ timeout: 15_000 })
    await add.click()

    await expect(page).toHaveURL(/\/clinician\/credentials/)
    await expect(page.getByRole('heading', { level: 1, name: 'Credentials' })).toBeVisible()
    const dialog = page.getByRole('dialog')
    await expect(dialog.getByText('Add a license').first()).toBeVisible({ timeout: 15_000 })
    // Both selects arrive chosen, not on "Select…".
    await expect(dialog.locator('select').nth(0)).not.toHaveValue('')
    await expect(dialog.locator('select').nth(1)).not.toHaveValue('')
    // The one-shot query string is consumed, so a reload does not reopen it.
    await expect(page).not.toHaveURL(/addLicense/)

    // Leave without saving: this test must not add rows to the shared demo account.
    await page.keyboard.press('Escape')
    await expect(dialog).toHaveCount(0)
  })

  test('the Where can I work panel is on the credentials page', async ({ page, request }) => {
    const compacts = await seededCompacts(request)
    test.skip(compacts.length === 0, 'No licensing seed data on this API build')

    await loginAsClinician(page)
    await page.goto('/clinician/credentials')
    await expect(page.getByRole('heading', { level: 2, name: 'Where can I work?' })).toBeVisible({ timeout: 15_000 })

    // Each compact route offers "Add this license" back to the existing form. Not every seed has one.
    const link = page.getByRole('link', { name: /^Add this license/ }).first()
    if (await link.isVisible().catch(() => false)) {
      await link.click()
      await expect(page.getByRole('dialog').getByText('Add a license').first()).toBeVisible({ timeout: 15_000 })
    }
  })
})
