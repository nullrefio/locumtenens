import { renderToStaticMarkup } from 'react-dom/server'
import { StaticRouter } from 'react-router-dom/server'
import { Route, Routes } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { AdminLayout } from './AdminLayout'

const auth = vi.hoisted(() => ({ session: null as Record<string, unknown> | null }))

vi.mock('../../auth/auth', () => ({
  useAuth: () => ({ session: auth.session }),
}))

// Rendered to a string: this project has no DOM test environment, and the guard is a pure
// function of the session, so the markup is all there is to check.
function renderAt(path: string): string {
  return renderToStaticMarkup(
    <StaticRouter location={path}>
      <Routes>
        <Route path="admin" element={<AdminLayout />}>
          <Route path="hirehub" element={<p>hirehub tab body</p>} />
        </Route>
      </Routes>
    </StaticRouter>,
  )
}

describe('AdminLayout', () => {
  it('shows the section bar with the HireHub tab, and the page, to a site admin', () => {
    auth.session = { token: 't', userType: 'facility', isSiteAdmin: true }

    const html = renderAt('/admin/hirehub')

    expect(html).toContain('hirehub tab body')
    expect(html).toContain('href="/admin/hirehub"')
    expect(html).toContain('HireHub')
    expect(html).not.toMatch(/Team|Specialties/)
  })

  it('shows a notice instead of the page to a seat that is not a site admin', () => {
    auth.session = { token: 't', userType: 'facility' }

    const html = renderAt('/admin/hirehub')

    expect(html).toContain('The Admin section is for site administrators')
    expect(html).toContain('ask a site administrator')
    expect(html).not.toContain('hirehub tab body')
    expect(html).not.toContain('href="/admin/hirehub"')
  })

  it('treats an explicit false the same as no flag', () => {
    auth.session = { token: 't', userType: 'facility', isSiteAdmin: false }

    expect(renderAt('/admin/hirehub')).not.toContain('hirehub tab body')
  })

  it('renders nothing without a session (the route guard sends them to sign in)', () => {
    auth.session = null

    expect(renderAt('/admin/hirehub')).toBe('')
  })
})
