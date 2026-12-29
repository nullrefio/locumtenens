import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { INTERVIEW_MODE_LABEL, InterviewStatusBadge } from '../../components/StatusPills'
import { ConfirmDialog, EmptyState, Notice, SkeletonLines, TextArea } from '../../components/ui'
import { useToken } from '../../auth/auth'
import { declineInterview, fetchClinicianInterviews, selectInterviewSlot } from '../../lib/api'
import { formatRelative } from '../../lib/format'
import type { ClinicianInterview, InterviewSlot } from '../../lib/types'

/**
 * The clinician's interview invitations.
 *
 * A facility proposes between two and five times; this page is where one of them
 * becomes the time. The times are radio buttons rather than a dropdown because
 * there are never more than five and a closed dropdown hides the whole decision.
 *
 * Declining takes a note and sends it. A round that ends with "Declined" and no
 * reason leaves a recruiter guessing whether the clinician is out entirely or
 * just out that week, and the next thing they do depends on which.
 */

/** Both halves of the timestamp, in the reader's own zone — the API sends UTC with no marker. */
function formatSlot(slot: InterviewSlot): string {
  const start = new Date(/(Z|[+-]\d{2}:\d{2})$/.test(slot.proposedStart) ? slot.proposedStart : `${slot.proposedStart}Z`)
  if (Number.isNaN(start.getTime())) return 'Time unavailable'
  const day = start.toLocaleDateString('en-US', { weekday: 'short', month: 'short', day: 'numeric' })
  const time = start.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit' })
  return `${day} at ${time} · ${slot.durationMinutes} min`
}

