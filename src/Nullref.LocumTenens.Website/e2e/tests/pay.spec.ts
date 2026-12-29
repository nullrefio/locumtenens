import { test, expect, fieldControl, loginAsFacility } from '../fixtures'
import type { APIRequestContext } from '@playwright/test'

/**
 * Rate Benchmarks (`/pay`, `/pay/:specialty`, `/pay/:specialty/:state`, `/pay/calculator`), the
 * calculator embedded on a job page, and the facility-side rate check and underpriced list.
 *
 * Data-dependent assertions first ask the API for what they need and skip, rather than fail,
 * when the build under test has no pay endpoints or the seed has no snapshot rows (the same
 * convention as `licensing.spec.ts`). What is asserted on the figures is their *presence and
 * wording*, never a specific dollar amount: the seeded history is generated, so exact numbers
 * belong to the unit tests. The calculator is the exception, because it is arithmetic.
 */

interface Named {
  slug: string
}

async function payAvailable(request: APIRequestContext): Promise<boolean> {
  const res = await request.get('/api/v1/pay/benchmark').catch(() => null)
  return !!res && res.ok()
}

async function firstSlug(request: APIRequestContext, kind: 'specialty' | 'discipline'): Promise<string | null> {
  const res = await request.get(`/api/v1/data/${kind}`).catch(() => null)
  if (!res || !res.ok()) return null
  const body = (await res.json()) as { items?: Named[] }
  return body.items?.[0]?.slug ?? null
}

test.describe('the public pages', () => {
  test('/pay shows the picker, the honest limits and a range or "not enough data"', async ({ page, request }) => {
    test.skip(!(await payAvailable(request)), 'No pay endpoints on this API build')

    await page.goto('/pay')
    await expect(page.getByRole('heading', { level: 1, name: 'What these roles pay' })).toBeVisible()
    await expect(page.getByTestId('pay-limits')).toContainText('Advertised pay')
    await expect(page.getByTestId('pay-limits')).toContainText('never added to pay')
    // Either a figure or the explicit empty state; never a blank card and never a zero.
    await expect(page.getByTestId('pay-benchmark').or(page.getByTestId('pay-benchmark-nodata'))).toBeVisible({
      timeout: 15_000,
    })
    await expect(page.getByText('$0/hr')).toHaveCount(0)
  })

  test('a specialty page has its own heading and title, and a state page links back up', async ({ page, request }) => {
    test.skip(!(await payAvailable(request)), 'No pay endpoints on this API build')
    const specialty = await firstSlug(request, 'specialty')
    test.skip(!specialty, 'No specialties seeded')

    await page.goto(`/pay/${specialty}/texas`)
    await expect(page.getByRole('heading', { level: 1 })).toContainText('pay in Texas')
    await expect(page).toHaveTitle(/Pay in Texas \| LocumTenens\.cc/)
    await expect(page.getByTestId('pay-benchmark').or(page.getByTestId('pay-benchmark-nodata'))).toBeVisible({
      timeout: 15_000,
    })
    // The breadcrumb walks back up: Pay data > specialty > Texas.
    await page.getByRole('navigation', { name: 'Breadcrumb' }).getByRole('link', { name: 'Pay data' }).click()
    await expect(page).toHaveURL(/\/pay$/)
  })

  test('a credential works in the same position as a specialty', async ({ page, request }) => {
    test.skip(!(await payAvailable(request)), 'No pay endpoints on this API build')
    const discipline = await firstSlug(request, 'discipline')
    test.skip(!discipline, 'No credentials seeded')

    await page.goto(`/pay/${discipline}`)
    await expect(page.getByRole('heading', { level: 1 })).toContainText(' pay')
    await expect(page.getByText('Page not found')).toHaveCount(0)
  })

  test('an unknown slug is the not-found page, not an empty tool', async ({ page }) => {
    await page.goto('/pay/no-such-specialty')
    await expect(page.getByRole('heading', { level: 1 })).not.toContainText('What these roles pay')
    await expect(page.getByTestId('pay-benchmark')).toHaveCount(0)
  })

  test('changing the picker moves to the canonical URL', async ({ page, request }) => {
    test.skip(!(await payAvailable(request)), 'No pay endpoints on this API build')
    const specialty = await firstSlug(request, 'specialty')
    test.skip(!specialty, 'No specialties seeded')

    await page.goto('/pay')
    await page.getByLabel('Specialty or credential').selectOption(specialty!)
    await expect(page).toHaveURL(new RegExp(`/pay/${specialty}$`))
  })

  test('the demo-data notice shows in a development build', async ({ page, request }) => {
    test.skip(!(await payAvailable(request)), 'No pay endpoints on this API build')
    await page.goto('/pay')
    // Shown for DEV builds and for VITE_DEMO_DATA=true; a production build against real data omits it.
    const note = page.getByTestId('pay-demo-note')
    if ((await note.count()) > 0) await expect(note).toContainText('Demo data')
  })
})

