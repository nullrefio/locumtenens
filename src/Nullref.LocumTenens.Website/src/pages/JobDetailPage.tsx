import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { Icon } from '../components/Icons'
import { JobMini } from '../components/JobRow'
import { LocationInsightCard, ShortageBadge } from '../components/LocationInsight'
import { JobLicensePath } from '../components/LicensingParts'
import { PayCalculator } from '../components/PayParts'
import { Chip, EmptyState, Notice, SkeletonLines, StateBadge } from '../components/ui'
import { NotFoundPage } from './NotFoundPage'
import { useAuth } from '../auth/auth'
import { useJobActions } from '../lib/jobActions'
import { ApiError, fetchJobByReference, fetchRelatedJobs } from '../lib/api'
import { durationLabel, formatDuration, formatLongDate, formatPay, formatPosted, payUnitLabel } from '../lib/format'
import { calculatorFromJob } from '../lib/pay'
import { PayContextBar } from '../components/PayContextBar'
import { formatHourly, toHourly } from '../lib/payContext'
import { applyMeta, facilityPath, jobMeta, payTopicPath, referenceIdFromSegment, statePath } from '../lib/seo'
import { useLookups } from '../lib/lookups'
import type { Job, JobListItem } from '../lib/types'

/**
 * `/allergy-jobs/dnp/arkansas/job-4K9QXTA2` — the same URL shape the live site
 * serves, so inbound links and indexed URLs survive the rebuild.
 *
 * Only the reference id is used to load the job; the three preceding segments are
 * there for humans and search engines. That means a stale or mistyped
 * specialty/state segment still resolves rather than 404-ing, which is the right
 * trade for a URL that gets copied into emails and job boards.
 */
