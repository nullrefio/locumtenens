import { test, expect, fieldControl } from '../fixtures'

/**
 * The forgot/reset-password pair (`PasswordPages.tsx`), added in the
 * hiring-workflow feature port and never covered here before. One component
 * pair backs both `/clinician/...` and `/facility/...` — `PasswordService`
 * answers identically whether or not the address is on file, so there is
 * nothing to assert about a "real" vs. "unknown" email; the point of these
 * tests is the page mechanics (the always-say-sent response, client-side
 * mismatch validation, the token/email fields staying editable) not the mail
 * delivery this suite cannot observe.
 *
 * Neither `ClinicianLoginPage` nor `FacilityLoginPage` currently link to their
 * own forgot-password page (no "Forgot your password?" link in either
 * component) even though the route works when reached directly — see this
 * file's own `AGENTS.md`/handover notes. These tests reach the pages by URL,
 * the only way a user can reach them today.
 */

for (const user of ['clinician', 'facility'] as const) {
  test.describe(`${user} forgot/reset password`, () => {
    test(`the forgot-password form always reports success, whether or not the address is on file`, async ({
      page,
    }) => {
      await page.goto(`/${user}/forgot-password`)
      await expect(page.getByRole('heading', { level: 1, name: 'Forgot your password' })).toBeVisible()

      await fieldControl(page, 'Email address').fill('definitely-not-a-real-address@example.com')
      await page.getByRole('button', { name: 'Send the link' }).click()

      await expect(page.getByText(/a reset link is on its way/i)).toBeVisible({ timeout: 10_000 })
      await expect(page.getByRole('link', { name: 'Back to sign in' })).toHaveAttribute(
        'href',
        `/${user}/login`,
      )
    })

    test('the reset form renders with no ?token= in the URL and blocks a mismatched confirmation', async ({
      page,
    }) => {
      // Deliberate: a mail client can mangle the link, so the form has to work
      // with nothing prefilled at all (see PasswordPages.tsx's own comment).
      await page.goto(`/${user}/reset-password`)
      await expect(page.getByRole('heading', { level: 1, name: 'Set a new password' })).toBeVisible()

      await fieldControl(page, 'Email address').fill(`${user}1@test.com`)
      await fieldControl(page, 'Code from the link').fill('whatever-code-was-in-the-email')
      await fieldControl(page, 'New password').fill('correcthorsebattery9')
      await fieldControl(page, 'Type it again').fill('somethingElse9')

      await expect(page.getByText('These two do not match.')).toBeVisible()
      const submit = page.getByRole('button', { name: 'Set my password' })
      await expect(submit).toBeDisabled()
    })

    test('the seat-invitation link renders the "accept your invitation" copy instead', async ({ page }) => {
      await page.goto(`/${user}/reset-password?invitation=1`)
      await expect(page.getByRole('heading', { level: 1, name: 'Accept your invitation' })).toBeVisible()
      await expect(page.getByRole('button', { name: 'Activate my seat' })).toBeVisible()
    })
  })
}
