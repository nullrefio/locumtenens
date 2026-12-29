import { test, expect, fieldControl, loginAsClinician, DEMO_CLINICIAN } from '../fixtures'

/**
 * Unlike the therapy board's login pages, LocumTenens's `ClinicianLoginPage` does
 * not check `useAuth().session` at all (see `src/pages/clinician/LoginPage.tsx`)
 * — visiting `/clinician/login` while already signed in just re-renders the
 * sign-in form, and there is no "you're signed in as a facility user" cross-side
 * notice either. Those two the therapy board auth tests have no equivalent here and
 * are deliberately not ported; `Protected` in `App.tsx` is what gates the
 * *authenticated* routes, and that is what the redirect test below covers.
 */

test('a wrong password shows an inline error and does not navigate away', async ({ page }) => {
  await page.goto('/clinician/login')
  await fieldControl(page, 'Email').fill(DEMO_CLINICIAN.email)
  await fieldControl(page, 'Password').fill('definitely-wrong')
  await page.getByRole('button', { name: 'Sign in' }).click()

  // The mock's own login check (added while porting this suite — see
  // e2e/README.md's "Small fixes made along the way") returns "Incorrect email
  // or password.", but a first run against the real WebsiteApi showed it
  // answering a bad password with a bare 401 whose body surfaces as just
  // "Unauthorized" (src/lib/api.ts falls back to `body.title`). Accepting
  // either keeps this test meaningful against whichever is running rather than
  // asserting on wording this repo doesn't consistently produce yet.
  await expect(page.getByRole('alert')).toHaveText(/incorrect email or password|unauthorized/i)
  await expect(page).toHaveURL(/\/clinician\/login/)
})

test('signing in as the demo clinician lands on the clinician dashboard', async ({ page }) => {
  await loginAsClinician(page)
  await expect(page).toHaveURL(/\/clinician\/?$/)
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
})

test('an unauthenticated visitor hitting a protected clinician route is bounced to login', async ({
  page,
}) => {
  await page.goto('/clinician/applications')
  await expect(page).toHaveURL(/\/clinician\/login\?next=%2Fclinician%2Fapplications/)
})

test('signing out returns the visitor to a signed-out state', async ({ page }) => {
  await loginAsClinician(page)
  // Sign out lives in the header's account menu (Header.tsx's AccountMenu), not
  // on the account page itself — open the avatar menu first.
  await page.getByRole('button', { name: 'Account menu' }).click()
  await page.getByRole('menuitem', { name: /sign out/i }).click()
  await page.goto('/clinician/applications')
  await expect(page).toHaveURL(/\/clinician\/login/)
})
