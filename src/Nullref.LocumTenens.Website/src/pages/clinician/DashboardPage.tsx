import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { JobMini } from '../../components/JobRow'
import { Pipeline, StatusBadge } from '../../components/StatusBadge'
import { EmptyState, Notice, SkeletonLines, Stat } from '../../components/ui'
import { ProfileCompletenessPanel, useProfileCompleteness } from '../../components/ProfileCompleteness'
import { InterviewStatusBadge, OfferStatusBadge } from '../../components/StatusPills'
import { useToken } from '../../auth/auth'
import { fetchClinicianDashboard, fetchClinicianInterviews, fetchClinicianOffers } from '../../lib/api'
import { formatDate, formatNumber, formatPay, formatRelative, parseApiDate } from '../../lib/format'
import { jobPath } from '../../lib/seo'
import type { ClinicianDashboard, ClinicianInterview, ClinicianOffer } from '../../lib/types'

/**
 * The clinician's home screen, from one request.
 *
 * The API assembles it server-side — counts, recent applications, recommendations
 * and saved jobs in a single response — rather than having this page make six
 * calls and visibly assemble itself over the first second.
 */
export function ClinicianDashboardPage() {
  const token = useToken()
  const [data, setData] = useState<ClinicianDashboard | null>(null)
  const [error, setError] = useState<string | null>(null)
  const completeness = useProfileCompleteness()

  // Interviews and offers are their own two requests rather than part of the
  // dashboard response, and they are worth making: an offer with an expiry date
  // that a clinician only finds by navigating to a tab is an offer that expires.
  const [interviews, setInterviews] = useState<ClinicianInterview[]>([])
  const [offers, setOffers] = useState<ClinicianOffer[]>([])

  useEffect(() => {
    if (!token) return
    let cancelled = false
    fetchClinicianDashboard(token)
      .then((result) => !cancelled && setData(result))
      .catch((err: Error) => !cancelled && setError(err.message))
    return () => {
      cancelled = true
    }
  }, [token])

  useEffect(() => {
    if (!token) return
    let cancelled = false
    Promise.all([fetchClinicianInterviews(token), fetchClinicianOffers(token)])
      .then(([interviewList, offerList]) => {
        if (cancelled) return
        setInterviews(interviewList.items)
        setOffers(offerList.items)
      })
      // These two panels simply do not appear if they fail. The dashboard's own
      // content is not held hostage to them.
      .catch(() => undefined)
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

  const needsProfile = (completeness?.percent ?? data.profileCompleteness) < 100
  const waitingInterviews = interviews.filter((x) => x.awaitingResponse)
  const waitingOffers = offers.filter((x) => x.awaitingResponse)

  /** Whole days until an offer lapses. Anything at three or under is called out. */
  const daysLeft = (iso: string | null | undefined) => {
    const date = parseApiDate(iso)
    return date === null ? null : Math.ceil((date.getTime() - Date.now()) / 86_400_000)
  }

  return (
    <div className="container dash">
      {/* Every page needs exactly one h1, including the ones behind a login — screen
          readers and the route smoke test both key off it. */}
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Your dashboard</h1>
          <p>
            {data.activeApplications > 0
              ? `${data.activeApplications} ${data.activeApplications === 1 ? 'application is' : 'applications are'} still in progress.`
              : 'Nothing in progress. Start with the recommendations below.'}
          </p>
        </div>
      </div>

      <div className="stat-row">
        <Stat value={formatNumber(data.totalApplications)} label="Applications" />
        <Stat value={formatNumber(data.activeApplications)} label="In progress" tone="accent" />
        <Stat value={formatNumber(data.interviewingCount)} label="Interviewing" tone="warn" />
        <Stat value={formatNumber(data.offerCount)} label="Offers" tone="good" />
        <Stat value={formatNumber(data.savedJobCount)} label="Saved jobs" />
      </div>

      {/* The nudge names the missing fields rather than showing a bare percentage,
          and each one links to the page that fixes it. "Your profile is 60%
          complete" tells someone off; "add your NPI number" tells them what to do. */}
      {needsProfile && completeness ? (
        <div style={{ marginBottom: 20 }}>
          <ProfileCompletenessPanel data={completeness} limit={4} />
        </div>
      ) : null}

      {/* Anything waiting on the clinician goes above the fold, before the things
          waiting on somebody else. */}
      {waitingOffers.length > 0 || waitingInterviews.length > 0 ? (
        <div className="card card-pad" style={{ marginBottom: 20 }}>
          <h2 style={{ fontSize: 16 }}>Waiting on you</h2>
          <ul className="waiting-list">
            {waitingOffers.map((offer) => {
              const days = daysLeft(offer.expiresOn)
              return (
                <li key={offer.offerId}>
                  <div>
                    <Link to="/clinician/offers" className="applicant-name">
                      Offer · {offer.jobTitle}
                    </Link>
                    <div className="applicant-head">
                      {offer.facility} · {formatPay(offer.compValue, offer.compUnit)} · starts{' '}
                      {formatDate(offer.startDate, 'flexible')}
                    </div>
                  </div>
                  <div className="applicant-aside">
                    <OfferStatusBadge status={offer.status} />
                    <span className={days !== null && days <= 3 ? 'tiny' : 'tiny faint'}>
                      {days === null
                        ? 'No expiry'
                        : days <= 0
                          ? 'Expires today'
                          : days === 1
                            ? 'Expires tomorrow'
                            : `${days} days to answer`}
                    </span>
                  </div>
                </li>
              )
            })}
            {waitingInterviews.map((interview) => (
              <li key={interview.interviewId}>
                <div>
                  <Link to="/clinician/interviews" className="applicant-name">
                    Interview · {interview.jobTitle}
                  </Link>
                  <div className="applicant-head">
                    {interview.facility} · {interview.slots.length} times offered · round {interview.round}
                  </div>
                </div>
                <div className="applicant-aside">
                  <InterviewStatusBadge status={interview.status} />
                  <span className="tiny faint">Invited {formatRelative(interview.createdTimestamp)}</span>
                </div>
              </li>
            ))}
          </ul>
        </div>
      ) : null}

      <div className="dash-grid">
        <div className="stack" style={{ gap: 16 }}>
          <section className="card">
            <div className="card-head">
              <h2>Recent applications</h2>
              <Link to="/clinician/applications" className="small">
                See all
              </Link>
            </div>
            {data.recentApplications.length === 0 ? (
              <EmptyState
                icon="briefcase"
                title="No applications yet"
                action={
                  <Link to="/jobs" className="btn btn-primary">
                    Find a job
                  </Link>
                }
              >
                When you apply, the facility's recruiter gets a message from you and you can track the reply here.
              </EmptyState>
            ) : (
              <div>
                {data.recentApplications.map((application) => (
                  <div key={application.applicationId} className="applicant applicant-compact">
                    <div>
                      <Link to={jobPath(application.job)} className="applicant-name">
                        {application.job.title}
                      </Link>
                      <div className="applicant-head">
                        {application.job.facility} · {application.job.city}, {application.job.stateAbbr}
                      </div>
                      <div style={{ maxWidth: 260, marginTop: 10 }}>
                        <Pipeline status={application.status} muted={application.isWithdrawn} />
                      </div>
                    </div>
                    <div className="applicant-aside">
                      <StatusBadge status={application.status} isWithdrawn={application.isWithdrawn} />
                      <span className="tiny faint">Applied {formatRelative(application.appliedTimestamp)}</span>
                      {!application.isViewedByFacility && !application.isWithdrawn ? (
                        <span className="tiny faint">Not opened yet</span>
                      ) : null}
                    </div>
                  </div>
                ))}
              </div>
            )}
          </section>

          <section className="card">
            <div className="card-head">
              <h2>Recommended for you</h2>
              <Link to="/jobs" className="small">
                Search jobs
              </Link>
            </div>
            <div className="card-body" style={{ paddingTop: 4, paddingBottom: 4 }}>
              {data.recommendedJobs.length === 0 ? (
                <EmptyState icon="search" title="Nothing to recommend yet">
                  Set your specialty on your profile and we will match against it.
                </EmptyState>
              ) : (
                data.recommendedJobs.map((job) => <JobMini key={job.jobId} job={job} />)
              )}
            </div>
          </section>
        </div>

        <div className="stack" style={{ gap: 16 }}>
          {interviews.some((x) => x.status === 'Confirmed') ? (
            <section className="card">
              <div className="card-head">
                <h2>Confirmed interviews</h2>
                <Link to="/clinician/interviews" className="small">
                  All interviews
                </Link>
              </div>
              <div className="card-body">
                <ul className="side-list">
                  {interviews
                    .filter((x) => x.status === 'Confirmed')
                    .map((interview) => (
                      <li key={interview.interviewId}>
                        <span className="k">{interview.facility}</span>
                        <span className="v">{formatDate(interview.scheduledStart, 'Time to be set')}</span>
                      </li>
                    ))}
                </ul>
              </div>
            </section>
          ) : null}

          <section className="card">
            <div className="card-head">
              <h2>Messages</h2>
              <Link to="/clinician/messages" className="small">
                Open inbox
              </Link>
            </div>
            <div className="card-body">
              {data.unreadMessageCount > 0 ? (
                <p className="small">
                  <strong>{formatNumber(data.unreadMessageCount)}</strong> unread{' '}
                  {data.unreadMessageCount === 1 ? 'message' : 'messages'} from facilities.
                </p>
              ) : (
                <p className="small muted">No unread messages.</p>
              )}
            </div>
          </section>

          <section className="card">
            <div className="card-head">
              <h2>Where your applications stand</h2>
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
              <h2>Recently saved</h2>
              <Link to="/clinician/saved" className="small">
                All saved
              </Link>
            </div>
            <div className="card-body" style={{ paddingTop: 4, paddingBottom: 4 }}>
              {data.recentSavedJobs.length === 0 ? (
                <p className="small muted" style={{ padding: '12px 0' }}>
                  Nothing saved yet. Use the <Icon name="bookmark" size={13} /> on any posting.
                </p>
              ) : (
                data.recentSavedJobs.map((job) => <JobMini key={job.jobId} job={job} />)
              )}
            </div>
          </section>
        </div>
      </div>
    </div>
  )
}
