import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { Chip, Notice, SkeletonLines, TextArea } from '../../components/ui'
import { NotFoundPage } from '../NotFoundPage'
import { useToken } from '../../auth/auth'
import { useJobActions } from '../../lib/jobActions'
import { ApiError, applyToJob, fetchClinicianProfile, fetchJobByReference } from '../../lib/api'
import { durationLabel, formatLongDate, formatPay } from '../../lib/format'
import { jobPath } from '../../lib/seo'
import type { ClinicianProfile, Job } from '../../lib/types'

/**
 * The apply screen.
 *
 * Two things it does that a bare textarea does not. It shows the clinician exactly
 * what the facility will see beside their message — profile gaps included — because
 * that is the moment they will actually fix them. And it offers a draft behind a
 * button rather than pre-filling one: a composer that fills itself produces a
 * hundred identical cover letters, which helps nobody on either side.
 */
export function ClinicianApplyPage() {
  const { referenceId = '' } = useParams()
  const token = useToken()
  const navigate = useNavigate()
  const { markApplied, hasApplied } = useJobActions()

  const [job, setJob] = useState<Job | null>(null)
  const [profile, setProfile] = useState<ClinicianProfile | null>(null)
  const [text, setText] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [notFound, setNotFound] = useState(false)

  useEffect(() => {
    if (!token) return
    let cancelled = false

    Promise.all([fetchJobByReference(referenceId), fetchClinicianProfile(token)])
      .then(([jobResult, profileResult]) => {
        if (cancelled) return
        setJob(jobResult)
        setProfile(profileResult)
      })
      .catch((err: Error) => {
        if (cancelled) return
        if (err instanceof ApiError && err.status === 404) setNotFound(true)
        else setError(err.message)
      })

    return () => {
      cancelled = true
    }
  }, [referenceId, token])

  function useDraft() {
    if (!job || !profile) return
    const credential = profile.discipline ? `, ${profile.discipline}` : ''
    const years = profile.yearsExperience ? ` I have ${profile.yearsExperience} years in ${profile.specialty ?? job.specialty}.` : ''
    const licensed = profile.licensedStateAbbrs.includes(job.stateAbbr)
      ? ` I already hold an active license in ${job.state}, so credentialing should be quick.`
      : ''
    setText(
      `Hello,\n\nI would like to be considered for the ${job.specialty} ${job.jobType.toLowerCase()} position at ${job.facility} in ${job.city}, ${job.stateAbbr} (job ${job.referenceId}).${years}${licensed}\n\nThe dates and schedule described work well for me and I can be available for a call this week.\n\nBest regards,\n${profile.firstName} ${profile.lastName}${credential}`,
    )
  }

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    if (!token || !job) return

    setBusy(true)
    setError(null)
    try {
      await applyToJob(token, job.jobId, text)
      markApplied(job.jobId)
      navigate('/clinician/applications', { replace: true })
    } catch (err) {
      setError((err as Error).message)
      setBusy(false)
    }
  }

  if (notFound) return <NotFoundPage title="That job is no longer open" />

  if (!job || !profile) {
    return (
      <div className="container dash">
        <div className="card card-pad">
          <SkeletonLines count={4} />
        </div>
      </div>
    )
  }

  if (hasApplied(job.jobId)) {
    return (
      <div className="container dash">
        <Notice tone="success">
          You have already applied to this job. Track it from <Link to="/clinician/applications">your applications</Link>.
        </Notice>
      </div>
    )
  }

  return (
    <div className="container dash">
      <div className="dash-grid">
        <form className="card" onSubmit={submit}>
          <div className="card-head">
            <h1 style={{ fontSize: 17 }}>Apply to this job</h1>
            <Link to={jobPath(job)} className="small">
              Back to the posting
            </Link>
          </div>

          <div className="card-body stack" style={{ gap: 16 }}>
            {error ? <Notice tone="error">{error}</Notice> : null}

            <div>
              <h2 style={{ fontSize: 15 }}>{job.title}</h2>
              <div className="job-row-meta" style={{ marginTop: 6 }}>
                <span className="m">
                  <Icon name="building" size={14} />
                  {job.facility}
                </span>
                <span className="m">
                  <Icon name="mapPin" size={14} />
                  {job.city}, {job.stateAbbr}
                </span>
                <span className="m num">
                  <Icon name="dollar" size={14} />
                  {formatPay(job.compValue, job.compUnit, job.compValueMax)}
                </span>
                <span className="m">
                  <Icon name="calendar" size={14} />
                  {formatLongDate(job.startDate, 'Flexible')} · {durationLabel(job)}
                </span>
              </div>
            </div>

            <div>
              <div className="row" style={{ justifyContent: 'space-between', marginBottom: 6 }}>
                <span className="field-label">Your message to the recruiter</span>
                <button type="button" className="btn btn-ghost btn-sm" onClick={useDraft}>
                  <Icon name="edit" size={13} /> Start from a draft
                </button>
              </div>
              <TextArea
                value={text}
                onChange={(e) => setText(e.target.value)}
                required
                maxLength={10000}
                rows={12}
                placeholder="Say what interests you about the assignment, when you could start, and anything about your licensure that would speed things up."
              />
              <span className="field-hint">
                This goes to the facility as a real message and opens a thread you can both reply to.
              </span>
            </div>

            <div className="form-actions">
              <button type="submit" className="btn btn-go btn-lg" disabled={busy || !text.trim()}>
                {busy ? 'Sending…' : 'Submit application'}
              </button>
              <Link to={jobPath(job)} className="btn btn-ghost">
                Cancel
              </Link>
            </div>
          </div>
        </form>

        <aside className="card card-pad">
          <h2 style={{ fontSize: 14, marginBottom: 12 }}>What the facility will see</h2>

          <ul className="side-list">
            <li>
              <span className="k">Name</span>
              <span className="v">
                {profile.firstName} {profile.lastName}
              </span>
            </li>
            <li>
              <span className="k">Credential</span>
              <span className="v">{profile.discipline ?? '—'}</span>
            </li>
            <li>
              <span className="k">Specialty</span>
              <span className="v">{profile.specialty ?? '—'}</span>
            </li>
            <li>
              <span className="k">Experience</span>
              <span className="v">{profile.yearsExperience ? `${profile.yearsExperience} years` : '—'}</span>
            </li>
            <li>
              <span className="k">Licensed in {job.stateAbbr}</span>
              <span className="v">
                {profile.licensedStateAbbrs.includes(job.stateAbbr) ? (
                  <Chip tone="green" icon="check">Yes</Chip>
                ) : (
                  <Chip tone="amber">Not yet</Chip>
                )}
              </span>
            </li>
          </ul>

          {profile.profileGaps.length > 0 ? (
            <Notice tone="warn">
              Still missing from your profile: {profile.profileGaps.slice(0, 3).join(', ')}.{' '}
              <Link to="/clinician/account">Fill these in</Link> — facilities read them before your message.
            </Notice>
          ) : null}
        </aside>
      </div>
    </div>
  )
}
