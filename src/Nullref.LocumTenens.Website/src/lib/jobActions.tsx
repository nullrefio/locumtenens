import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { fetchJobActionIds, saveJob as apiSaveJob, unsaveJob as apiUnsaveJob } from './api'
import { useAuth } from '../auth/auth'

/**
 * Which jobs the signed-in clinician has saved, applied to, or withdrawn from.
 *
 * Held once for the session and primed from a single ids-only request. The
 * alternative — having the saved-jobs and applications pages prime it as a side
 * effect of their own fetches — means signing in downloads two complete job
 * listings to answer a question about ids, and it makes the bookmark state depend
 * on which pages the user happened to visit.
 *
 * Saves are optimistic: the icon flips immediately and rolls back if the request
 * fails. A bookmark that waits on a round trip feels broken even when it works.
 */
interface JobActionsValue {
  savedJobIds: Set<string>
  appliedJobIds: Set<string>
  withdrawnJobIds: Set<string>
  ready: boolean
  isSaved: (jobId: string) => boolean
  hasApplied: (jobId: string) => boolean
  hasWithdrawn: (jobId: string) => boolean
  toggleSaved: (jobId: string) => Promise<void>
  markApplied: (jobId: string) => void
  markWithdrawn: (jobId: string) => void
  refresh: () => void
}

const JobActionsContext = createContext<JobActionsValue | null>(null)

export function JobActionsProvider({ children }: { children: ReactNode }) {
  const { session } = useAuth()
  const token = session?.userType === 'clinician' ? session.token : null

  const [savedJobIds, setSavedJobIds] = useState<Set<string>>(new Set())
  const [appliedJobIds, setAppliedJobIds] = useState<Set<string>>(new Set())
  const [withdrawnJobIds, setWithdrawnJobIds] = useState<Set<string>>(new Set())
  const [ready, setReady] = useState(false)
  const [nonce, setNonce] = useState(0)

  useEffect(() => {
    if (!token) {
      setSavedJobIds(new Set())
      setAppliedJobIds(new Set())
      setWithdrawnJobIds(new Set())
      setReady(false)
      return
    }

    let cancelled = false
    fetchJobActionIds(token)
      .then((ids) => {
        if (cancelled) return
        setSavedJobIds(new Set(ids.savedJobIds))
        setAppliedJobIds(new Set(ids.appliedJobIds))
        setWithdrawnJobIds(new Set(ids.withdrawnJobIds))
        setReady(true)
      })
      .catch(() => {
        // Bookmarks are a convenience; failing to prime them must not take the
        // page down with it.
        if (!cancelled) setReady(true)
      })

    return () => {
      cancelled = true
    }
  }, [token, nonce])

  const toggleSaved = useCallback(
    async (jobId: string) => {
      if (!token) return

      const wasSaved = savedJobIds.has(jobId)
      setSavedJobIds((current) => {
        const next = new Set(current)
        if (wasSaved) next.delete(jobId)
        else next.add(jobId)
        return next
      })

      try {
        if (wasSaved) await apiUnsaveJob(token, jobId)
        else await apiSaveJob(token, jobId)
      } catch {
        setSavedJobIds((current) => {
          const next = new Set(current)
          if (wasSaved) next.add(jobId)
          else next.delete(jobId)
          return next
        })
      }
    },
    [token, savedJobIds],
  )

  const markApplied = useCallback((jobId: string) => {
    setAppliedJobIds((current) => new Set(current).add(jobId))
  }, [])

  // A withdrawn job stays *applied* — the row survives and re-applying is a
  // conflict, so the card needs its own state rather than reverting to an Apply
  // button that cannot succeed.
  const markWithdrawn = useCallback((jobId: string) => {
    setWithdrawnJobIds((current) => new Set(current).add(jobId))
  }, [])

  const refresh = useCallback(() => setNonce((n) => n + 1), [])

  const value = useMemo<JobActionsValue>(
    () => ({
      savedJobIds,
      appliedJobIds,
      withdrawnJobIds,
      ready,
      isSaved: (jobId) => savedJobIds.has(jobId),
      hasApplied: (jobId) => appliedJobIds.has(jobId),
      hasWithdrawn: (jobId) => withdrawnJobIds.has(jobId),
      toggleSaved,
      markApplied,
      markWithdrawn,
      refresh,
    }),
    [savedJobIds, appliedJobIds, withdrawnJobIds, ready, toggleSaved, markApplied, markWithdrawn, refresh],
  )

  return <JobActionsContext.Provider value={value}>{children}</JobActionsContext.Provider>
}

export function useJobActions(): JobActionsValue {
  const ctx = useContext(JobActionsContext)
  if (!ctx) throw new Error('useJobActions must be used within a JobActionsProvider')
  return ctx
}