export function ClinicianInterviewsPage() {
  const token = useToken()
  const [interviews, setInterviews] = useState<ClinicianInterview[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [chosen, setChosen] = useState<Record<string, string>>({})
  const [notes, setNotes] = useState<Record<string, string>>({})
  const [declining, setDeclining] = useState<ClinicianInterview | null>(null)

  const load = useCallback(async () => {
    if (!token) return
    const list = await fetchClinicianInterviews(token)
    setInterviews(list.items)
  }, [token])

  useEffect(() => {
    let cancelled = false
    load().catch((err: Error) => {
      if (cancelled) return
      setError(err.message)
      setInterviews((current) => current ?? [])
    })
    return () => {
      cancelled = true
    }
  }, [load])

  async function run(work: () => Promise<void>, success: string) {
    if (!token) return
    setBusy(true)
    setError(null)
    setMessage(null)
    try {
      await work()
      setMessage(success)
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  if (!interviews) {
    return (
      <div className="container dash">
        <div className="card card-pad">
          <SkeletonLines count={4} />
        </div>
      </div>
    )
  }

  const waiting = interviews.filter((x) => x.awaitingResponse)
  const rest = interviews.filter((x) => !x.awaitingResponse)

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Interviews</h1>
          <p>
            {waiting.length > 0
              ? `${waiting.length} ${waiting.length === 1 ? 'invitation is' : 'invitations are'} waiting on you.`
              : 'Nothing is waiting on you right now.'}
          </p>
        </div>
      </div>

      {error ? <Notice tone="error">{error}</Notice> : null}
      {message ? <Notice tone="success">{message}</Notice> : null}

      {interviews.length === 0 ? (
        <div className="card">
          <EmptyState
            icon="calendar"
            title="No interviews yet"
            action={
              <Link to="/clinician/applications" className="btn btn-primary">
                See your applications
              </Link>
            }
          >
            When a facility proposes times, they appear here and you pick one.
          </EmptyState>
        </div>
      ) : (
        <div className="stack" style={{ gap: 16, marginTop: 16 }}>
          {[...waiting, ...rest].map((interview) => (
            <section key={interview.interviewId} className="card">
              <div className="card-head">
                <div>
                  <h2 style={{ fontSize: 16 }}>{interview.jobTitle}</h2>
                  <p className="tiny faint" style={{ marginTop: 2 }}>
                    {interview.facility} · round {interview.round} · {INTERVIEW_MODE_LABEL[interview.mode]} · invited{' '}
                    {formatRelative(interview.createdTimestamp)}
                  </p>
                </div>
                <InterviewStatusBadge status={interview.status} />
              </div>

              <div className="card-body">
                {interview.status === 'Confirmed' && interview.scheduledStart ? (
                  <p className="small">
                    <strong>
                      {formatSlot({
                        interviewSlotId: interview.interviewId,
                        proposedStart: interview.scheduledStart,
                        durationMinutes: interview.durationMinutes ?? 30,
                        isSelected: true,
                      })}
                    </strong>
                    {interview.location ? ` · ${interview.location}` : ''}
                  </p>
                ) : null}

                {interview.meetingUrl && interview.status === 'Confirmed' ? (
                  <p className="small" style={{ marginTop: 8 }}>
                    <a href={interview.meetingUrl} target="_blank" rel="noreferrer">
                      Join the call <Icon name="externalLink" size={13} />
                    </a>
                  </p>
                ) : null}

                {interview.awaitingResponse ? (
                  <>
                    <span className="field-label">Pick a time</span>
                    <ul className="slot-list">
                      {interview.slots.map((slot) => (
                        <li key={slot.interviewSlotId}>
                          <label className="checkbox">
                            <input
                              type="radio"
                              name={`slot-${interview.interviewId}`}
                              value={slot.interviewSlotId}
                              checked={chosen[interview.interviewId] === slot.interviewSlotId}
                              onChange={() =>
                                setChosen({ ...chosen, [interview.interviewId]: slot.interviewSlotId })
                              }
                            />
                            <span>{formatSlot(slot)}</span>
                          </label>
                        </li>
                      ))}
                    </ul>

                    <div style={{ marginTop: 14 }}>
                      <span className="field-label">Anything they should know (optional)</span>
                      <TextArea
                        value={notes[interview.interviewId] ?? ''}
                        onChange={(e) => setNotes({ ...notes, [interview.interviewId]: e.target.value })}
                        rows={2}
                        maxLength={2000}
                        placeholder="I can move things around if none of these work."
                      />
                    </div>

                    <div className="form-actions">
                      <button
                        type="button"
                        className="btn btn-go"
                        disabled={busy || !chosen[interview.interviewId]}
                        onClick={() =>
                          void run(async () => {
                            await selectInterviewSlot(
                              token!,
                              interview.interviewId,
                              chosen[interview.interviewId],
                              notes[interview.interviewId]?.trim() || null,
                            )
                            await load()
                          }, 'Time confirmed. The facility has been told.')
                        }
                      >
                        <Icon name="check" size={14} /> Confirm this time
                      </button>
                      <button
                        type="button"
                        className="btn btn-ghost"
                        disabled={busy}
                        onClick={() => setDeclining(interview)}
                      >
                        Decline
                      </button>
                    </div>
                  </>
                ) : interview.slots.length > 0 ? (
                  <ul className="slot-list muted">
                    {interview.slots.map((slot) => (
                      <li key={slot.interviewSlotId}>
                        <span className="small">
                          {slot.isSelected ? <Icon name="check" size={13} /> : null} {formatSlot(slot)}
                        </span>
                      </li>
                    ))}
                  </ul>
                ) : null}

                {interview.clinicianNote ? (
                  <p className="tiny faint" style={{ marginTop: 12 }}>
                    You said: “{interview.clinicianNote}”
                  </p>
                ) : null}
              </div>
            </section>
          ))}
        </div>
      )}

      <ConfirmDialog
        open={declining !== null}
        title="Decline this interview?"
        text={
          declining
            ? `The facility is told you are not taking this round for ${declining.jobTitle}. Your application keeps the stage it had reached. Anything you typed in the note box is sent with it.`
            : ''
        }
        confirmLabel="Decline"
        busy={busy}
        onConfirm={() =>
          void run(async () => {
            await declineInterview(token!, declining!.interviewId, notes[declining!.interviewId]?.trim() || null)
            setDeclining(null)
            await load()
          }, 'Interview declined.')
        }
        onCancel={() => setDeclining(null)}
      />
    </div>
  )
}
