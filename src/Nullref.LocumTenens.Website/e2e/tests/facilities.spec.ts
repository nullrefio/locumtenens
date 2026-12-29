import { test, expect, collectPageErrors, loadedJobRow } from '../fixtures'

/**
 * `/facilities` and `/facilities/:slug` — another page with no therapy-board
 * counterpart. `FacilityPage.tsx`'s own comment explains why it exists: "a
 * clinician who likes one assignment at a hospital very often wants the
 * other three," and it gives a facility something to link to from their own
 * careers page. It reuses the same `FilterPanel`/`ResultsView` as `/jobs`, just
 * locked to one facility (`useJobSearch({ facilityFilter: [facility.facilityId] })`).
 */

test('the facility directory links through to a facility page filtered to its own jobs', async ({ page }) => {
  const problems = collectPageErrors(page)
  await page.goto('/facilities')
  await expect(page.getByRole('heading', { name: 'Facilities hiring now', level: 1 })).toBeVisible()

  const firstTile = page.locator('.tile').first()
  await expect(firstTile).toBeVisible({ timeout: 15_000 })
  const facilityName = (await firstTile.locator('b').innerText()).trim()

  await firstTile.click()
  await expect(page).toHaveURL(/\/facilities\//)
  await expect(page.getByRole('heading', { level: 1 })).toHaveText(facilityName)

  // Every job row on this page should be a real, loaded one — a facility page
  // that somehow showed a stuck skeleton would still have "loaded" if this
  // only checked for `.job-row` at all, which is why `loadedJobRow` filters
  // to rows with a real title (see fixtures.ts).
  const rows = loadedJobRow(page)
  // ResultsView's own empty state (components/Results.tsx) — shared with /jobs.
  const emptyState = page.getByText('No jobs match those filters')
  // Wait for the search to actually settle before branching: a bare
  // `rows.count()` reads whatever's in the DOM *right now*, which while the
  // request is still in flight is zero regardless of how many jobs this
  // facility actually has — that raced the empty-state branch below even on a
  // facility with hundreds of open jobs. `.or()` waits for whichever of the
  // two real end states shows up first.
  await expect(rows.first().or(emptyState)).toBeVisible({ timeout: 15_000 })
  if (await rows.count()) {
    await expect(rows.first()).toBeVisible()
  } else {
    await expect(emptyState).toBeVisible()
  }

  expect(problems()).toEqual([])
})

test('an unknown facility slug renders the not-found page', async ({ page }) => {
  await page.goto('/facilities/definitely-not-a-real-facility-zzzqqq')
  await expect(page.getByRole('heading', { name: 'Page not found', level: 1 })).toBeVisible()
})
