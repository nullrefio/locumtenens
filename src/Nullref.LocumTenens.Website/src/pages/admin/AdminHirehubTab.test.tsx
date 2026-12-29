import { renderToStaticMarkup } from 'react-dom/server'
import { describe, expect, it, vi } from 'vitest'
import { AdminHirehubTab } from './AdminHirehubTab'

vi.mock('../../auth/auth', () => ({
  useToken: () => 'jwt-token',
}))

/*
 * Server-rendered, so effects (and with them the API calls) do not run: this is the screen as it
 * first appears, before the connection has loaded. The wording and arithmetic behind the loaded
 * states are covered in `hirehubView.test.ts`, and the calls themselves in `api.admin.test.ts`;
 * there is no DOM environment here to click through the token and sync flows.
 */
describe('AdminHirehubTab', () => {
  const html = renderToStaticMarkup(<AdminHirehubTab />)

  it('names both cards and the screen', () => {
    expect(html).toContain('<h1')
    expect(html).toContain('HireHub')
    expect(html).toContain('Connection')
    expect(html).toContain('Sync to HireHub')
  })

  it('keeps Sync off until the connection says it can run', () => {
    expect(html).toMatch(/<button[^>]*disabled=""[^>]*>[^]*?Sync<\/button>/)
  })

  it('warns that HireHub emails new users', () => {
    expect(html).toContain('HireHub emails every')
    expect(html).toContain('clinicians')
    expect(html).not.toMatch(/therapist|candidate/i)
  })

  it('shows no token box and no dialogs before the connection loads', () => {
    expect(html).not.toContain('hirehub-api-token')
    expect(html).not.toContain('role="dialog"')
  })
})
