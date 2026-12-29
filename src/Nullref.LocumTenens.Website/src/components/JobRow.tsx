import { Link } from 'react-router-dom'
import { Icon } from './Icons'
import { ShortageBadge } from './LocationInsight'
import { Chip, StateBadge } from './ui'
import { useAuth } from '../auth/auth'
import { useJobActions } from '../lib/jobActions'
import { durationLabel, formatDate, formatPay, formatPosted, payUnitLabel } from '../lib/format'
import { jobPath } from '../lib/seo'
import type { JobListItem } from '../lib/types'

/**
 * One result row.
 *
 * The live site's result card carries a title, a date, a state abbreviation and a
 * two-line snippet of raw assignment notes — which means the two questions every
 * clinician actually asks ("what does it pay?" and "when does it run?") are not on
 * it at all, and the only way to find out is to open the posting. Everything needed
 * to triage is on this row: pay with its unit spelled out, start date, length,
 * schedule, and whether it is locums or permanent.
 */
export function JobRow({ job }: { job: JobListItem }) {
  const { session } = useAuth()
  const { isSaved, hasApplied, hasWithdrawn, toggleSaved } = useJobActions()
  const isClinician = session?.userType === 'clinician'

  const saved = isSaved(job.jobId)
  const applied = hasApplied(job.jobId)
  const withdrawn = hasWithdrawn(job.jobId)
  const to = jobPath(job)

  return (
    <article className="job-row">
      <div>
        <Link to={to} className="job-row-title">
          {job.title}
        </Link>

        <div className="job-row-meta">
          <span className="m">
            <Icon name="mapPin" size={14} />
            {job.city ? `${job.city}, ${job.stateAbbr}` : job.state}
          </span>
          <span className="m">
            <Icon name="calendar" size={14} />
            Starts {formatDate(job.startDate, 'flexible')}
          </span>
          <span className="m">
            <Icon name="clock" size={14} />
            {durationLabel(job)}
          </span>
          <span className="m">
            <Icon name="building" size={14} />
            {job.facility}
          </span>
        </div>

        {job.summary ? <p className="job-row-summary">{job.summary}</p> : null}

        <div className="job-row-chips">
          <Chip tone="blue">{job.specialty}</Chip>
          <Chip>{job.discipline}</Chip>
          <Chip>{job.jobType}</Chip>
          {job.isTelehealth ? (
            <Chip tone="plum" icon="video">
              Telehealth
            </Chip>
          ) : null}
          <ShortageBadge job={job} />
          {job.hot ? (
            <Chip tone="red" icon="trendUp">
              Urgent
            </Chip>
          ) : null}
          {job.featured ? <Chip tone="amber" icon="star">Featured</Chip> : null}
          <StateBadge abbr={job.stateAbbr} title={`${job.state} · ${job.region}`} />
        </div>
      </div>

      <div className="job-row-aside">
        <div>
          <div className="job-pay">
            {formatPay(job.compValue, job.compUnit, job.compValueMax)}
            <small>{payUnitLabel(job.compUnit)}</small>
          </div>
          <div className="job-posted">{formatPosted(job.postedDaysAgo)}</div>
        </div>

        <div className="job-row-actions">
          {isClinician ? (
            <button
              type="button"
              className={`save-btn${saved ? ' on' : ''}`}
              onClick={() => void toggleSaved(job.jobId)}
              aria-pressed={saved}
              aria-label={saved ? 'Remove from saved jobs' : 'Save this job'}
              title={saved ? 'Saved' : 'Save this job'}
            >
              <Icon name={saved ? 'bookmarkFilled' : 'bookmark'} size={15} />
            </button>
          ) : null}

          {/* A withdrawn application still occupies the (clinician, job) row — the
              API returns a conflict on re-apply — so the card gets its own state
              rather than offering a button that cannot succeed. */}
          {applied && withdrawn ? (
            <span className="chip">Withdrawn</span>
          ) : applied ? (
            <span className="chip chip-green" title="You have applied to this job">
              <Icon name="check" size={12} /> Applied
            </span>
          ) : (
            <Link to={to} className="btn btn-outline btn-sm">
              View job
            </Link>
          )}
        </div>
      </div>
    </article>
  )
}

/** The compact form used in sidebars, dashboards and "more jobs like this". */
export function JobMini({ job }: { job: JobListItem }) {
  return (
    <Link to={jobPath(job)} className="job-mini">
      <div className="job-mini-title">{job.title}</div>
      <div className="job-mini-meta">
        <span>
          {job.city}, {job.stateAbbr}
        </span>
        <span className="num">{formatPay(job.compValue, job.compUnit, job.compValueMax)}</span>
        <span>{durationLabel(job)}</span>
      </div>
    </Link>
  )
}