export function JobDetailPage() {
  const { jobSegment = '' } = useParams()
  const referenceId = referenceIdFromSegment(jobSegment)

  const { session } = useAuth()
  const { hasApplied, hasWithdrawn, isSaved, toggleSaved } = useJobActions()
  const { specialtyBySlug } = useLookups()

  const [job, setJob] = useState<Job | null>(null)
  const [related, setRelated] = useState<JobListItem[]>([])
  const [loading, setLoading] = useState(true)
  const [notFound, setNotFound] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let cancelled = false
    setLoading(true)
    setNotFound(false)
    setError(null)
    setJob(null)
    setRelated([])

    fetchJobByReference(referenceId)
      .then((result) => {
        if (cancelled) return
        setJob(result)
        setLoading(false)
        applyMeta(jobMeta(result))
        return fetchRelatedJobs(result.jobId, 6)
      })
      .then((res) => {
        if (!cancelled && res) setRelated(res.items)
      })
      .catch((err: Error) => {
        if (cancelled) return
        if (err instanceof ApiError && err.status === 404) setNotFound(true)
        else setError(err.message)
        setLoading(false)
      })

    return () => {
      cancelled = true
    }
  }, [referenceId])

  if (notFound) return <NotFoundPage title="That job is no longer open" />

  if (loading) {
    return (
      <main className="container" style={{ padding: '32px 24px' }}>
        <div className="card card-pad">
          <div className="sk sk-title" style={{ width: '60%', height: 24 }} />
          <SkeletonLines count={5} />
        </div>
      </main>
    )
  }

  // A non-404 failure (network hiccup, a 500, a related-jobs fetch that threw)
  // must still land on a real page with a real <h1> — never a blank <main> with
  // nothing in it. See the front end's AGENTS.md, "Every page has exactly one
  // <h1>"; this mirrors NotFoundPage's own reasoning but stays visible since this
  // is a genuine error state, not an empty-results one.
  if (error || !job) {
    return (
      <main className="container" style={{ padding: '32px 24px' }}>
        <div className="card card-pad">
          <h1>That job couldn't be loaded</h1>
          <Notice tone="error">{error ?? 'Something went wrong loading this job.'}</Notice>
          <div className="row" style={{ marginTop: 16 }}>
            <Link to="/jobs" className="btn btn-primary">
              Search jobs
            </Link>
          </div>
        </div>
      </main>
    )
  }

  const isClinician = session?.userType === 'clinician'
  const applied = hasApplied(job.jobId)
  const withdrawn = hasWithdrawn(job.jobId)
  const saved = isSaved(job.jobId)
  const specialty = specialtyBySlug(job.specialtySlug)

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb
            items={[
              { label: 'Home', to: '/' },
              { label: `${job.specialty} jobs`, to: `/${job.specialtySlug}-jobs` },
              { label: job.state, to: `/${job.specialtySlug}-jobs/${job.stateSlug}` },
              { label: `Job ${job.referenceId}` },
            ]}
          />
        </div>
      </div>

      <div className="container detail-layout">
        <div>
          <article className="card">
            <header className="detail-head">
              <h1>{job.title}</h1>
              <div className="job-row-meta" style={{ marginTop: 10 }}>
                <span className="m">
                  <Icon name="building" size={14} />
                  {job.facilitySlug ? <Link to={facilityPath(job.facilitySlug)}>{job.facility}</Link> : job.facility}
                </span>
                <span className="m">
                  <Icon name="mapPin" size={14} />
                  {job.city}, {job.state}
                </span>
                <span className="m">
                  <Icon name="clock" size={14} />
                  {formatPosted(job.postedDaysAgo)}
                </span>
                <span className="m num">Job ID {job.referenceId}</span>
              </div>
              <div className="job-row-chips" style={{ marginTop: 12 }}>
                <Chip tone="blue">{job.specialty}</Chip>
                <Chip>{job.discipline}</Chip>
                <Chip>{job.jobType}</Chip>
                {job.isTelehealth ? <Chip tone="plum" icon="video">Telehealth</Chip> : null}
                <ShortageBadge job={job} />
                {job.hot ? <Chip tone="red" icon="trendUp">Urgent</Chip> : null}
                {job.featured ? <Chip tone="amber" icon="star">Featured</Chip> : null}
                <StateBadge abbr={job.stateAbbr} title={`${job.state} · ${job.region}`} />
              </div>
            </header>

            {/* The four things a clinician decides on, above everything else. On the
                live site these are scattered through a wall of free text. */}
            <dl className="detail-facts">
              <div className="detail-fact">
                <dt>Compensation</dt>
                <dd className="num">{formatPay(job.compValue, job.compUnit, job.compValueMax)}</dd>
              </div>
              <div className="detail-fact">
                <dt>Start date</dt>
                <dd>{formatLongDate(job.startDate, 'Flexible')}</dd>
              </div>
              <div className="detail-fact">
                <dt>Length</dt>
                <dd>{durationLabel(job)}</dd>
              </div>
              <div className="detail-fact">
                <dt>Hours per week</dt>
                <dd>{job.hoursPerWeek ?? '—'}</dd>
              </div>
            </dl>

            {job.highlights.length > 0 ? (
              <section className="detail-section">
                <h2>At a glance</h2>
                <ul className="highlight-list">
                  {job.highlights.map((line) => (
                    <li key={line}>
                      <Icon name="check" size={14} />
                      {line}
                    </li>
                  ))}
                </ul>
              </section>
            ) : null}

            <section className="detail-section">
              <h2>About this assignment</h2>
              {job.description.map((paragraph, index) => (
                <p key={index}>{paragraph}</p>
              ))}
            </section>

            <section className="detail-section">
              <h2>Schedule</h2>
              <ul className="side-list">
                <li>
                  <span className="k">Shift</span>
                  <span className="v">{job.shift ?? '—'}</span>
                </li>
                <li>
                  <span className="k">Call</span>
                  <span className="v">{job.call ?? '—'}</span>
                </li>
                <li>
                  <span className="k">Assignment dates</span>
                  <span className="v">
                    {formatLongDate(job.startDate, 'Flexible')} – {formatLongDate(job.endDate, 'ongoing')}
                  </span>
                </li>
                <li>
                  <span className="k">Setting</span>
                  <span className="v">{job.setting ?? job.facilitySetting ?? '—'}</span>
                </li>
              </ul>
            </section>

            {job.requirements.length > 0 ? (
              <section className="detail-section">
                <h2>Requirements</h2>
                <ul className="req-list">
                  {job.requirements.map((line) => (
                    <li key={line}>
                      <Icon name="checkCircle" size={15} />
                      {line}
                    </li>
                  ))}
                  <li>
                    <Icon name="checkCircle" size={15} />
                    {job.isBoardCertificationRequired
                      ? 'Board certification required'
                      : 'Board certification not required'}
                  </li>
                </ul>
              </section>
            ) : null}

            <section className="detail-section">
              <h2>About {job.facility}</h2>
              <ul className="side-list">
                <li>
                  <span className="k">Setting</span>
                  <span className="v">{job.facilitySetting ?? '—'}</span>
                </li>
                <li>
                  <span className="k">Location</span>
                  <span className="v">
                    {job.facilityCity ?? job.city}, {job.stateAbbr}
                  </span>
                </li>
                {job.facilityBedCount ? (
                  <li>
                    <span className="k">Beds</span>
                    <span className="v num">{job.facilityBedCount}</span>
                  </li>
                ) : null}
              </ul>
              {job.facilitySlug ? (
                <Link to={facilityPath(job.facilitySlug)} className="btn btn-outline btn-sm" style={{ marginTop: 14 }}>
                  See all jobs at this facility <Icon name="arrowRight" size={14} />
                </Link>
              ) : null}
            </section>

            <section className="detail-section" data-testid="job-pay-context">
              <h2>How this pay compares</h2>
              <PayContextBar
                specialtySlug={job.specialtySlug}
                disciplineSlug={job.disciplineSlug}
                stateSlug={job.stateSlug}
                own={jobOwnPay(job)}
                title={`Staff wage and advertised pay for ${job.specialty} in ${job.state}`}
              />
            </section>

            <LocationInsightCard referenceId={job.referenceId} />
          </article>

          {related.length > 0 ? (
            <section className="card" style={{ marginTop: 16 }}>
              <div className="card-head">
                <h2>More {job.specialty} jobs</h2>
                <Link to={`/${job.specialtySlug}-jobs`} className="small">
                  See all
                </Link>
              </div>
              <div className="card-body" style={{ paddingTop: 4, paddingBottom: 4 }}>
                {related.map((item) => (
                  <JobMini key={item.jobId} job={item} />
                ))}
              </div>
            </section>
          ) : null}
        </div>

        <aside>
          <div className="card card-pad apply-card">
            <div className="apply-pay num">
              {formatPay(job.compValue, job.compUnit, job.compValueMax)}
              <small>{payUnitLabel(job.compUnit)}</small>
            </div>

            <ul className="side-list" style={{ margin: '16px 0' }}>
              <li>
                <span className="k">Starts</span>
                <span className="v">{formatLongDate(job.startDate, 'Flexible')}</span>
              </li>
              {/* Type sits directly below, so a permanent posting would otherwise
                  read "Length: Permanent / Type: Permanent". Drop the row instead. */}
              {formatDuration(job) ? (
                <li>
                  <span className="k">Length</span>
                  <span className="v">{formatDuration(job)}</span>
                </li>
              ) : null}
              <li>
                <span className="k">Type</span>
                <span className="v">{job.jobType}</span>
              </li>
              <li>
                <span className="k">Credential</span>
                <span className="v">{job.discipline}</span>
              </li>
            </ul>

            {/* Null unless the API sent a path for this caller (a signed-in clinician). */}
            <JobLicensePath job={job} />

            {applied && withdrawn ? (
              <Notice tone="warn">
                You withdrew this application. Message the facility if you would like to be reconsidered.
              </Notice>
            ) : applied ? (
              <Notice tone="success">
                You applied to this job. Track it from{' '}
                <Link to="/clinician/applications">your applications</Link>.
              </Notice>
            ) : (
              <Link
                to={isClinician ? `/clinician/apply/${job.referenceId}` : `/clinician/login?next=/clinician/apply/${job.referenceId}`}
                className="btn btn-go btn-block btn-lg"
              >
                Apply now
              </Link>
            )}

            {isClinician ? (
              <button
                type="button"
                className={`btn btn-outline btn-block${saved ? ' active' : ''}`}
                style={{ marginTop: 8 }}
                onClick={() => void toggleSaved(job.jobId)}
              >
                <Icon name={saved ? 'bookmarkFilled' : 'bookmark'} size={15} />
                {saved ? 'Saved' : 'Save this job'}
              </button>
            ) : null}

            <p className="tiny faint" style={{ marginTop: 12 }}>
              Applying opens a direct message thread with the facility's recruiter. No agency in between.
            </p>
          </div>

          <div className="card card-pad" style={{ marginTop: 12 }}>
            <h3 style={{ fontSize: 14, marginBottom: 10 }}>Keep looking</h3>
            <div className="stack" style={{ gap: 6 }}>
              <Link to={`/${job.specialtySlug}-jobs`} className="small">
                All {job.specialty} jobs
              </Link>
              <Link to={`/${job.specialtySlug}-jobs/${job.stateSlug}`} className="small">
                {job.specialty} jobs in {job.state}
              </Link>
              <Link to={`/${job.disciplineSlug}-jobs`} className="small">
                All {job.discipline} jobs
              </Link>
              <Link to={statePath({ slug: job.stateSlug })} className="small">
                Everything open in {job.state}
              </Link>
              {specialty ? (
                <Link to={payTopicPath(specialty)} className="small">
                  What {job.specialty} pays elsewhere
                </Link>
              ) : null}
            </div>
          </div>

          {/* The weekly package, pre-filled from this posting. Collapsed so it does not crowd the apply card. */}
          <details className="card card-pad" style={{ marginTop: 12 }} data-testid="job-pay-calculator">
            <summary style={{ cursor: 'pointer', fontWeight: 600, fontSize: 14 }}>Work out the weekly package</summary>
            <div style={{ marginTop: 12 }}>
              <PayCalculator key={job.jobId} initial={calculatorFromJob(job)} heading="From this posting" compact referenceId={job.referenceId} />
            </div>
          </details>
        </aside>
      </div>
    </main>
  )
}

/** The posting's own pay on the pay-context axis, converted to an hourly figure by the same rule as the advertised band. */
function jobOwnPay(job: Pick<Job, 'compUnit' | 'compValue' | 'compValueMax'>) {
  const low = toHourly(job.compValue, job.compUnit)
  if (low == null) return null
  const high = toHourly(job.compValueMax, job.compUnit)
  return { low, high, label: high != null && high > low ? `${formatHourly(low)} to ${formatHourly(high)}` : formatHourly(low) }
}

/** Kept exported so the router can reuse the same not-found treatment. */
export function JobNotFound() {
  return (
    <main className="container" style={{ padding: '64px 24px' }}>
      <div className="card">
        <EmptyState icon="briefcase" title="That job is no longer open">
          Postings come down when they are filled. Try the specialty page it came from — there are almost always others.
        </EmptyState>
      </div>
    </main>
  )
}