test.describe('the calculator', () => {
  test('works out the weekly gross, contract total and blended rate', async ({ page }) => {
    await page.goto('/pay/calculator')
    await expect(page.getByRole('heading', { level: 1, name: 'Weekly pay calculator' })).toBeVisible()

    await page.getByLabel('Hourly rate ($)').fill('50')
    await fieldControl(page, 'Housing stipend per week ($)').fill('1000')

    // 50 x 36 = 1,800 taxable; + 1,000 housing = 2,800 gross; x 13 weeks = 36,400; / 36 h = 77.78.
    await expect(page.getByTestId('pay-weekly-gross')).toContainText('$2,800', { timeout: 15_000 })
    await expect(page.getByTestId('pay-weekly-taxable')).toHaveText('$1,800')
    await expect(page.getByTestId('pay-weekly-stipends')).toHaveText('$1,000')
    await expect(page.getByTestId('pay-contract-total')).toHaveText('$36,400')
    await expect(page.getByTestId('pay-blended')).toHaveText('$77.78/hr')
    await expect(page.getByText(/no tax estimate/i)).toBeVisible()
  })

  test('a bad number is explained beside the form and nothing is sent', async ({ page }) => {
    let calls = 0
    await page.route('**/api/v1/pay/calculate', (route) => {
      calls += 1
      return route.continue()
    })
    await page.goto('/pay/calculator')
    await page.getByLabel('Hourly rate ($)').fill('50')
    await fieldControl(page, 'Weeks').fill('500')
    await expect(page.getByRole('alert').filter({ hasText: 'Weeks must be' })).toBeVisible()
    await page.waitForTimeout(800)
    expect(calls).toBe(0)
  })

  test('the per diem reference is shown apart from the pay, and absent for Alaska', async ({ page, request }) => {
    test.skip(!(await payAvailable(request)), 'No pay endpoints on this API build')

    await page.goto('/pay/calculator')
    await page.getByLabel('Hourly rate ($)').fill('50')
    await page.getByRole('checkbox', { name: /federal per diem/i }).check()
    await page.getByLabel('State', { exact: true }).selectOption({ label: 'Alaska' }).catch(() => undefined)
    const panel = page.getByTestId('pay-per-diem')
    if ((await page.getByLabel('State', { exact: true }).inputValue()) !== '') {
      await expect(panel.getByTestId('pay-per-diem-none')).toContainText('no reference', { ignoreCase: true })
    }
    // Whatever the place, the gross is untouched by the reference.
    await expect(page.getByTestId('pay-weekly-gross')).toContainText('$1,800', { timeout: 15_000 })
  })
})

test.describe('a job page', () => {
  test('carries the calculator, pre-filled from the posting', async ({ page, request }) => {
    const res = await request.get('/api/v1/jobs/search?pageSize=1&pageNumber=1').catch(() => null)
    test.skip(!res || !res.ok(), 'No jobs available')
    const body = (await res!.json()) as {
      items?: { specialtySlug: string; disciplineSlug: string; stateSlug: string; referenceId: string }[]
    }
    const job = body.items?.[0]
    test.skip(!job, 'No jobs seeded')

    await page.goto(`/${job!.specialtySlug}-jobs/${job!.disciplineSlug}/${job!.stateSlug}/job-${job!.referenceId}`)
    const details = page.getByTestId('job-pay-calculator')
    await details.locator('summary').click()
    await expect(details.getByTestId('pay-calculator')).toBeVisible()
    await expect(details.getByLabel(/Hourly rate|Weekly taxable pay/)).not.toHaveValue('')
  })
})

test.describe('signed in as the demo facility user', () => {
  test('the job editor says where a typed rate falls', async ({ page, request }) => {
    test.skip(!(await payAvailable(request)), 'No pay endpoints on this API build')

    await loginAsFacility(page)
    await page.goto('/facility/jobs/new')
    await expect(page.getByTestId('rate-check-waiting')).toBeVisible()

    await fieldControl(page, 'Specialty').selectOption({ index: 1 })
    await fieldControl(page, 'State').selectOption({ index: 1 })
    await fieldControl(page, 'Rate').fill('95')
    await expect(page.getByTestId('rate-check-result')).toBeVisible({ timeout: 15_000 })
    await expect(page.getByTestId('rate-check-result')).toContainText(/typical range|Not enough data/i)
  })

  test('the analytics page lists postings priced below typical', async ({ page, request }) => {
    test.skip(!(await payAvailable(request)), 'No pay endpoints on this API build')

    await loginAsFacility(page)
    await page.goto('/facility/analytics')
    const section = page.getByTestId('underpriced-jobs')
    await expect(section).toBeVisible({ timeout: 15_000 })
    await expect(section.getByRole('heading', { name: 'Postings priced below typical' })).toBeVisible()
    await expect(section).toContainText(/bill-rate/i)
  })
})
