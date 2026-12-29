import { test, expect, fieldControl, loginAsFacility, DEMO_FACILITY } from '../fixtures'

/**
 * See the note at the top of `clinician-auth.spec.ts`: `FacilityLoginPage` does
 * not check the session either, so there is no "already signed in" redirect or
 * cross-side notice to port from the therapy board's `facility-auth.spec.ts`.
 */

test('a wrong password shows an inline error and does not navigate away', async ({ page }) => {
  await page.goto('/facility/login')
  await fieldControl(page, 'Work email').fill(DEMO_FACILITY.email)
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
  await expect(page).toHaveURL(/\/facility\/login/)
})

test('signing in as the demo facility user lands on the facility dashboard', async ({ page }) => {
  await loginAsFacility(page)
  await expect(page).toHaveURL(/\/facility\/?$/)
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible()
})

test('an unauthenticated visitor hitting a protected facility route is bounced to login', async ({
  page,
}) => {
  await page.goto('/facility/jobs')
  await expect(page).toHaveURL(/\/facility\/login\?next=%2Ffacility%2Fjobs/)
})

test('signing out returns the visitor to a signed-out state', async ({ page }) => {
  await loginAsFacility(page)
  await page.getByRole('button', { name: 'Account menu' }).click()
  await page.getByRole('menuitem', { name: /sign out/i }).click()
  await page.goto('/facility/jobs')
  await expect(page).toHaveURL(/\/facility\/login/)
})
