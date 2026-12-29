import { test, expect, fieldControl, loginAsFacility } from '../fixtures'

/**
 * `/facility/templates` and `/facility/templates/new` (`TemplatesPage.tsx`,
 * `TemplateEditPage.tsx`), added in the hiring-workflow feature port: save the
 * shape of a posting once, reuse it as a start date and a click. Required
 * fields mirror `facility-flows.spec.ts`'s `fillRequiredJobFields` pattern —
 * pick the second `<option>` on every dropdown rather than a hard-coded label.
 */

test.describe('signed in as the demo facility user', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsFacility(page)
  })

  test('can create a template, use it to start a job, then delete the template', async ({ page }) => {
    await page.goto('/facility/templates/new')
    await expect(page.getByRole('heading', { level: 1, name: 'New template' })).toBeVisible()

    const name = `Playwright template ${Date.now()}`
    await fieldControl(page, 'Template name').fill(name)
    await fieldControl(page, 'Job title').fill('Hospitalist — Locum Tenens')
    await fieldControl(page, 'Specialty').selectOption({ index: 1 })
    await fieldControl(page, 'Credential required').selectOption({ index: 1 })
    await fieldControl(page, 'Duration type').selectOption({ index: 1 })

    await page.getByRole('button', { name: 'Create template' }).click()
    await expect(page).toHaveURL('/facility/templates', { timeout: 15_000 })
    await expect(page.getByRole('link', { name, exact: true })).toBeVisible({ timeout: 15_000 })

    // "Use" starts a new posting pre-filled from the template — worth
    // confirming it actually threads the template id through, not just that
    // the link exists.
    const row = page.locator('tr', { hasText: name })
    await row.getByRole('link', { name: 'Use' }).click()
    await expect(page).toHaveURL(/\/facility\/jobs\/new\?template=/, { timeout: 15_000 })
    await expect(fieldControl(page, 'Job title')).toHaveValue('Hospitalist — Locum Tenens')

    await page.goto('/facility/templates')
    const cleanupRow = page.locator('tr', { hasText: name })
    await cleanupRow.getByRole('button', { name: `Delete ${name}` }).click()
    await page.getByRole('button', { name: 'Delete', exact: true }).click()
    await expect(page.getByRole('link', { name, exact: true })).toHaveCount(0, { timeout: 10_000 })
  })

  test('the template form blocks a submit with required fields missing', async ({ page }) => {
    await page.goto('/facility/templates/new')
    await page.getByRole('button', { name: 'Create template' }).click()
    await expect(page).toHaveURL(/\/facility\/templates\/new/)
    const nameInput = fieldControl(page, 'Template name')
    const isValid = await nameInput.evaluate((el: HTMLInputElement) => el.checkValidity())
    expect(isValid).toBe(false)
  })
})
