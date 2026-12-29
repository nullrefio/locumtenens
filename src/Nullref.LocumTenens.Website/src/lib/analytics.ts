/**
 * Google Analytics 4.
 *
 * The gtag.js snippet lives in `index.html` and is configured with
 * `send_page_view: false`, because this is a single-page app: the document loads
 * once and every subsequent "page" is a React Router transition. So every
 * page_view — including the first — is sent from here, by the effect in
 * `Layout()` in App.tsx.
 *
 * Everything is a no-op when `gtag` is absent, which is the normal case in dev,
 * in the smoke and Playwright runs, and for anyone blocking the script.
 */

declare global {
  interface Window {
    gtag?: (...args: unknown[]) => void
  }
}

/** Report a virtual page view. `path` should include any query string. */
export function trackPageView(path: string) {
  window.gtag?.('event', 'page_view', {
    page_path: path,
    page_location: window.location.href,
    page_title: document.title,
  })
}

/** Report a custom event, e.g. trackEvent('job_apply', { job_id }). */
export function trackEvent(name: string, params: Record<string, unknown> = {}) {
  window.gtag?.('event', name, params)
}
