import { useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { Pipeline, StatusBadge } from '../../components/StatusBadge'
import { Chip, ConfirmDialog, EmptyState, Notice, SkeletonLines } from '../../components/ui'
import { useToken } from '../../auth/auth'
import { useJobActions } from '../../lib/jobActions'
import { fetchClinicianApplications, withdrawApplication } from '../../lib/api'
import { formatPay, formatRelative } from '../../lib/format'
import { jobPath } from '../../lib/seo'
import { PIPELINE } from '../../lib/types'
import type { ApplicationStatus, ClinicianApplication } from '../../lib/types'

/**
 * Every application the clinician has made, with where each one stands.
 *
 * The stage filter chips are computed from what is actually in the list rather than
 * from the full set of stages, so there is never a chip that filters to nothing.
 */
export function ClinicianApplicationsPage() {
  const token = useToken()
  const { markWithdrawn } = useJobActions()

  const [applications, setApplications] = useState<ClinicianApplication[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [filter, setFilter] = useState<ApplicationStatus | 'all'>('all')
  const [confirming, setConfirming] = useState<ClinicianApplication | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    if (!token) return
    let cancelled = false
    fetchClinicianApplications(token)
      .then((res) => !cancelled && setApplications(res.items))
      .catch((err: Error) => !cancelled && setError(err.message))
    return () => {
      cancelled = true
    }
  }, [token])

  const counts = useMemo(() => {
    const map = new Map<ApplicationStatus, number>()
    for (const application of applications ?? []) {
      if (application.isWithdrawn) continue
      map.set(application.status, (map.get(application.status) ?? 0) + 1)
    }
    return map
  }, [applications])

  const visible = useMemo(
    () => (applications ?? []).filter((x) => filter === 'all' || (!x.isWithdrawn && x.status === filter)),
    [applications, filter],
  )

  async function confirmWithdraw() {
    if (!token || !confirming) return
    setBusy(true)
    try {
      await withdrawApplication(token, confirming.job.jobId)
      markWithdrawn(confirming.job.jobId)
      setApplications((current) =>
        (current ?? []).map((x) =>
          x.applicationId === confirming.applicationId ? { ...x, isWithdrawn: true } : x,
        ),
      )
      setConfirming(null)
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
          <h1 style={{ fontSize: 22 }}>My applications</h1>
          <p>Every application you have submitted, and where each one stands.</p>
        </div>
        <Link to="/jobs" className="btn btn-outline btn-sm">
          Find more jobs
        </Link>
      </div>

      {error ? <Notice tone="error">{error}</Notice> : null}

      {applications === null && error ? null : applications === null ? (
        <div className="card card-pad">
          <SkeletonLines count={4} />
        </div>
      ) : applications.length === 0 ? (
        <div className="card">
          <EmptyState
            icon="briefcase"
            title="You have not applied to anything yet"
            action={
              <Link to="/jobs" className="btn btn-primary">
                Search jobs
              </Link>
            }
          >
            Applying sends your message and your profile straight to the facility's recruiter and opens a thread you can
            follow here.
          </EmptyState>
        </div>
      ) : (
        <>
          <div className="active-filters" style={{ marginBottom: 14 }}>
            <button
              type="button"
              className={`chip${filter === 'all' ? ' chip-blue' : ''}`}
              onClick={() => setFilter('all')}
              style={{ cursor: 'pointer' }}
            >
              All ({applications.length})
            </button>
            {PIPELINE.filter((stage) => counts.get(stage)).map((stage) => (
              <button
                key={stage}
                type="button"
                className={`chip${filter === stage ? ' chip-blue' : ''}`}
                onClick={() => setFilter(stage)}
                style={{ cursor: 'pointer' }}
              >
                {stage} ({counts.get(stage)})
              </button>
            ))}
          </div>

          <div className="card">
            {visible.map((application) => (
              <div key={application.applicationId} className="applicant applicant-list">
                <div>
                  <Link to={jobPath(application.job)} className="applicant-name">
                    {application.job.title}
                  </Link>
                  <div className="applicant-head">
                    {application.job.facility} · {application.job.city}, {application.job.stateAbbr} ·{' '}
                    <span className="num">
                      {formatPay(application.job.compValue, application.job.compUnit, application.job.compValueMax)}
                    </span>
                  </div>

                  <div style={{ maxWidth: 340, marginTop: 12 }}>
                    <Pipeline status={application.status} muted={application.isWithdrawn} labels />
                  </div>

                  <details style={{ marginTop: 12 }}>
                    <summary className="small muted" style={{ cursor: 'pointer' }}>
                      What you sent
                    </summary>
                    <p className="small" style={{ marginTop: 8, whiteSpace: 'pre-wrap' }}>
                      {application.text}
                    </p>
                  </details>
                </div>

                <div className="applicant-aside">
                  <StatusBadge status={application.status} isWithdrawn={application.isWithdrawn} />
                  <span className="tiny faint">Applied {formatRelative(application.appliedTimestamp)}</span>
                  {application.isWithdrawn ? null : application.isViewedByFacility ? (
                    <Chip tone="green" icon="check">
                      Opened by the facility
                    </Chip>
                  ) : (
                    <Chip>Not opened yet</Chip>
                  )}
                  {!application.isWithdrawn && application.status !== 'Hired' ? (
                    <button type="button" className="btn btn-ghost btn-sm" onClick={() => setConfirming(application)}>
                      Withdraw
                    </button>
                  ) : null}
                </div>
              </div>
            ))}
          </div>
        </>
      )}

      <ConfirmDialog
        open={confirming !== null}
        title="Withdraw this application?"
        text="The facility will no longer be able to advance it. Your application stays on record, so you cannot re-apply to the same posting afterwards."
        confirmLabel="Withdraw"
        busy={busy}
        onConfirm={() => void confirmWithdraw()}
        onCancel={() => setConfirming(null)}
      />
    </div>
  )
}
