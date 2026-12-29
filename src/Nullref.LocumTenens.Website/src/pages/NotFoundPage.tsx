import { useEffect } from 'react'
import { Link } from 'react-router-dom'
import { EmptyState } from '../components/ui'
import { applyMeta } from '../lib/seo'

/**
 * Shared by the router's catch-all and by every page that resolves a slug or a
 * reference id — a specialty that does not exist and a job that has been filled
 * should look the same to the visitor, and both should offer a way onward rather
 * than a dead end.
 */
export function NotFoundPage({ title = 'Page not found' }: { title?: string }) {
  useEffect(() => {
    applyMeta({ title: `${title} | LocumTenens`, description: 'That page could not be found.' })
  }, [title])

  return (
    <main className="container" style={{ padding: '72px 24px' }}>
      {/* EmptyState renders its own title as an <h3> (correct everywhere else it's
          used — an inline "no results" block inside a page that already has its
          own <h1>), but this page has no other heading at all. Without this, the
          page violates its own site-wide "every page has exactly one <h1>"
          convention (see the front end's AGENTS.md) — a screen-reader user gets no
          level-1 landmark here at all. Visually hidden so the visible heading
          stays EmptyState's <h3>. */}
      <h1 className="sr-only">{title}</h1>
      <div className="card">
        <EmptyState
          icon="search"
          title={title}
          action={
            <div className="row" style={{ justifyContent: 'center' }}>
              <Link to="/jobs" className="btn btn-primary">
                Search jobs
              </Link>
              <Link to="/specialties" className="btn btn-outline">
                Browse specialties
              </Link>
            </div>
          }
        >
          The page you were looking for is not here. It may have been a posting that has since been filled.
        </EmptyState>
      </div>
    </main>
  )
}
