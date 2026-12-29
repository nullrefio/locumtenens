import { test, expect, loginAsClinician, loadedJobRow } from '../fixtures'

/**
 * Signed in as the demo clinician, against whatever jobs the seed (mock or real)
 * happens to have — these don't depend on a job created earlier in the same run,
 * unlike the cross-role journey in `pipeline.spec.ts`. Mirrors the therapy board's
 * `candidate-flows.spec.ts` in spirit; several of its cases don't carry over
 * as-is — see the inline notes below for what's different here and why.
 */

test.describe('signed in as the demo clinician', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsClinician(page)
  })

  test('can save a job from the results list', async ({ page }) => {
    await page.goto('/jobs')
    // A job the demo account hasn't already saved/applied to would be a cleaner
    // starting point, but the save button toggles either way — re-running this
    // against a kept server just clicks it back off, which is still a pass.
    const firstRow = loadedJobRow(page).first()
    await expect(firstRow).toBeVisible({ timeout: 15_000 })
    const saveButton = firstRow.locator('.save-btn')
    const wasSaved = (await saveButton.getAttribute('aria-pressed')) === 'true'
    await saveButton.click()
    await expect(saveButton).toHaveAttribute('aria-pressed', wasSaved ? 'false' : 'true')
  })

  test('can apply to a job and then withdraw it', async ({ page }) => {
    await page.goto('/jobs')
    // The first row with a "View job" link (not yet applied to) rather than a
    // hard-coded position — an "Applied"/"Withdrawn" chip replaces that link
    // once the demo account has already gone through this job (JobRow.tsx).
    const openRow = loadedJobRow(page).filter({ has: page.getByRole('link', { name: 'View job' }) }).first()
    await expect(openRow).toBeVisible({ timeout: 15_000 })
    const jobTitle = await openRow.locator('.job-row-title').innerText()
    await openRow.locator('.job-row-title').click()
    await expect(page).toHaveURL(/\/job-/)

    await page.getByRole('link', { name: 'Apply now' }).click()
    await expect(page).toHaveURL(/\/clinician\/apply\//)
    await page.getByRole('button', { name: 'Start from a draft' }).click()
    await page.getByRole('button', { name: 'Submit application' }).click()
    await expect(page).toHaveURL('/clinician/applications', { timeout: 15_000 })

    // By the job title just applied to, not `.first()` — against the real seeded
    // account, `MockDataSeeder.RebaseTimestampsToToday` can leave an older,
    // already-withdrawn application dated "today" too, which sorts ahead of a
    // brand new one if a reseed happened more recently than this run's own
    // apply click. Matching on title is immune to that ordering entirely.
    const row = page.locator('.applicant', { hasText: jobTitle }).first()
    await row.getByRole('button', { name: 'Withdraw' }).click()
    // The confirmation dialog's own button carries the same accessible name —
    // scope to the dialog rather than matching the row's button again.
    await page.getByRole('dialog').getByRole('button', { name: 'Withdraw' }).click()
    await expect(row.getByText('Withdrawn')).toBeVisible({ timeout: 15_000 })
  })

  test('can update the profile and see the save confirmed', async ({ page }) => {
    await page.goto('/clinician/account')
    const headline = page.locator('label.field').filter({ has: page.locator('span.field-label', { hasText: /^Headline$/ }) }).locator('input, textarea')
    await expect(headline).toBeVisible()
    await headline.fill(`Playwright-updated headline ${Date.now()}`)
    await page.getByRole('button', { name: 'Save profile' }).click()
    await expect(page.getByText('Profile saved.')).toBeVisible({ timeout: 15_000 })
  })

  test('saved jobs, alerts, resume, messages and applications pages all load', async ({ page }) => {
    for (const path of [
      '/clinician/applications',
      '/clinician/saved',
      '/clinician/alerts',
      '/clinician/resume',
      '/clinician/messages',
    ]) {
      await page.goto(path)
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
    }
  })
})
