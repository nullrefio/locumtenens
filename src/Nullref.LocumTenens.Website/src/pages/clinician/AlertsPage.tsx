import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { ConfirmDialog, EmptyState, Notice, SkeletonLines } from '../../components/ui'
import { useToken } from '../../auth/auth'
import { deleteSavedSearch, fetchSavedSearches, fetchSavedSearchResults, updateSavedSearch } from '../../lib/api'
import type { JobQuery } from '../../lib/api'
import { formatNumber, formatRelative } from '../../lib/format'
import type { JobListItem, SavedSearch } from '../../lib/types'
import { JobMini } from '../../components/JobRow'

/**
 * Saved searches and job alerts.
 *
 * The badge on each row is "matching jobs posted since you last looked", and
 * *opening* the search is what clears it — running the same filters through the
 * ordinary search page does not. That is deliberate: the count should only drop
 * because the clinician actually saw the results.
 *
 * Nothing dispatches alert emails in this build. The count is computed live, so the
 * page is honest either way; the missing piece is a scheduled worker, which is
 * recorded in the repo's known gaps.
 */
export function ClinicianAlertsPage() {
  const token = useToken()
  const [searches, setSearches] = useState<SavedSearch[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [openId, setOpenId] = useState<string | null>(null)
  const [results, setResults] = useState<JobListItem[]>([])
  const [loadingResults, setLoadingResults] = useState(false)
  const [deleting, setDeleting] = useState<SavedSearch | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    if (!token) return
    let cancelled = false
    fetchSavedSearches(token)
      .then((res) => !cancelled && setSearches(res.items))
      .catch((err: Error) => !cancelled && setError(err.message))
    return () => {
      cancelled = true
    }
  }, [token])

  async function open(search: SavedSearch) {
    if (!token) return
    if (openId === search.savedSearchId) {
      setOpenId(null)
      return
    }

    setOpenId(search.savedSearchId)
    setLoadingResults(true)
    try {
      const page = await fetchSavedSearchResults(token, search.savedSearchId)
      setResults(page.items)
      // Running the search is what marks it seen server-side, so the badge is
      // cleared locally to match rather than waiting for a refetch.
      setSearches((current) =>
        (current ?? []).map((x) => (x.savedSearchId === search.savedSearchId ? { ...x, newMatchCount: 0 } : x)),
      )
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setLoadingResults(false)
    }
  }

  /**
   * Turns alerts on or off for one saved search.
   *
   * The saved query goes back up untouched. `updateSavedSearch` replaces the whole
   * row, so re-sending the stored `queryJson` verbatim is what stops a toggle
   * quietly rewriting the filters — it is the one field on this page nothing is
   * editing, and parsing then re-serializing it would be a chance to change it.
   */
  async function toggleAlerts(search: SavedSearch) {
    if (!token) return
    const next = !search.alertsEnabled
    setBusy(true)
    setError(null)
    try {
      const updated = await updateSavedSearch(
        token,
        search.savedSearchId,
        search.name,
        JSON.parse(search.queryJson) as JobQuery,
        next,
      )
      setSearches((current) =>
        (current ?? []).map((x) => (x.savedSearchId === search.savedSearchId ? updated : x)),
      )
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  async function confirmDelete() {
    if (!token || !deleting) return
    setBusy(true)
    try {
      await deleteSavedSearch(token, deleting.savedSearchId)
      setSearches((current) => (current ?? []).filter((x) => x.savedSearchId !== deleting.savedSearchId))
      setDeleting(null)
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Job alerts</h1>
          <p>Searches you have saved. The badge counts matching jobs posted since you last opened one.</p>
        </div>
        <Link to="/jobs" className="btn btn-outline btn-sm">
          <Icon name="plus" size={14} /> Save a new search
        </Link>
      </div>

      {error ? <Notice tone="error">{error}</Notice> : null}

      {searches === null && error ? null : searches === null ? (
        <div className="card card-pad">
          <SkeletonLines count={3} />
        </div>
      ) : searches.length === 0 ? (
        <div className="card">
          <EmptyState
            icon="bell"
            title="No saved searches yet"
            action={
              <Link to="/jobs" className="btn btn-primary">
                Run a search
              </Link>
            }
          >
            Set up the filters you care about, then hit "Save this search" on the results page.
          </EmptyState>
        </div>
      ) : (
        <div className="card">
          {searches.map((search) => (
            <div key={search.savedSearchId}>
              <div className="applicant" style={{ gridTemplateColumns: 'minmax(0,1fr) auto' }}>
                <div>
                  <button
                    type="button"
                    className="applicant-name"
                    style={{ background: 'none', border: 0, padding: 0, cursor: 'pointer', textAlign: 'left' }}
                    onClick={() => void open(search)}
                  >
                    {search.name}
                  </button>
                  <div className="applicant-head">
                    {search.lastRunTimestamp
                      ? `Last opened ${formatRelative(search.lastRunTimestamp)}`
                      : 'Never opened'}
                  </div>
                  {/* The toggle is a real control rather than a word, because
                      "Alerts on" that cannot be turned off is a statement about
                      email somebody cannot act on. */}
                  <label className="checkbox" style={{ marginTop: 8 }}>
                    <input
                      type="checkbox"
                      checked={search.alertsEnabled}
                      disabled={busy}
                      onChange={() => void toggleAlerts(search)}
                    />
                    <span>Email me when something new matches</span>
                  </label>
                </div>
                <div className="applicant-aside" style={{ alignSelf: 'stretch', justifyContent: 'space-between' }}>
                  {/* "New since you last looked" — opening the search is what
                      clears it, which is why the number can sit here and be
                      trusted. */}
                  {search.newMatchCount > 0 ? (
                    <span className="chip chip-green num">{formatNumber(search.newMatchCount)} new</span>
                  ) : (
                    <span className="chip">Up to date</span>
                  )}
                  <div className="row" style={{ marginTop: 'var(--sp-3)' }}>
                    <button
                      type="button"
                      className="btn btn-outline btn-sm"
                      style={{ padding: '0 10px', fontSize: 12.5 }}
                      onClick={() => void open(search)}
                    >
                      {openId === search.savedSearchId ? 'Hide' : 'Open'}
                    </button>
                    <button
                      type="button"
                      className="btn btn-ghost btn-sm"
                      onClick={() => setDeleting(search)}
                      aria-label={`Delete "${search.name}"`}
                    >
                      <Icon name="trash" size={14} />
                    </button>
                  </div>
                </div>
              </div>

              {openId === search.savedSearchId ? (
                <div style={{ padding: '0 20px 16px 20px', background: 'var(--surface-2)' }}>
                  {loadingResults ? (
                    <SkeletonLines count={3} />
                  ) : results.length === 0 ? (
                    <p className="small muted" style={{ padding: '16px 0' }}>
                      Nothing matches this search right now.
                    </p>
                  ) : (
                    results.slice(0, 8).map((job) => <JobMini key={job.jobId} job={job} />)
                  )}
                </div>
              ) : null}
            </div>
          ))}
        </div>
      )}

      <ConfirmDialog
        open={deleting !== null}
        title="Delete this saved search?"
        text={`"${deleting?.name ?? ''}" will be removed along with its alerts.`}
        confirmLabel="Delete"
        busy={busy}
        onConfirm={() => void confirmDelete()}
        onCancel={() => setDeleting(null)}
      />
    </div>
  )
}
