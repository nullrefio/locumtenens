import { test, expect, loginAsClinician } from '../fixtures'

/**
 * `/clinician/interviews` and `/clinician/offers` (`InterviewsPage.tsx`,
 * `OffersPage.tsx`), added in the hiring-workflow feature port. Both hang off
 * an application (`ApplicationScheduling.tsx` is where a facility proposes
 * times or drafts an offer) rather than being reachable through the UI on
 * their own — there is no "create an interview" action here, only "respond to
 * one a facility already created."
 *
 * `MockDataSeeder.AddInterviewRounds`/`AddOffers` draw randomly across the 120
 * seeded clinician accounts based on the application's status, so
 * `clinician1@test.com` is not guaranteed to have one of either waiting — these
 * tests act on whatever is actually there rather than assuming a fixture,
 * the same defensive style `resume.spec.ts` uses for its own uncertain parse
 * result.
 */

test.describe('signed in as the demo clinician', () => {
  test.beforeEach(async ({ page }) => {
    await loginAsClinician(page)
  })

  test('interviews page renders, and an awaiting invitation can be confirmed or declined', async ({ page }) => {
    await page.goto('/clinician/interviews')
    await expect(page.getByRole('heading', { level: 1, name: 'Interviews' })).toBeVisible()

    const confirmButtons = page.getByRole('button', { name: 'Confirm this time' })
    const count = await confirmButtons.count()
    test.skip(count === 0, 'the demo clinician has no interview invitation awaiting a response right now')

    const card = page.locator('.card', { has: confirmButtons.first() })
    // Picking a time is a radio group — Playwright needs a concrete slot.
    await card.locator('.slot-list input[type="radio"]').first().check()
    await card.getByRole('button', { name: 'Confirm this time' }).click()
    await expect(page.getByText('Time confirmed. The facility has been told.')).toBeVisible({ timeout: 10_000 })
  })

  test('an interview invitation can be declined', async ({ page }) => {
    await page.goto('/clinician/interviews')
    const declineButtons = page.getByRole('button', { name: 'Decline' })
    const count = await declineButtons.count()
    test.skip(count === 0, 'no awaiting interview invitation to decline')

    await declineButtons.first().click()
    // ConfirmDialog's own confirm button — see InterviewsPage.tsx's
    // `confirmLabel="Decline"`.
    await page.getByRole('button', { name: 'Decline', exact: true }).last().click()
    await expect(page.getByText(/declined/i).first()).toBeVisible({ timeout: 10_000 })
  })

  test('offers page renders, and an awaiting offer can be accepted', async ({ page }) => {
    await page.goto('/clinician/offers')
    await expect(page.getByRole('heading', { level: 1, name: 'Offers' })).toBeVisible()

    const acceptButtons = page.getByRole('button', { name: 'Accept' })
    const count = await acceptButtons.count()
    test.skip(count === 0, 'the demo clinician has no offer awaiting a response right now')

    await acceptButtons.first().click()
    await page.getByRole('button', { name: 'Accept', exact: true }).last().click()
    await expect(page.getByText(/accepted/i).first()).toBeVisible({ timeout: 10_000 })
  })

  test('empty states link back to applications when there is nothing to act on', async ({ page }) => {
    await page.goto('/clinician/interviews')
    const empty = page.getByText('No interviews yet')
    if (await empty.isVisible().catch(() => false)) {
      await expect(page.getByRole('link', { name: 'See your applications' })).toHaveAttribute(
        'href',
        '/clinician/applications',
      )
    }

    await page.goto('/clinician/offers')
    const emptyOffers = page.getByText('No offers yet')
    if (await emptyOffers.isVisible().catch(() => false)) {
      await expect(page.getByRole('link', { name: 'See your applications' })).toHaveAttribute(
        'href',
        '/clinician/applications',
      )
    }
  })
})
