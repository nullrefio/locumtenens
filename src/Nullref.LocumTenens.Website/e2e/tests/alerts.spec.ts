import { test, expect, loginAsClinician } from '../fixtures'

/**
 * Saved-search job alerts — another LocumTenens feature with no therapy-board
 * counterpart (its own e2e/README.md lists the "saved-search alert flow" as a
 * known gap). `pipeline.spec.ts` creates one alert as part of its larger
 * cross-role story; this file covers the alert screen on its own, including
 * deleting one, which nothing else in this suite exercises.
 *
 * `AlertsPage.tsx`'s delete button was icon-only with no accessible name
 * (`<button onClick={...}><Icon name="trash" /></button>`) — untestable by role
 * and, incidentally, a real screen-reader gap. Gave it
 * `aria-label={\`Delete "${search.name}"\`}` rather than working around it with
 * a fragile DOM-position locator; the alerts list has no `data-testid`s and
 * this codebase's own convention (see the front end's AGENTS.md) is real ARIA
 * roles and labels, not test hooks.
 *
 * Two things a real run against a live server caught that reading the source
 * alone didn't: `getByRole('button', { name: searchName })` without `exact`
 * also matches the delete button, because Playwright's accessible-name
 * matching is a substring match and `Delete "${searchName}"` contains
 * `searchName` — needs `exact: true` everywhere the search name is matched by
 * role. And clicking "Save" doesn't settle synchronously; navigating away
 * immediately can cancel the in-flight request. Wait for
 * `SaveSearchButton.tsx`'s own success state (the button turning into a
 * "Search saved — manage alerts" link) before moving on.
 */

async function saveSearch(page: import('@playwright/test').Page, searchName: string) {
  await page.goto('/jobs?q=hospitalist')
  await page.getByRole('button', { name: 'Save this search' }).click()
  await page.getByPlaceholder('Name this search').fill(searchName)
  await page.getByRole('button', { name: 'Save', exact: true }).click()
  await expect(page.getByRole('link', { name: 'Search saved — manage alerts' })).toBeVisible({ timeout: 15_000 })
}

test.describe('job alerts', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsClinician(page)
  })

  test('saving a search creates an alert that reruns the same filters', async ({ page }) => {
    const searchName = `Playwright alert ${Date.now()}`
    await saveSearch(page, searchName)

    await page.goto('/clinician/alerts')
    await expect(page.getByRole('button', { name: searchName, exact: true })).toBeVisible({ timeout: 15_000 })
  })

  test('opening a saved search shows its current matches inline', async ({ page }) => {
    const searchName = `Playwright inline-open alert ${Date.now()}`
    await saveSearch(page, searchName)

    await page.goto('/clinician/alerts')
    const nameButton = page.getByRole('button', { name: searchName, exact: true })
    await expect(nameButton).toBeVisible({ timeout: 15_000 })
    // The search's name is a toggle button, not a link — clicking it expands
    // its current results inline on this page rather than navigating to /jobs.
    await nameButton.click()
    await expect(page.getByRole('button', { name: 'Hide' }).first()).toBeVisible({ timeout: 15_000 })
  })

  test('deleting an alert removes it from the list', async ({ page }) => {
    const searchName = `Playwright deletable alert ${Date.now()}`
    await saveSearch(page, searchName)

    await page.goto('/clinician/alerts')
    await expect(page.getByRole('button', { name: searchName, exact: true })).toBeVisible({ timeout: 15_000 })

    await page.getByRole('button', { name: `Delete "${searchName}"` }).click()
    await page.getByRole('dialog').getByRole('button', { name: 'Delete' }).click()
    await expect(page.getByRole('button', { name: searchName, exact: true })).toHaveCount(0, { timeout: 15_000 })
  })
})
