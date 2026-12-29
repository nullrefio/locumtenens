import { test, expect, collectPageErrors, fieldControl, loadedJobRow } from '../fixtures'

/**
 * The public job-search path: `/jobs`'s filter panel, the results list it
 * drives, and drilling into a job's detail page. This is the path an anonymous
 * visitor and a search engine crawler both take, so it gets its own file rather
 * than living inside smoke.spec.ts.
 *
 * Unlike the therapy board's `/jobs`, this results page has no submit button —
 * `FilterPanel` (`components/Results.tsx`) patches the query string live as
 * each filter changes (see `useJobSearch()`), so every assertion here waits on
 * the URL or the results updating rather than clicking a "Search" button.
 */

test('filtering by state updates the URL and the results', async ({ page }) => {
  await page.goto('/jobs')
  await fieldControl(page, 'State').selectOption({ index: 1 })
  // jobSearch.ts's `toSearchParams` writes the state filter as a repeated `state`
  // param (`sp.getAll('state')` on the read side), not `stateIds` — that name is
  // only the in-memory filters object's own field name.
  await expect(page).toHaveURL(/[?&]state=/)
  await expect(page.locator('.results-count')).toBeVisible()
})

test('a keyword search round-trips through the URL', async ({ page }) => {
  await page.goto('/jobs')
  await fieldControl(page, 'Keywords').fill('hospitalist')
  await expect(page).toHaveURL(/[?&]q=hospitalist/)
})

test('a results page renders job rows with a working View job link', async ({ page }) => {
  const problems = collectPageErrors(page)
  await page.goto('/jobs')

  const firstRow = loadedJobRow(page).first()
  await expect(firstRow).toBeVisible({ timeout: 15_000 })
  await expect(firstRow.getByRole('link', { name: 'View job' })).toBeVisible()

  // Signed out, a clinician-only action (Save) does not render at all — see
  // JobRow.tsx's `isClinician` guard — rather than rendering and bouncing to
  // login the way the therapy board's equivalent button does. Worth asserting
  // directly: a regression that showed the button to an anonymous visitor
  // would not fail anything else in this suite.
  await expect(firstRow.locator('.save-btn')).toHaveCount(0)

  expect(problems()).toEqual([])
})

test('viewing a job detail page shows the full posting', async ({ page }) => {
  await page.goto('/jobs')
  const firstRow = loadedJobRow(page).first()
  await expect(firstRow).toBeVisible({ timeout: 15_000 })

  await firstRow.locator('.job-row-title').click()

  await expect(page).toHaveURL(/\/job-/)
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Apply now' })).toBeVisible()
})

test('Apply now from a job detail page sends a signed-out visitor to sign in first', async ({
  page,
}) => {
  await page.goto('/jobs')
  const firstRow = loadedJobRow(page).first()
  await expect(firstRow).toBeVisible({ timeout: 15_000 })
  await firstRow.locator('.job-row-title').click()
  await expect(page).toHaveURL(/\/job-/)

  await page.getByRole('link', { name: 'Apply now' }).click()
  // JobDetailPage builds this link itself (`isClinician ? .../apply/... :
  // .../login?next=...`) rather than relying on the apply route's own
  // ProtectedRoute redirect — see JobDetailPage.tsx.
  await expect(page).toHaveURL(/\/clinician\/login\?next=/)
})
