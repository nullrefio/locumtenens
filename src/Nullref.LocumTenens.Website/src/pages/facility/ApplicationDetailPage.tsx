import { NPI_STATUS_LABEL } from '../../lib/npiCheckView'
import { useCallback, useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { Pipeline, StatusBadge } from '../../components/StatusBadge'
import { Chip, Notice, Select, SkeletonLines, TextArea } from '../../components/ui'
import { NotFoundPage } from '../NotFoundPage'
import { InterviewsPanel, OffersPanel } from './ApplicationScheduling'
import { useToken } from '../../auth/auth'
import {
  ApiError,
  createConversation,
  downloadApplicationResume,
  fetchApplication,
  updateApplicationArchived,
  updateApplicationStatus,
} from '../../lib/api'
import { formatDate, formatRelative, initials } from '../../lib/format'
import { clinicianProfilePath } from '../../lib/seo'
import { PIPELINE } from '../../lib/types'
import type { ApplicationDetail, ApplicationStatus } from '../../lib/types'

/**
 * One applicant, in full.
 *
 * Opening this page is what marks the application read and promotes a still-New row
 * to Reviewed — the API does it as a side effect of the read, so the inbox's unread
 * styling and the dashboard's counter both stay honest without anyone remembering
 * to press anything.
 */
export function FacilityApplicationDetailPage() {
  const { applicationId = '' } = useParams()
  const token = useToken()
  const navigate = useNavigate()

  const [application, setApplication] = useState<ApplicationDetail | null>(null)
  const [note, setNote] = useState('')
  const [noteDirty, setNoteDirty] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [notFound, setNotFound] = useState(false)
  const [messageDraft, setMessageDraft] = useState('')
  const [messageSent, setMessageSent] = useState(false)
  const [resumeBusy, setResumeBusy] = useState(false)

  useEffect(() => {
    if (!token) return
    let cancelled = false

    fetchApplication(token, applicationId)
      .then((result) => {
        if (cancelled) return
        setApplication(result)
        setNote(result.facilityNote ?? '')
        setNoteDirty(false)
      })
      .catch((err: Error) => {
        if (cancelled) return
        if (err instanceof ApiError && (err.status === 404 || err.status === 403)) setNotFound(true)
        else setError(err.message)
      })

    return () => {
      cancelled = true
    }
  }, [token, applicationId])

  /**
   * Scheduling and offers move the pipeline stage as a side effect — proposing
   * times moves an application to Interviewing, extending an offer moves it to
   * Offer, and accepting one moves it to Hired. The stage control in the sidebar
   * would otherwise keep showing the stage this page loaded with, which is the
   * kind of stale that gets clicked.
   */
  const reloadApplication = useCallback(() => {
    if (!token) return
    fetchApplication(token, applicationId)
      .then((result) => {
        setApplication(result)
        if (!noteDirty) setNote(result.facilityNote ?? '')
      })
      .catch((err: Error) => setError(err.message))
  }, [token, applicationId, noteDirty])

  async function save(status: ApplicationStatus, includeNote: boolean) {
    if (!token || !application) return

    setBusy(true)
    setError(null)
    try {
      // null leaves the note alone; an empty string clears it. Only send the note
      // when the recruiter actually edited it.
      const updated = await updateApplicationStatus(token, applicationId, status, includeNote ? note : null)
      setApplication(updated)
      setNoteDirty(false)
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  async function toggleArchived() {
    if (!token || !application) return
    setBusy(true)
    try {
      const updated = await updateApplicationArchived(token, applicationId, !application.isArchived)
      setApplication(updated)
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  async function downloadResume() {
    if (!token || !application?.clinicianHasResume) return
    setResumeBusy(true)
    setError(null)
    try {
      await downloadApplicationResume(token, applicationId, application.clinicianName)
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setResumeBusy(false)
    }
  }

  async function sendMessage(event: React.FormEvent) {
    event.preventDefault()
    if (!token || !application?.clinicianPartyId || !messageDraft.trim()) return

    setBusy(true)
    try {
      const conversation = await createConversation(token, {
        subject: `${application.jobTitle} (${application.jobReferenceId})`.slice(0, 300),
        jobId: application.jobId,
        recipientPartyIds: [application.clinicianPartyId],
        body: messageDraft,
      })
      setMessageSent(true)
      navigate(`/facility/messages/${conversation.conversationId}`)
    } catch (err) {
      setError((err as Error).message)
      setBusy(false)
    }
  }

  if (notFound) return <NotFoundPage title="That application is not available" />

  if (!application) {
    return (
      <div className="container dash">
        <div className="card card-pad">
          <SkeletonLines count={5} />
        </div>
      </div>
    )
  }

  return (
    <div className="container dash">
      <div className="row" style={{ marginBottom: 16 }}>
        <Link to="/facility/applications" className="btn btn-ghost btn-sm">
          <Icon name="chevronLeft" size={14} /> Back to applicants
        </Link>
      </div>

      {error ? <Notice tone="error">{error}</Notice> : null}

      <div className="dash-grid">
        <div className="stack" style={{ gap: 16 }}>
          <section className="card">
            <div className="card-body">
              <div className="row" style={{ gap: 14, alignItems: 'flex-start' }}>
                <span className="applicant-avatar" style={{ width: 48, height: 48, fontSize: 15 }} aria-hidden="true">
                  {initials(application.clinicianName)}
                </span>
                <div style={{ flex: 1 }}>
                  <h1 style={{ fontSize: 20, display: 'flex', alignItems: 'center', gap: 8 }}>
                    {application.clinicianName}
                    {application.clinicianSlug ? (
                      <a
                        href={clinicianProfilePath(application.clinicianSlug)}
                        target="_blank"
                        rel="noreferrer"
                        className="msg-item-profile-link"
                        title="Open this clinician's public profile"
                        aria-label="Open this clinician's public profile in a new tab"
                      >
                        <Icon name="externalLink" size={14} />
                      </a>
                    ) : null}
                  </h1>
                  <p className="muted small" style={{ marginTop: 2 }}>
                    {application.clinicianHeadline ?? 'This clinician has not written a headline yet.'}
                  </p>
                  <div className="applicant-meta">
                    {application.clinicianDiscipline ? <Chip tone="blue">{application.clinicianDiscipline}</Chip> : null}
                    {application.clinicianSpecialty ? <Chip>{application.clinicianSpecialty}</Chip> : null}
                    {application.clinicianYearsExperience ? (
                      <Chip>{application.clinicianYearsExperience} years</Chip>
                    ) : null}
                    {application.isLicensedInJobState ? (
                      <Chip tone="green" icon="check">
                        Licensed in {application.jobStateAbbr}
                      </Chip>
                    ) : (
                      <Chip tone="amber">Not yet licensed in {application.jobStateAbbr}</Chip>
                    )}
                  </div>
                </div>
                <StatusBadge
                  status={application.status}
                  isWithdrawn={application.isWithdrawn}
                  isArchived={application.isArchived}
                />
              </div>

              <div style={{ maxWidth: 460, marginTop: 20 }}>
                <Pipeline status={application.status} muted={application.isWithdrawn} labels />
              </div>
            </div>
          </section>

          <section className="card">
            <div className="card-head">
              <h2>Their message</h2>
              <span className="tiny faint">Applied {formatRelative(application.appliedTimestamp)}</span>
            </div>
            <div className="card-body">
              <p style={{ whiteSpace: 'pre-wrap', fontSize: 14.5 }}>{application.text}</p>
            </div>
          </section>

          <section className="card">
            <div className="card-head">
              <h2>Profile</h2>
              <button
                type="button"
                className="btn btn-primary btn-sm"
                onClick={() => void downloadResume()}
                disabled={resumeBusy || !application.clinicianHasResume}
                title={application.clinicianHasResume ? undefined : 'No resume on file for this applicant'}
              >
                {resumeBusy ? 'Downloading…' : 'Download resume'}
              </button>
            </div>
            <div className="card-body">
              {application.clinicianResumeSummary ? (
                <p style={{ fontSize: 14.5, marginBottom: 16 }}>{application.clinicianResumeSummary}</p>
              ) : (
                <p className="small muted" style={{ marginBottom: 16 }}>
                  No CV summary on file.
                </p>
              )}

              {!application.clinicianHasResume ? (
                <p className="small muted" style={{ marginBottom: 16 }}>No resume on file.</p>
              ) : null}

              <div className="grid grid-2">
                <ul className="side-list">
                  <li>
                    <span className="k">Email</span>
                    <span className="v">
                      <a href={`mailto:${application.clinicianEmail}`}>{application.clinicianEmail}</a>
                    </span>
                  </li>
                  <li>
                    <span className="k">Mobile</span>
                    <span className="v">{application.clinicianPhoneMobile ?? '—'}</span>
                  </li>
                  <li>
                    <span className="k">Based in</span>
                    <span className="v">
                      {application.clinicianCity ? `${application.clinicianCity}, ` : ''}
                      {application.clinicianState ?? '—'}
                    </span>
                  </li>
                </ul>
                <ul className="side-list">
                  <li>
                    <span className="k">NPI</span>
                    <span className="v num">{application.clinicianNpiNumber ?? '—'}</span>
                  </li>
                  {application.clinicianNpiNumber ? (
                    <li>
                      <span className="k">Registry check</span>
                      <span className="v" data-testid="npi-status">
                        {NPI_STATUS_LABEL[application.clinicianNpiStatus]}
                      </span>
                    </li>
                  ) : null}
                  <li>
                    <span className="k">Available from</span>
                    <span className="v">{formatDate(application.clinicianAvailableFrom, '—')}</span>
                  </li>
                </ul>
              </div>

              <div style={{ marginTop: 16 }}>
                <span className="field-label">State licenses</span>
                <div className="row row-wrap" style={{ gap: 5, marginTop: 7 }}>
                  {application.clinicianLicensedStateAbbrs.length === 0 ? (
                    <span className="small muted">None listed.</span>
                  ) : (
                    application.clinicianLicensedStateAbbrs.map((abbr) => (
                      <Chip key={abbr} tone={abbr === application.jobStateAbbr ? 'green' : 'neutral'}>
                        {abbr}
                      </Chip>
                    ))
                  )}
                </div>
              </div>
            </div>
          </section>

          {/* Scheduling and offers sit in the main column, below the profile and
              above the message box: they are what a recruiter does *after* reading
              someone, and a withdrawn applicant is not somebody to schedule. */}
          {!application.isWithdrawn ? (
            <>
              <InterviewsPanel applicationId={applicationId} onChanged={reloadApplication} />
              <OffersPanel applicationId={applicationId} onChanged={reloadApplication} />
            </>
          ) : null}

          {application.clinicianPartyId && !messageSent ? (
            <section className="card">
              <div className="card-head">
                <h2>Message this applicant</h2>
              </div>
              <form className="card-body" onSubmit={sendMessage}>
                <TextArea
                  value={messageDraft}
                  onChange={(e) => setMessageDraft(e.target.value)}
                  rows={4}
                  maxLength={10000}
                  placeholder="Ask about availability, licensure or references…"
                />
                <div className="form-actions">
                  <button type="submit" className="btn btn-primary" disabled={busy || !messageDraft.trim()}>
                    <Icon name="send" size={14} /> Send message
                  </button>
                  <Link to="/facility/messages" className="btn btn-ghost">
                    Open inbox
                  </Link>
                </div>
              </form>
            </section>
          ) : null}
        </div>

        <aside className="stack" style={{ gap: 16 }}>
          <section className="card card-pad">
            <h2 style={{ fontSize: 14, marginBottom: 12 }}>Move this applicant</h2>

            {application.isWithdrawn ? (
              <Notice tone="warn">
                This applicant withdrew. Their stage is frozen — you cannot advance a withdrawn application.
              </Notice>
            ) : (
              <>
                <Select
                  value={application.status}
                  onChange={(e) => void save(e.target.value as ApplicationStatus, false)}
                  disabled={busy}
                  aria-label="Pipeline stage"
                >
                  {PIPELINE.map((stage) => (
                    <option key={stage} value={stage}>
                      {stage}
                    </option>
                  ))}
                </Select>
                {application.statusChangedTimestamp ? (
                  <p className="tiny faint" style={{ marginTop: 8 }}>
                    Last moved {formatRelative(application.statusChangedTimestamp)}
                  </p>
                ) : null}
              </>
            )}

            <button
              type="button"
              className="btn btn-outline btn-block"
              style={{ marginTop: 12 }}
              onClick={() => void toggleArchived()}
              disabled={busy}
            >
              <Icon name="archive" size={14} />
              {application.isArchived ? 'Bring back' : 'Archive'}
            </button>
            <p className="tiny faint" style={{ marginTop: 8 }}>
              Archiving keeps the stage they had reached, so you can still see how far they got.
            </p>
          </section>

          <section className="card card-pad">
            <h2 style={{ fontSize: 14, marginBottom: 8 }}>Private note</h2>
            <p className="tiny faint" style={{ marginBottom: 10 }}>
              Only your facility sees this. It is never shown to the applicant.
            </p>
            <TextArea
              value={note}
              onChange={(e) => {
                setNote(e.target.value)
                setNoteDirty(true)
              }}
              rows={5}
              maxLength={4000}
              placeholder="Screening notes, references chased, anything the next person needs to know."
            />
            <button
              type="button"
              className="btn btn-primary btn-block"
              style={{ marginTop: 10 }}
              onClick={() => void save(application.status, true)}
              disabled={busy || !noteDirty}
            >
              {busy ? 'Saving…' : noteDirty ? 'Save note' : 'Saved'}
            </button>
          </section>

          <section className="card card-pad">
            <h2 style={{ fontSize: 14, marginBottom: 10 }}>The posting</h2>
            <p className="small strong">{application.jobTitle}</p>
            <ul className="side-list" style={{ marginTop: 10 }}>
              <li>
                <span className="k">Job ID</span>
                <span className="v num">{application.jobReferenceId}</span>
              </li>
              <li>
                <span className="k">Location</span>
                <span className="v">{application.jobState}</span>
              </li>
            </ul>
            <Link
              to={`/facility/applications?jobFilter=${application.jobId}`}
              className="btn btn-outline btn-sm btn-block"
              style={{ marginTop: 12 }}
            >
              All applicants for this job
            </Link>
          </section>
        </aside>
      </div>
    </div>
  )
}
