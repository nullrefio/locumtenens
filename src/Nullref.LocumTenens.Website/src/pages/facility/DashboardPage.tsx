import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { StatusBadge } from '../../components/StatusBadge'
import { EmptyState, Notice, SkeletonLines, Stat } from '../../components/ui'
import { useAuth } from '../../auth/auth'
import { canAccessAdmin, fetchFacilityDashboard } from '../../lib/api'
import { formatNumber, formatRelative, initials } from '../../lib/format'
import type { FacilityDashboard } from '../../lib/types'

/**
 * The facility home screen.
 *
 * The number this page is really about is the unread applicant count — everything
 * else is context for it. A recruiter opening this should be able to tell in one
 * glance whether anything needs them today.
 */
export function FacilityDashboardPage() {
  const { session } = useAuth()
  const token = session?.token
  const [data, setData] = useState<FacilityDashboard | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!token) return
    let cancelled = false
    fetchFacilityDashboard(token)
      .then((result) => !cancelled && setData(result))
      .catch((err: Error) => !cancelled && setError(err.message))
    return () => {
      cancelled = true
    }
  }, [token])

  if (error) {
    return (
      <div className="container dash">
        <Notice tone="error">{error}</Notice>
      </div>
    )
  }

  if (!data) {
    return (
      <div className="container dash">
        <div className="card card-pad">
          <SkeletonLines count={4} />
        </div>
      </div>
    )
  }

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>{data.facilityName}</h1>
          <p>
            {data.unreadApplicationCount > 0
              ? `${formatNumber(data.unreadApplicationCount)} ${data.unreadApplicationCount === 1 ? 'application has' : 'applications have'} not been opened yet.`
              : 'Every application has been opened. Nothing waiting.'}
          </p>
        </div>
        <div className="section-head-actions">
          {canAccessAdmin(session) ? (
            <Link to="/admin" className="btn btn-outline">
              <Icon name="shield" size={15} /> Admin
            </Link>
          ) : null}
          <Link to="/facility/jobs/new" className="btn btn-go">
            <Icon name="plus" size={15} /> Post a job
          </Link>
        </div>
      </div>

      <div className="stat-row">
        <Stat value={formatNumber(data.activeJobCount)} label="Live postings" to="/facility/jobs" />
        <Stat value={formatNumber(data.totalApplicationCount)} label="Applications" to="/facility/applications" />
        <Stat
          value={formatNumber(data.unreadApplicationCount)}
          label="Not yet opened"
          tone={data.unreadApplicationCount > 0 ? 'warn' : undefined}
          to="/facility/applications?unread=1"
        />
        {/* No date-range filter exists on the applications list, so this one stays a static
            tile rather than link to a page that can't actually show "just the last 7 days". */}
        <Stat value={formatNumber(data.applicationsLast7Days)} label="Last 7 days" tone="accent" />
        <Stat value={formatNumber(data.unreadMessageCount)} label="Unread messages" to="/facility/messages" />
      </div>

      <div className="dash-grid">
        <section className="card">
          <div className="card-head">
            <h2>Latest applicants</h2>
            <Link to="/facility/applications" className="small">
              Open the inbox
            </Link>
          </div>

          {data.recentApplications.length === 0 ? (
            <EmptyState
              icon="users"
              title="No applications yet"
              action={
                <Link to="/facility/jobs/new" className="btn btn-primary">
                  Post a job
                </Link>
              }
            >
              Postings appear on their specialty and state pages immediately, so applications usually start within a
              day.
            </EmptyState>
          ) : (
            <div>
              {data.recentApplications.map((application) => (
                <Link
                  key={application.applicationId}
                  to={`/facility/applications/${application.applicationId}`}
                  className={`applicant${application.isUnread ? ' unread' : ''}`}
                  style={{ color: 'inherit' }}
                >
                  <span className="applicant-avatar" aria-hidden="true">
                    {initials(application.clinicianName)}
                  </span>
                  <div>
                    <span className="applicant-name">{application.clinicianName}</span>
                    <div className="applicant-head">
                      {application.clinicianHeadline ?? application.clinicianSpecialty ?? 'Profile not completed'}
                    </div>
                    <div className="applicant-meta">
                      <span className="chip">{application.jobTitle.split('—')[0].trim()}</span>
                      {application.isLicensedInJobState ? (
                        <span className="chip chip-green">
                          <Icon name="check" size={11} /> Licensed in state
                        </span>
                      ) : (
                        <span className="chip chip-amber">Needs licensure</span>
                      )}
                    </div>
                  </div>
                  <div className="applicant-aside">
                    <StatusBadge
                      status={application.status}
                      isWithdrawn={application.isWithdrawn}
                      isArchived={application.isArchived}
                    />
                    <span className="tiny faint">{formatRelative(application.appliedTimestamp)}</span>
                  </div>
                </Link>
              ))}
            </div>
          )}
        </section>

        <div className="stack" style={{ gap: 16 }}>
          <section className="card">
            <div className="card-head">
              <h2>Pipeline</h2>
              <Link to="/facility/applications" className="small">
                Open board
              </Link>
            </div>
            <div className="card-body">
              <ul className="side-list">
                {data.statusCounts.map((row) => (
                  <li key={row.status}>
                    <span className="k">
                      <StatusBadge status={row.status} />
                    </span>
                    <span className="v num">{formatNumber(row.count)}</span>
                  </li>
                ))}
              </ul>
            </div>
          </section>

          <section className="card">
            <div className="card-head">
              <h2>Postings drawing applicants</h2>
              <Link to="/facility/jobs" className="small">
                All postings
              </Link>
            </div>
            <div className="card-body">
              {data.topJobs.length === 0 ? (
                <p className="small muted">Nothing yet.</p>
              ) : (
                <ul className="side-list">
                  {data.topJobs.map((job) => (
                    <li key={job.jobId}>
                      <span className="k" style={{ maxWidth: '68%' }}>
                        <Link to={`/facility/applications?jobFilter=${job.jobId}`}>
                          {job.title.split('—')[0].trim()}
                        </Link>
                      </span>
                      <span className="v num">
                        {formatNumber(job.applicationCount)}
                        {job.unreadCount > 0 ? (
                          <span className="chip chip-blue" style={{ marginLeft: 6 }}>
                            {job.unreadCount} new
                          </span>
                        ) : null}
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </section>
        </div>
      </div>
    </div>
  )
}
