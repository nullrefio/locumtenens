import { defineConfig, devices } from '@playwright/test'

/**
 * Playwright end-to-end configuration.
 *
 * This suite drives a real browser against a running instance of the site — it
 * is NOT `smoke/routes.mjs` or `smoke/flows.mjs`, which drive Playwright's raw
 * API directly from a standalone Node script and are meant to be runnable with
 * minimal setup (`npm run smoke`, `npm run flows` start Vite themselves, but
 * require the real API to already be running). This suite instead assumes two
 * things are already running:
 *
 *   1. The real `Nullref.LocumTenens.WebsiteApi` at API_BASE_URL (defaults to
 *      http://localhost:6244), seeded with its demo dataset. The two demo
 *      accounts this suite signs in as (`clinician1@test.com` /
 *      `facility1@test.com`, password `test`) come from that seed.
 *   2. This project's dev server (`npm run dev`) or a production build served
 *      with `npm run preview` — reachable at BASE_URL (defaults to
 *      http://localhost:5684, Vite's default port here — see `vite.config.ts`).
 *
 * See `e2e/README.md` for the full run book.
 */

const baseURL = process.env.BASE_URL ?? 'http://localhost:5684'

export default defineConfig({
  testDir: './e2e/tests',
  // Resolves the dynamic, id-dependent routes (a real job/state/facility/news
  // URL) exactly once, before any worker starts — see e2e/global-setup.ts for
  // why this can't be done lazily inside each worker's own routes.ts import.
  globalSetup: './e2e/global-setup.ts',
  fullyParallel: true,
  forbidOnly: Boolean(process.env.CI),
  retries: process.env.CI ? 2 : 0,
  // Serialized: the real WebsiteApi's demo seed holds exactly one fixed
  // clinician/facility identity, so >1 worker risks two workers racing the
  // same account — one worker's request invalidating the session token the
  // other is mid-use with, which throws that other worker's page back to its
  // login screen (see e2e/README.md, "One flaky redirect-to-login"). Running
  // against the real API adds a second, sharper failure mode on top: its
  // production-default rate limiter
  // (RateLimiterInstaller.cs) partitions by client IP, so every worker running
  // from localhost shares one partition — 4 workers hammering `/jobs` and its
  // lookups in parallel blew past the limit and turned into a wall of 429s
  // (search.spec.ts, facilities.spec.ts, pipeline.spec.ts all failed this way
  // in the same run). One worker removes both failure modes at the cost of
  // wall-clock time; raise this again only once each test file's auth state is
  // truly independent (a per-worker demo account) and the API's rate limit is
  // configured for concurrent local/e2e use.
  workers: 1,
  reporter: [['html', { open: 'never' }], ['list']],
  // Playwright's per-test `timeout` is a hard ceiling on the whole test
  // function — it is NOT extended by a longer explicit timeout on an inner
  // `expect(...)` call. Most spec files write `{ timeout: 15_000 }` on the
  // waits that matter (a publish, a save, a navigation under real backend
  // latency), on the assumption that's how long they get — but at 10_000
  // here, the test was being killed before those inner timeouts could ever
  // run their full course. Several tests also await more than one such wait
  // in sequence (e.g. job-lifecycle.spec.ts's "bulk-moving" test calls
  // publishJob() twice, each with its own 15_000ms nav wait — 30s of
  // legitimate budget alone), which a 10s global timeout can never satisfy
  // regardless of backend speed. Raised to comfortably exceed the largest
  // single inner timeout (15_000) plus room for more than one of them and
  // the surrounding synchronous steps in one test.
  timeout: 45_000,
  expect: { timeout: 8_000 },
  use: {
    baseURL,
    trace: 'on-first-retry',
    screenshot: 'only-on-failure',
    video: 'retain-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  // Playwright does not start the API, Vite or a database here — all three are
  // stateful, so auto-starting them would be the wrong default. Start the real
  // `Nullref.LocumTenens.WebsiteApi` and `npm run dev` yourself, or set
  // BASE_URL/API_BASE_URL to an environment that is already running, then run
  // `npm run test:e2e`.
})
