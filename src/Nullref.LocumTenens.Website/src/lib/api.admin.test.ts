import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  UNAUTHORIZED_EVENT,
  canAccessAdmin,
  fetchFacilitySeats,
  fetchHirehubConnection,
  fetchHirehubSyncs,
  isHirehubSyncActive,
  removeHirehubToken,
  saveHirehubConnection,
  startHirehubSync,
  testHirehubConnection,
} from './api'

function respond(status: number, body?: unknown) {
  const fetchMock = vi.fn<(input: RequestInfo | URL, init?: RequestInit) => Promise<Response>>(
    async () =>
      body === undefined
        ? new Response(null, { status })
        : new Response(JSON.stringify(body), {
            status,
            headers: { 'Content-Type': 'application/json' },
          }),
  )
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

let signOuts = 0
beforeEach(() => {
  signOuts = 0
  const target = new EventTarget()
  target.addEventListener(UNAUTHORIZED_EVENT, () => signOuts++)
  vi.stubGlobal('window', target)
})
afterEach(() => {
  vi.unstubAllGlobals()
})

describe('Admin API calls', () => {
  it('a 403 from an Admin route is a refused action, not a dead session', async () => {
    respond(403, { title: 'Forbidden' })

    await expect(fetchHirehubConnection('t')).rejects.toMatchObject({ status: 403 })

    expect(signOuts).toBe(0)
  })

  it('a 401 from an Admin route still signs the user out', async () => {
    respond(401, { title: 'Unauthorized' })

    await expect(fetchHirehubConnection('t')).rejects.toMatchObject({ status: 401 })

    expect(signOuts).toBe(1)
  })

  it('a 423 from an Admin route still signs the user out', async () => {
    respond(423, { title: 'Locked' })

    await expect(fetchHirehubSyncs('t')).rejects.toMatchObject({ status: 423 })

    expect(signOuts).toBe(1)
  })

  it('a 403 from the facility portal still signs the user out, as before', async () => {
    respond(403, { title: 'Forbidden' })

    await expect(fetchFacilitySeats('t')).rejects.toMatchObject({ status: 403 })

    expect(signOuts).toBe(1)
  })

  it('sends the token only when one was typed, and the switch either way', async () => {
    const fetchMock = respond(200, { hasToken: true })

    await saveHirehubConnection('t', { isEnabled: false })

    const [url, init] = fetchMock.mock.calls[0]
    expect(String(url)).toBe('/api/v1/admin/hirehub/connection')
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(String(init?.body))).toEqual({ isEnabled: false })
    expect((init?.headers as Record<string, string>).Authorization).toBe('Bearer t')
  })

  it('removes the token with DELETE and reads the connection back', async () => {
    const fetchMock = respond(200, { hasToken: false, canSync: false })

    const connection = await removeHirehubToken('t')

    const [url, init] = fetchMock.mock.calls[0]
    expect(String(url)).toBe('/api/v1/admin/hirehub/connection/token')
    expect(init?.method).toBe('DELETE')
    expect(connection.hasToken).toBe(false)
  })

  it('tests the connection with a body-less POST', async () => {
    const fetchMock = respond(200, { succeeded: false, message: 'Rejected' })

    const result = await testHirehubConnection('t')

    const [url, init] = fetchMock.mock.calls[0]
    expect(String(url)).toBe('/api/v1/admin/hirehub/connection/test')
    expect(init?.method).toBe('POST')
    expect(init?.body).toBeUndefined()
    expect(result.succeeded).toBe(false)
  })

  it('starts a sync with the fullSync flag and accepts the 202', async () => {
    const fetchMock = respond(202, { id: 's1', status: 'Queued' })

    const sync = await startHirehubSync('t', true)

    const [url, init] = fetchMock.mock.calls[0]
    expect(String(url)).toBe('/api/v1/admin/hirehub/sync')
    expect(init?.method).toBe('POST')
    expect(JSON.parse(String(init?.body))).toEqual({ fullSync: true })
    expect(sync.status).toBe('Queued')
  })

  it('lists syncs as a plain array, newest first as the API sent them', async () => {
    const fetchMock = respond(200, { items: [{ id: 'b' }, { id: 'a' }] })

    const syncs = await fetchHirehubSyncs('t')

    expect(String(fetchMock.mock.calls[0][0])).toBe('/api/v1/admin/hirehub/sync')
    expect(syncs.map((s) => s.id)).toEqual(['b', 'a'])
  })
})

describe('canAccessAdmin', () => {
  it('is true only for an explicit site-admin flag', () => {
    expect(canAccessAdmin({ isSiteAdmin: true })).toBe(true)
    expect(canAccessAdmin({ isSiteAdmin: false })).toBe(false)
    expect(canAccessAdmin({})).toBe(false)
    expect(canAccessAdmin(null)).toBe(false)
    expect(canAccessAdmin(undefined)).toBe(false)
  })
})

describe('isHirehubSyncActive', () => {
  it('is true only while a run is queued or running', () => {
    expect(isHirehubSyncActive({ status: 'Queued' })).toBe(true)
    expect(isHirehubSyncActive({ status: 'Running' })).toBe(true)
    expect(isHirehubSyncActive({ status: 'Completed' })).toBe(false)
    expect(isHirehubSyncActive({ status: 'Failed' })).toBe(false)
    expect(isHirehubSyncActive(null)).toBe(false)
  })
})
