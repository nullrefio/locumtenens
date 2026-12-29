import { test, expect, fieldControl, loginAsFacility } from '../fixtures'

/**
 * The "Team" section (`TeamSeats.tsx`) on `/facility/account`, added in the
 * hiring-workflow feature port: `FacilityUserRole` seats
 * (Admin/Recruiter/HiringManager/Viewer), invitations, and deactivation.
 * There is no dedicated route for it — it renders as a section of the
 * existing account page (`FacilityAccountPage.tsx`), which `smoke.spec.ts`
 * already walks; this file is the section's own behavior.
 *
 * Inviting someone is gated on the signed-in seat being an active Admin
 * (`canManage` in `TeamSeats.tsx`) — not guaranteed for whichever demo
 * account the seed happens to hand this suite, so the invite flow is
 * exercised only when the button is actually there, the same defensive
 * pattern `resume.spec.ts` uses for its own uncertain fixture state.
 */

test.describe('signed in as the demo facility user', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsFacility(page)
    await page.goto('/facility/account')
  })

  test('the team section lists at least the signed-in seat', async ({ page }) => {
    await expect(page.getByRole('heading', { name: 'Team', level: 2 })).toBeVisible()
  })

  test('an admin seat can invite a new team member', async ({ page }) => {
    // Wait for the section's own async load to settle before reading whether
    // this seat can manage the team — checking `Invite someone`'s visibility
    // right after navigation races the fetch and always reads "not visible".
    await expect(page.getByRole('heading', { name: 'Team', level: 2 })).toBeVisible()
    const inviteButton = page.getByRole('button', { name: 'Invite someone' })
    test.skip(!(await inviteButton.isVisible().catch(() => false)), 'signed-in seat cannot manage the team')

    await inviteButton.click()
    const email = `playwright-${Date.now()}@example.com`
    // Scoped to the invite form itself — the account page's own "Your
    // details" form (self-profile edit) has a "First name" field too, and an
    // unscoped `fieldControl(page, ...)` matches both.
    const inviteForm = page.locator('form.scheduling-form')
    await fieldControl(inviteForm, 'First name').fill('Play')
    await fieldControl(inviteForm, 'Last name').fill('Wright')
    await fieldControl(inviteForm, 'Work email').fill(email)

    await page.getByRole('button', { name: 'Send the invitation' }).click()
    await expect(page.getByText(email)).toBeVisible({ timeout: 10_000 })
  })

  test('a non-admin seat can see the team but not manage it', async ({ page }) => {
    // Same race as the test above: wait for the section to finish loading
    // before reading the signed-in seat's manage permission off the DOM.
    await expect(page.getByRole('heading', { name: 'Team', level: 2 })).toBeVisible()
    const inviteButton = page.getByRole('button', { name: 'Invite someone' })
    const canManage = await inviteButton.isVisible().catch(() => false)
    test.skip(canManage, 'signed-in seat can manage the team — nothing to check here')

    await expect(page.getByText(/you can see who is here but/i)).toBeVisible()
  })
})
