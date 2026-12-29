import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  ApiError,
  UNAUTHORIZED_EVENT,
  fetchClinicianProfile,
  fetchUnreadCount,
  fieldErrorsFrom,
  loginClinician,
  searchJobs,
} from './api'
import { EMPTY_FILTERS, toApiQuery } from './jobSearch'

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

async function failure(promise: Promise<unknown>): Promise<ApiError> {
  try {
    await promise
  } catch (err) {
    expect(err).toBeInstanceOf(ApiError)
    return err as ApiError
  }
  throw new Error('expected the request to fail')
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

describe('fieldErrorsFrom', () => {
  it('reads the 422 UnprocessableEntityResponseModel shape', () => {
    expect(
      fieldErrorsFrom({
        Email: [{ message: 'Already registered', errorNumber: 1 }],
        Password: [
          { message: 'Too short', errorNumber: 2 },
          { message: 'Needs a digit', errorNumber: 3 },
        ],
      }),
    ).toEqual({ Email: ['Already registered'], Password: ['Too short', 'Needs a digit'] })
  })

  it("reads ASP.NET's 400 ValidationProblemDetails shape", () => {
    expect(fieldErrorsFrom({ Title: ['The Title field is required.'] })).toEqual({
      Title: ['The Title field is required.'],
    })
  })

  it('reads an array of { field, message }', () => {
    expect(fieldErrorsFrom([{ field: 'city', message: 'Unknown place' }])).toEqual({
      city: ['Unknown place'],
    })
  })

  it('returns nothing for a missing or empty envelope', () => {
    expect(fieldErrorsFrom(undefined)).toEqual({})
    expect(fieldErrorsFrom({})).toEqual({})
    expect(fieldErrorsFrom({ Title: [] })).toEqual({})
  })
})

describe('error responses', () => {
  it('surfaces 400 ValidationProblemDetails field errors', async () => {
    respond(400, {
      title: 'One or more validation errors occurred.',
      status: 400,
      errors: { Email: ['The Email field is not a valid e-mail address.'] },
    })
    const err = await failure(loginClinician('x', 'y'))
    expect(err.status).toBe(400)
    expect(err.message).toBe('The Email field is not a valid e-mail address.')
    expect(err.fieldErrors).toEqual({ Email: ['The Email field is not a valid e-mail address.'] })
  })

  it('surfaces 422 field errors', async () => {
    respond(422, {
      title: 'Unprocessable',
      status: 422,
      type: 't',
      traceId: 'x',
      errors: { Password: [{ message: 'Too short', errorNumber: 2 }] },
    })
    const err = await failure(loginClinician('x', 'y'))
    expect(err.message).toBe('Too short')
    expect(err.fieldErrors).toEqual({ Password: ['Too short'] })
  })

  it('prefers errorMessage when the body has one', async () => {
    respond(409, {
      title: 'Conflict',
      status: 409,
      type: 't',
      traceId: 'x',
      errorMessage: 'Already applied',
    })
    const err = await failure(loginClinician('x', 'y'))
    expect(err.message).toBe('Already applied')
    expect(err.fieldErrors).toEqual({})
  })

  it('falls back to the title, then to the status', async () => {
    respond(404, { title: 'Not Found', status: 404 })
    expect((await failure(fetchClinicianProfile('t'))).message).toBe('Not Found')
    respond(500)
    expect((await failure(fetchClinicianProfile('t'))).message).toBe(
      'Request failed with status 500',
    )
  })

  it.each([401, 403, 423])('signs out on %i for an authenticated request', async (status) => {
    respond(status, { title: 'x', status })
    await failure(fetchClinicianProfile('token'))
    expect(signOuts).toBe(1)
  })

  it('does not sign out when an unauthenticated request fails (a wrong password)', async () => {
    respond(401, { title: 'Unauthorized', status: 401 })
    await failure(loginClinician('x', 'wrong'))
    expect(signOuts).toBe(0)
  })

  it('does not sign out on other failures', async () => {
    respond(404, { title: 'Not Found', status: 404 })
    await failure(fetchClinicianProfile('token'))
    expect(signOuts).toBe(0)
  })
})

describe('fetchUnreadCount', () => {
  it('reads the { count } model', async () => {
    const fetchMock = respond(200, { count: 7 })
    await expect(fetchUnreadCount('token')).resolves.toBe(7)
    expect(fetchMock).toHaveBeenCalledWith(
      '/api/v1/message/unread-count',
      expect.objectContaining({
        headers: expect.objectContaining({ Authorization: 'Bearer token' }),
      }),
    )
  })
})

describe('sorting', () => {
  it('sends the sort as `order`, the parameter the API binds', async () => {
    const fetchMock = respond(200, { items: [], totalItems: 0 })
    await searchJobs(toApiQuery({ ...EMPTY_FILTERS, sort: 'payHigh' }))
    const url = String(fetchMock.mock.calls[0][0])
    const params = new URL(url, 'http://localhost').searchParams
    expect(params.get('order')).toBe('compValue,desc')
    expect(params.has('orderBy')).toBe(false)
  })
})
