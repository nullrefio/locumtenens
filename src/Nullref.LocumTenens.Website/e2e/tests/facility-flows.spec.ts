import type { Page } from '@playwright/test'
import { test, expect, fieldControl, loginAsFacility } from '../fixtures'

/**
 * Fills the job editor's required fields (see `BLANK`/the `required` props in
 * `FacilityJobEditPage.tsx`: title, specialty, credential, job type, state,
 * start date, duration and pay). Picks the second `<option>` (index 1, after
 * the "Select…" placeholder) on every dropdown rather than a hard-coded label,
 * so this keeps working against a real, fully seeded taxonomy.
 *
 * Unlike the therapy board's job editor, this one has no section tabs to switch
 * between first — every field is on one scrollable form (`JobEditPage.tsx`
 * has a single `<form>` with plain `<section>` cards, not the therapy board's
 * `<fieldset>`-per-section-with-only-one-visible-at-a-time layout) — so there
 * is nothing to click open before filling a field.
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

test.describe('signed in as the demo facility user', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsFacility(page)
  })

  test('can publish a new job', async ({ page }) => {
    await page.goto('/facility/jobs/new')
    const title = `Playwright posting ${Date.now()}`
    await fillRequiredJobFields(page, title)
    await page.getByRole('button', { name: 'Publish now' }).click()
    await expect(page).toHaveURL('/facility/jobs', { timeout: 15_000 })
    // exact: true — the posting card's Applicants/Edit/Duplicate/Take down links
    // all carry the title in their own aria-label too (`Applicants for ${title}`, etc.),
    // and a substring match on the bare title resolves to all of them.
    await expect(page.getByRole('link', { name: title, exact: true })).toBeVisible({ timeout: 15_000 })
  })

  test('the job form blocks a submit with required fields missing', async ({ page }) => {
    await page.goto('/facility/jobs/new')
    // Every required field here is native HTML5 `required`, not app-level
    // validation with its own error text (there is no therapy-board-style
    // "Job title is required." message to assert on) — an empty submit is
    // blocked by the browser's own constraint validation, so the page never
    // navigates and the field itself reports invalid.
    await page.getByRole('button', { name: 'Publish now' }).click()
    await expect(page).toHaveURL(/\/facility\/jobs\/new/)
    const titleInput = fieldControl(page, 'Job title')
    const isValid = await titleInput.evaluate((el: HTMLInputElement) => el.checkValidity())
    expect(isValid, 'the empty, required Job title field should fail its own validation').toBe(false)
  })

  test('can edit an existing posting', async ({ page }) => {
    await page.goto('/facility/jobs/new')
    const title = `Playwright editable posting ${Date.now()}`
    await fillRequiredJobFields(page, title)
    await page.getByRole('button', { name: 'Publish now' }).click()
    await expect(page).toHaveURL('/facility/jobs', { timeout: 15_000 })

    // The title's own link goes to the public SEO page, not the edit form — the
    // pencil icon (title="Edit") is what opens `/facility/jobs/:id`. See this
    // repo's own AGENTS.md, "A posting's title link is not its edit link."
    //
    // The postings list is a card grid (`.posting-card` in `JobsPage.tsx`), not
    // a `<table>` — it was a `<tr>`-per-row table when this test was written;
    // fixed here after the hiring-workflow feature port reworked the layout
    // (see `job-lifecycle.spec.ts`'s own note on the same change).
    const row = page.locator('.posting-card', { hasText: title })
    await row.getByTitle('Edit').click()
    await expect(page).toHaveURL(/\/facility\/jobs\/[^/]+$/, { timeout: 15_000 })

    await fieldControl(page, 'Summary').fill('Edited by Playwright.')
    await page.getByRole('button', { name: 'Save changes' }).click()
    await expect(page).toHaveURL('/facility/jobs', { timeout: 15_000 })
  })

  test('can take a posting down', async ({ page }) => {
    await page.goto('/facility/jobs/new')
    const title = `Playwright removable posting ${Date.now()}`
    await fillRequiredJobFields(page, title)
    await page.getByRole('button', { name: 'Publish now' }).click()
    await expect(page).toHaveURL('/facility/jobs', { timeout: 15_000 })

    const row = page.locator('.posting-card', { hasText: title })
    await row.getByTitle('Take down').click()
    await page.getByRole('button', { name: 'Take it down' }).click()
    await expect(row).toHaveCount(0, { timeout: 15_000 })
  })

  test('applications, jobs and messages pages all load', async ({ page }) => {
    for (const path of ['/facility/applications', '/facility/jobs', '/facility/messages', '/facility/account']) {
      await page.goto(path)
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
    }
  })

  test('the dashboard quick action links to posting a job', async ({ page }) => {
    await page.goto('/facility')
    await page.getByRole('link', { name: 'Post a job' }).first().click()
    await expect(page).toHaveURL('/facility/jobs/new')
  })

  test('can update organization details', async ({ page }) => {
    await page.goto('/facility/account')
    await fieldControl(page, 'About').fill(`Updated by Playwright, ${Date.now()}.`)
    await page.getByRole('button', { name: 'Save organization' }).click()
  })
})
