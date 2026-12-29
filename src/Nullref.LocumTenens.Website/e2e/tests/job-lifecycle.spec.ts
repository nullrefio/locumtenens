import type { Page } from '@playwright/test'
import { test, expect, fieldControl, loginAsFacility } from '../fixtures'

/**
 * The job status lifecycle (Draft → Published → Paused/Filled/Closed),
 * duplication and bulk status changes on `/facility/jobs`
 * (`JobsPage.tsx`/`JobEditPage.tsx`), added in the hiring-workflow feature
 * port. `facility-flows.spec.ts` covers publish/edit/take-down; this file
 * covers what moved in *underneath* those tests — the postings list is now a
 * card grid (`.posting-card`), not the `<table>`/`<tr>` layout it used to be
 * (see this file and `facility-flows.spec.ts`'s own updated locators) — plus
 * the lifecycle actions that don't exist at all in that older file: pausing,
 * marking filled, duplicating, and the multi-select bulk bar.
 */

async function fillRequiredJobFields(page: Page, title: string) {
  await fieldControl(page, 'Job title').fill(title)
  await fieldControl(page, 'Specialty').selectOption({ index: 1 })
  await fieldControl(page, 'Credential required').selectOption({ index: 1 })
  await fieldControl(page, 'Duration type').selectOption({ index: 1 })
  await fieldControl(page, 'State').selectOption({ index: 1 })
  await fieldControl(page, 'City').fill('Atlanta')

  const startDate = new Date(Date.now() + 21 * 24 * 60 * 60 * 1000).toISOString().slice(0, 10)
  await fieldControl(page, 'Start date').fill(startDate)
  await fieldControl(page, 'Length in weeks').fill('13')
  await fieldControl(page, 'Rate').fill('120')
}

async function publishJob(page: Page, title: string) {
  await page.goto('/facility/jobs/new')
  await fillRequiredJobFields(page, title)
  await page.getByRole('button', { name: 'Publish now' }).click()
  await expect(page).toHaveURL('/facility/jobs', { timeout: 15_000 })
  await expect(page.locator('.posting-card', { hasText: title })).toBeVisible({ timeout: 15_000 })
}

test.describe('signed in as the demo facility user', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsFacility(page)
  })

  test('a published posting can be paused, then republished', async ({ page }) => {
    const title = `Playwright lifecycle posting ${Date.now()}`
    await publishJob(page, title)

    const card = page.locator('.posting-card', { hasText: title })
    await card.getByRole('button', { name: 'Pause' }).click()
    await expect(card.getByText('Paused')).toBeVisible({ timeout: 10_000 })

    await card.getByRole('button', { name: 'Publish' }).click()
    // The badge reads "Live", not "Published" — StatusPills.tsx: "'Live' rather than
    // 'Published' everywhere a recruiter reads it — it answers the question they have."
    // (the move-to-Published *button* is still labeled "Publish", which is what was just clicked.)
    await expect(card.getByText('Live', { exact: true })).toBeVisible({ timeout: 10_000 })
  })

  test('a published posting can be marked filled', async ({ page }) => {
    const title = `Playwright filled posting ${Date.now()}`
    await publishJob(page, title)

    const card = page.locator('.posting-card', { hasText: title })
    await card.getByRole('button', { name: 'Mark filled' }).click()
    // exact: true, matching the sibling test's own 'Published' check just above —
    // this test's own title text can itself contain the word (as it does here:
    // "Playwright filled posting ..."), so a substring match also catches the
    // title link, not just the status chip.
    await expect(card.getByText('Filled', { exact: true })).toBeVisible({ timeout: 10_000 })
    // Filled can still go back to Published or be Closed — it is not terminal.
    await expect(card.getByRole('button', { name: 'Publish' })).toBeVisible()
    await expect(card.getByRole('button', { name: 'Close' })).toBeVisible()
  })

  test('duplicating a posting opens a new draft with the same content', async ({ page }) => {
    const title = `Playwright original posting ${Date.now()}`
    await publishJob(page, title)

    const card = page.locator('.posting-card', { hasText: title })
    await card.getByRole('button', { name: `Duplicate ${title}` }).click()
    await expect(page).toHaveURL(/\/facility\/jobs\/[^/]+$/, { timeout: 15_000 })
    await expect(fieldControl(page, 'Job title')).toHaveValue(title)
  })

  test('bulk-moving two selected postings changes both at once', async ({ page }) => {
    const titleA = `Playwright bulk A ${Date.now()}`
    const titleB = `Playwright bulk B ${Date.now()}`
    await publishJob(page, titleA)
    await publishJob(page, titleB)

    await page.locator('.posting-card', { hasText: titleA }).getByRole('checkbox').check()
    await page.locator('.posting-card', { hasText: titleB }).getByRole('checkbox').check()

    // Scoped to the bulk-selection bar's own count badge — a bare page-wide
    // `getByText('2', { exact: true })` is a strict-mode violation once the
    // postings list has enough rows to paginate: the pager's own "2" page
    // button (`.pager-btn`) matches the same text as `.bulk-bar`'s `<strong
    // className="num">` count.
    await expect(page.locator('.bulk-bar').getByText('2', { exact: true })).toBeVisible()
    await page.getByRole('combobox', { name: 'Move the selected postings to' }).selectOption('Paused')
    await page.getByRole('button', { name: 'Apply' }).click()

    await expect(page.getByText(/2 postings moved\./)).toBeVisible({ timeout: 10_000 })
    await expect(page.locator('.posting-card', { hasText: titleA }).getByText('Paused')).toBeVisible()
    await expect(page.locator('.posting-card', { hasText: titleB }).getByText('Paused')).toBeVisible()
  })
})
