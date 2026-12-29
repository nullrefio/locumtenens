import { test, expect, collectPageErrors } from '../fixtures'

/**
 * `/news` and `/news/:slug` — content pages with no therapy-board counterpart.
 * `src/AGENTS.md`'s "News" section notes the list has no SEO landing-page
 * machinery, unlike the job routes, and that its content is seeded from real
 * LocumTenens press releases (`mock-api.mjs`'s `NEWS_ARTICLES`) rather than
 * generated — so, unlike the job search, searching for the wrong keyword here
 * should reliably empty the list rather than merely narrow it.
 */

test('the news list loads and links through to an article', async ({ page }) => {
  const problems = collectPageErrors(page)
  await page.goto('/news')
  await expect(page.getByRole('heading', { name: 'News', level: 1 })).toBeVisible()

  // The whole card is the link (date, title and summary together), so its
  // accessible name is all three concatenated — match on the card, not on the
  // title text alone.
  const firstCard = page.locator('.news-card').first()
  await expect(firstCard).toBeVisible({ timeout: 15_000 })
  const title = (await firstCard.locator('h2').innerText()).trim()

  await firstCard.click()
  await expect(page).toHaveURL(/\/news\//)
  await expect(page.getByRole('heading', { level: 1 })).toHaveText(title)

  expect(problems()).toEqual([])
})

test('searching news narrows the list', async ({ page }) => {
  await page.goto('/news')
  await expect(page.locator('.news-card').first()).toBeVisible({ timeout: 15_000 })
  const before = await page.locator('.news-card').count()

  await page.getByLabel('Search news').fill('definitely not a real headline zzzqqq')
  await expect(page.getByText('No news articles found')).toBeVisible({ timeout: 15_000 })
  expect(await page.locator('.news-card').count()).toBe(0)
  expect(before).toBeGreaterThan(0)
})
