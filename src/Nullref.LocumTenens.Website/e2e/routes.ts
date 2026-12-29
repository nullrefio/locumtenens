import { existsSync, readFileSync } from 'node:fs'
import { DYNAMIC_ROUTES_CACHE_PATH } from './global-setup'

/**
 * Every route worth visiting in a browser, grouped the way `smoke/routes.mjs`
 * groups them (see that file and `src/App.tsx`'s route table) — kept in sync
 * with it by hand since one runs against a headless script's own assertions and
 * this one runs inside `@playwright/test`. `smoke.spec.ts` walks PUBLIC_ROUTES,
 * CLINICIAN_ROUTES and FACILITY_ROUTES; the SEO job/landing/profile/application
 * routes need a real id, so those come from `global-setup.ts`'s cache file (see
 * `resolveDynamicRoutes` below for why this can't just fetch the API directly
 * here anymore).
 *
 * As of 2026-09-19 this list was brought back in step with `App.tsx` after the
 * hiring-workflow and clinician-public-profile feature ports (see the project's
 * `hiring-workflow-port-handover.md` / `clinician-public-profile-handover.md`)
 * landed a batch of routes this suite had never picked up — the marketing pages
 * below, the password-reset pair, and the clinician/facility portal additions.
 * `smoke/new-routes.mjs` documented the same gap for the standalone script; it
 * has been merged into `smoke/routes.mjs` and deleted.
 */

export const PUBLIC_ROUTES: string[] = [
  '/',
  '/jobs',
  '/jobs?q=hospitalist',
  '/specialties',
  '/professions',
  '/locations',
  '/facilities',
  '/pay',
  '/market',
  '/market/texas',
  // Rate Benchmarks: the calculator, a credential, a credential in a state.
  '/pay/calculator',
  '/pay/nurse-practitioner',
  '/pay/nurse-practitioner/texas',
  '/news',
  '/employers',
  '/about',
  '/walkthrough',
  '/contact',
  '/privacy',
  '/terms',
  '/sitemap',
  // License Planner: the tool, one credential's compacts, one credential in one state. The
  // state/credential slugs are the seeded taxonomy's; the pages render (with a notice) even
  // when the API build under test has no licensing data.
  '/licensing',
  '/licensing/nurse-practitioner',
  '/licensing/nurse-practitioner/texas',
  '/clinician/login',
  '/clinician/register',
  '/clinician/forgot-password',
  '/clinician/reset-password',
  '/facility/login',
  '/facility/register',
  '/facility/forgot-password',
  '/facility/reset-password',
  // The seat-invitation link — the reset page redeeming its token through the
  // route that also activates the seat. Anonymous and fixture-free: the form
  // renders the same way with no `?token=` in the URL (a mail client can mangle
  // the link, so the fields stay editable either way — see PasswordPages.tsx).
  '/facility/reset-password?invitation=1',
  // Marketing/content pages that exist in App.tsx's route table but were never
  // added here. Team and solution slugs are a small hardcoded list in
  // AgencyPages.tsx / SolutionSuitePages.tsx, not API-resolved, so one example
  // of each dynamic segment is listed directly rather than resolved at runtime.
  '/facilities/solution-suite',
  '/facilities/solution-suite/physician-staffing',
  '/locum-agency',
  '/locum-agency/emergency-medicine',
  '/online-experience',
  '/career-center',
  '/advanced-practitioners',
  '/residents',
  '/about-us/senior-leadership',
  '/about-us/partner-companies',
  '/about-us/awards-recognition',
]

export const CLINICIAN_ROUTES: string[] = [
  '/clinician',
  '/clinician/applications',
  '/clinician/interviews',
  '/clinician/offers',
  '/clinician/saved',
  '/clinician/alerts',
  '/clinician/resume',
  '/clinician/credentials',
  '/clinician/messages',
  '/clinician/account',
]

export const FACILITY_ROUTES: string[] = [
  '/facility',
  '/facility/applications',
  '/facility/jobs',
  '/facility/jobs/new',
  '/facility/templates',
  '/facility/templates/new',
  '/facility/analytics',
  // The analytics window lives in the query string, so this is a second,
  // distinct render path: an explicit window rather than the default ninety
  // days (see `AnalyticsPage.tsx`).
  '/facility/analytics?from=2026-01-01&to=2026-03-31',
  '/facility/messages',
  '/facility/account',
]

/**
 * `global-setup.ts` resolves this exactly once, in one process, before any
 * worker starts, and caches the result to a file every worker reads
 * identically — see that file for the actual fetch logic and why this can't be
 * a per-worker top-level fetch.
 */
interface DynamicRoutesCache {
  publicRoutes: string[]
  facilityApplicationRoute: string | null
  facilityTemplateRoute: string | null
}

function readCache(): DynamicRoutesCache {
  const empty: DynamicRoutesCache = { publicRoutes: [], facilityApplicationRoute: null, facilityTemplateRoute: null }
  if (!existsSync(DYNAMIC_ROUTES_CACHE_PATH)) {
    // No cache — most likely global setup hasn't run (e.g. `playwright test
    // --list`, which does not invoke `globalSetup`, or a tool that loads this
    // file without going through playwright.config.ts's `globalSetup` at all).
    // Fewer dynamic cases is the same "nothing hard-coded, nothing crashes"
    // fallback this always had.
    return empty
  }
  try {
    const parsed: unknown = JSON.parse(readFileSync(DYNAMIC_ROUTES_CACHE_PATH, 'utf-8'))
    // Before 2026-09-19 this cache file was a bare `string[]` (just the public
    // routes) — a stale one left on disk from a run before this file's cache
    // shape gained the facility-only fields would otherwise make
    // `resolveDynamicRoutes()` return `undefined` and blow up every caller's
    // `for...of`. Accept the old shape too rather than assume every reader has
    // a freshly-run `globalSetup` behind it.
    if (Array.isArray(parsed)) {
      return { publicRoutes: parsed, facilityApplicationRoute: null, facilityTemplateRoute: null }
    }
    return parsed as DynamicRoutesCache
  } catch {
    return empty
  }
}

/** The API-resolved PUBLIC routes — a job's SEO URL, a state/facility page, a news article, a clinician's `/lt/{slug}`. */
export function resolveDynamicRoutes(): string[] {
  return readCache().publicRoutes
}

/** A facility-owned application's detail route, or null if the seeded facility has no applications. */
export function resolveFacilityApplicationRoute(): string | null {
  return readCache().facilityApplicationRoute
}

/** A facility-owned job template's edit route, or null if the seeded facility has no templates. */
export function resolveFacilityTemplateRoute(): string | null {
  return readCache().facilityTemplateRoute
}

/**
 * Slugs that resolve to nothing. Unlike the therapy board's `/:discipline/:state`
 * shape, every one of LocumTenens's SEO segments is a single catch-all
 * (`:slug`, then `:slug/:stateSlug` — see `App.tsx`'s route-order comment), so
 * an unknown slug is not a router-level 404: `SeoResultsPage` itself renders
 * `NotFoundPage` once it cannot resolve the slug against the specialty or
 * discipline taxonomy. These still assert the same thing — a made-up path
 * renders the not-found page rather than throwing or silently showing an empty
 * results list.
 */
export const NOT_FOUND_ROUTES: string[] = [
  '/not-a-real-specialty-jobs',
  '/not-a-real-specialty-jobs/not-a-real-state',
  '/definitely-nothing-here',
]
