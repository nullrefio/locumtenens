import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { UNAUTHORIZED_EVENT } from '../lib/api'
import type { TokenResult } from '../lib/types'

export type UserType = 'clinician' | 'facility'

export interface Session {
  token: string
  userType: UserType
  userId: string
  expiresAtUtc: string
  displayName: string
  /**
   * Whether this facility seat is a site administrator, read from the profile at sign-in. Only
   * decides whether the Admin links are shown (`canAccessAdmin`); the API refuses every Admin
   * request from anyone else. Absent on a session stored before the flag existed and on every
   * clinician session, which reads as "not an admin" until the next sign-in.
   */
  isSiteAdmin?: boolean
}

const STORAGE_KEY = 'locumtenens.session'

/**
 * The token's `role` is a plain string in the API contract. Only these two values mean
 * anything to this site, so anything else is refused here rather than stored as a session
 * the router cannot place.
 */
function toUserType(role: string): UserType {
  if (role === 'clinician' || role === 'facility') return role
  throw new Error(`Unexpected sign-in role "${role}"`)
}

export const LOGIN_PATH: Record<UserType, string> = {
  clinician: '/clinician/login',
  facility: '/facility/login',
}

export const HOME_PATH: Record<UserType, string> = {
  clinician: '/clinician',
  facility: '/facility',
}

interface AuthValue {
  session: Session | null
  signIn: (result: TokenResult, displayName: string, isSiteAdmin?: boolean) => Session
  signOut: () => void
  setDisplayName: (name: string) => void
}

const AuthContext = createContext<AuthValue | null>(null)

function readStored(): Session | null {
  if (typeof window === 'undefined') return null
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    const parsed = JSON.parse(raw) as Session
    if (!parsed?.token || !parsed?.userType) return null
    // A token past its expiry cannot succeed, and keeping it produces a signed-in
    // header over a page of retry buttons that will never work.
    if (parsed.expiresAtUtc && new Date(parsed.expiresAtUtc).getTime() < Date.now()) return null
    return parsed
  } catch {
    return null
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(() => readStored())

  // Persisted here, synchronously, as well as by the effect below: a sign-in is
  // almost always followed immediately by a full navigation (the app's own
  // `navigate()` call, or — as `e2e/fixtures.ts`'s `loginAsClinician`/
  // `loginAsFacility` demonstrated — a caller doing `page.goto()` right after
  // signing in). A full navigation reloads the page and re-reads `readStored()`
  // from scratch, and this component won't exist yet to run its effects; if the
  // write is still queued in the effect queue when that reload happens, the new
  // page loads with no session and bounces to the login route it just signed out
  // of. Writing inside the setter that changes `session` closes that window —
  // the effect below still runs on every render for the storage-event listener's
  // sake, but the write itself no longer waits for one.
  function persist(next: Session | null) {
    try {
      if (next) window.localStorage.setItem(STORAGE_KEY, JSON.stringify(next))
      else window.localStorage.removeItem(STORAGE_KEY)
    } catch {
      // private mode — the session still holds for this page load
    }
    setSession(next)
  }

  useEffect(() => {
    try {
      if (session) window.localStorage.setItem(STORAGE_KEY, JSON.stringify(session))
      else window.localStorage.removeItem(STORAGE_KEY)
    } catch {
      // private mode — the session still holds for this page load
    }
  }, [session])

  // A 401 on an authenticated request means the token died mid-session. Clearing it
  // here is what stops every panel on the page showing a retry button that can never
  // succeed. Only requests that actually carried an Authorization header raise this,
  // so a wrong password on the sign-in form never triggers it.
  useEffect(() => {
    const onUnauthorized = () => setSession(null)
    window.addEventListener(UNAUTHORIZED_EVENT, onUnauthorized)
    return () => window.removeEventListener(UNAUTHORIZED_EVENT, onUnauthorized)
  }, [])

  // Sessions survive a reload, so another tab signing out should not leave this one
  // holding a token it thinks is good.
  useEffect(() => {
    const onStorage = (event: StorageEvent) => {
      if (event.key === STORAGE_KEY) setSession(readStored())
    }
    window.addEventListener('storage', onStorage)
    return () => window.removeEventListener('storage', onStorage)
  }, [])

  const signIn = useCallback((result: TokenResult, displayName: string, isSiteAdmin?: boolean): Session => {
    const next: Session = {
      token: result.accessToken,
      userType: toUserType(result.role),
      userId: result.userId,
      expiresAtUtc: result.expiresAtUtc,
      displayName,
      ...(isSiteAdmin ? { isSiteAdmin: true } : {}),
    }
    persist(next)
    return next
  }, [])

  const signOut = useCallback(() => persist(null), [])

  const setDisplayName = useCallback((name: string) => {
    setSession((current) => {
      const next = current ? { ...current, displayName: name } : current
      // Same synchronous-write reasoning as `persist` above; this setter just
      // doesn't need the "clear on null" branch since there's no session to blank.
      if (next) {
        try {
          window.localStorage.setItem(STORAGE_KEY, JSON.stringify(next))
        } catch {
          // private mode — the session still holds for this page load
        }
      }
      return next
    })
  }, [])

  const value = useMemo(
    () => ({ session, signIn, signOut, setDisplayName }),
    [session, signIn, signOut, setDisplayName],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): AuthValue {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('useAuth must be used within an AuthProvider')
  return ctx
}

/** The token, or null. Convenience for the many components that only need that. */
export function useToken(): string | null {
  return useAuth().session?.token ?? null
}
