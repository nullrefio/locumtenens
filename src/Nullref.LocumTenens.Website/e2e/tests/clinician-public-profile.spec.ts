import { test, expect, loginAsClinician, loginAsFacility, collectPageErrors } from '../fixtures'

/**
 * The public clinician profile at `/lt/{slug}`, added by the
 * clinician-public-profile feature port. `smoke.spec.ts` already walks the
 * page itself (via `resolveDynamicRoutes()`'s `/lt/{slug}` entry — see
 * `global-setup.ts`), so this file is about behavior the generic "one h1, no
 * errors" smoke pass can't check: what it does and does not show, and the
 * "open in a new tab" links the handover doc says were added elsewhere.
 */

test('the public profile shows career content but never contact details', async ({ page }) => {
  // Sign in once to read the demo clinician's own slug off their profile — the
  // API deliberately has no "list clinicians" endpoint (see
  // `fetchClinicianPublicProfile`'s own comment in lib/api.ts), so the slug can
  // only be discovered through an authenticated session, the same constraint
  // `global-setup.ts` works around for the smoke pass.
  await loginAsClinician(page)
  await page.goto('/clinician/account')
  const slugMatch = await page
    .evaluate(() => JSON.parse(localStorage.getItem('locumtenens.session') ?? 'null'))
    .catch(() => null)
  test.skip(!slugMatch, 'no session found to resolve a slug from')

  // Simplest reliable path to the slug: the account page's own profile fetch
  // has already happened by the time it renders, and the public profile page
  // itself is what actually matters here — fetch the slug straight from the
  // API the page uses, mirroring global-setup.ts.
  const profile = await page.evaluate(async () => {
    const session = JSON.parse(localStorage.getItem('locumtenens.session') ?? '{}')
    const res = await fetch('/api/v1/clinician/profile', {
      headers: { Authorization: `Bearer ${session.accessToken}` },
    })
    return res.ok ? res.json() : null
  })
  test.skip(!profile?.slug, 'clinician profile has no slug to visit')

  const problems = collectPageErrors(page)
  await page.goto(`/lt/${profile.slug}`)
  await expect(page.getByRole('heading', { level: 1 })).toContainText(`${profile.firstName} ${profile.lastName}`)

  const body = await page.locator('body').innerText()
  // ClinicianPublicProfileModel deliberately excludes email, phone and any
  // identifying number (see the API controller's own comment) — a regression
  // that leaked one back in would not fail any existing assertion, since the
  // page still renders fine either way.
  expect(body).not.toContain(profile.email)
  if (profile.phoneMobile) expect(body).not.toContain(profile.phoneMobile)

  expect(problems()).toEqual([])
})

test('a made-up profile slug 404s cleanly', async ({ page }) => {
  const problems = collectPageErrors(page)
  await page.goto('/lt/not-a-real-clinician-slug')
  // ClinicianProfilePage.tsx passes its own copy to NotFoundPage rather than the default title.
  await expect(page.getByRole('heading', { name: 'That profile is not available', level: 1 })).toBeVisible()
  expect(problems()).toEqual([])
})

test.describe('links out to the public profile', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsClinician(page)
  })

  test('the facility messages pane can open a clinician\'s public profile in a new tab', async ({
    browser,
  }) => {
    // Needs the facility side of a conversation that has a clinician
    // participant with a resolvable slug — sign in as the facility user
    // instead, in a fresh context, and check the link is present when there is
    // at least one conversation.
    const context = await browser.newContext()
    const facilityPage = await context.newPage()
    await loginAsFacility(facilityPage)
    await facilityPage.goto('/facility/messages')

    const profileLinks = facilityPage.getByRole('link', {
      name: "Open this clinician's public profile in a new tab",
    })
    const count = await profileLinks.count()
    test.skip(count === 0, 'no conversations with a resolvable clinician profile link to check')

    await expect(profileLinks.first()).toHaveAttribute('target', '_blank')
    await expect(profileLinks.first()).toHaveAttribute('href', /^\/lt\//)
    await context.close()
  })
})
