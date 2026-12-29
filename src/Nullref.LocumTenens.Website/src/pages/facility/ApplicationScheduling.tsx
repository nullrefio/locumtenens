import { useCallback, useEffect, useState } from 'react'
import { Icon } from '../../components/Icons'
import { INTERVIEW_MODE_LABEL, InterviewStatusBadge, OfferStatusBadge } from '../../components/StatusPills'
import { ConfirmDialog, Field, Notice, Select, SkeletonLines, TextArea, TextInput } from '../../components/ui'
import { useToken } from '../../auth/auth'
import {
  cancelInterview,
  completeInterview,
  createOffer,
  extendOffer,
  fetchApplicationInterviews,
  fetchApplicationOffers,
  markInterviewNoShow,
  proposeInterview,
  rescheduleInterview,
  rescindOffer,
} from '../../lib/api'
import { COMP_UNITS } from '../../lib/jobSearch'
import { formatDate, formatPay, formatRelative } from '../../lib/format'
import { INTERVIEW_MAX_SLOTS, INTERVIEW_MIN_SLOTS } from '../../lib/types'
import type { CompUnit, Interview, InterviewMode, Offer, OfferWrite, ProposeInterviewWrite } from '../../lib/types'

/**
 * Scheduling and offers, on the application detail page.
 *
 * They live here rather than on pages of their own because this is where the
 * decision is made: a recruiter reading an applicant decides to interview them,
 * and a separate "interviews" screen means finding the same person twice. The
 * facility's own list of upcoming interviews is a different question, answered on
 * the dashboard.
 *
 * Nothing here deletes. A cancelled round and a rescinded offer stay on the
 * record, because the application's timeline is made of exactly these rows — and
 * "we cancelled on them twice" is the part worth knowing a year later.
 */

/* ------------------------------------------------------------ time helpers */

/**
 * The API's date fields are NodaTime `LocalDateTime` and want a full
 * `yyyy-MM-ddTHH:mm:ss`. A `date` input gives a day and a `datetime-local` input
 * gives no seconds, so both are padded here rather than at four call sites.
 *
 * The value is sent as typed, with no zone conversion: a `LocalDateTime` has no
 * zone, and a recruiter proposing "Tuesday at 9" means nine o'clock where the
 * interview happens. The known consequence is that the API's "not in the past"
 * check is made against UTC, so a time within a few hours of now can be refused
 * in a western timezone. That is the API's rule, not something to work around by
 * shifting the number the recruiter typed.
 */
const atMidnight = (day: string) => (day ? `${day}T00:00:00` : '')
const withSeconds = (local: string) => (local ? `${local}:00` : '')

/** ISO with no zone marker is UTC — the same re-anchoring `format.ts` does. */
function parseLocal(iso: string | null | undefined): Date | null {
  if (!iso) return null
  const date = new Date(/(Z|[+-]\d{2}:\d{2})$/.test(iso) ? iso : `${iso}Z`)
  return Number.isNaN(date.getTime()) ? null : date
}

function formatWhen(iso: string | null | undefined, durationMinutes?: number | null): string {
  const date = parseLocal(iso)
  if (!date) return 'No time set'
  const day = date.toLocaleDateString('en-US', { weekday: 'short', month: 'short', day: 'numeric' })
  const time = date.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit' })
  return `${day} at ${time}${durationMinutes ? ` · ${durationMinutes} min` : ''}`
}

/* ---------------------------------------------------------------- interviews */

interface SlotDraft {
  start: string
  durationMinutes: number
}

const BLANK_SLOTS: SlotDraft[] = [
  { start: '', durationMinutes: 30 },
  { start: '', durationMinutes: 30 },
]

export function InterviewsPanel({ applicationId, onChanged }: { applicationId: string; onChanged?: () => void }) {
  const token = useToken()
  const [interviews, setInterviews] = useState<Interview[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  /** null = closed, '' = a new round, an id = re-proposing times for that round. */
  const [composing, setComposing] = useState<string | null>(null)
  const [mode, setMode] = useState<InterviewMode>('Video')
  const [location, setLocation] = useState('')
  const [meetingUrl, setMeetingUrl] = useState('')
  const [note, setNote] = useState('')
  const [slots, setSlots] = useState<SlotDraft[]>(BLANK_SLOTS)
  const [outcome, setOutcome] = useState<{ interview: Interview; action: 'cancel' | 'complete' | 'no-show' } | null>(
    null,
  )
  const [outcomeNote, setOutcomeNote] = useState('')

  const load = useCallback(async () => {
    if (!token) return
    const list = await fetchApplicationInterviews(token, applicationId)
    setInterviews(list.items)
  }, [token, applicationId])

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

  function resetComposer() {
    setComposing(null)
    setMode('Video')
    setLocation('')
    setMeetingUrl('')
    setNote('')
    setSlots(BLANK_SLOTS)
  }

  async function run(work: () => Promise<void>) {
    if (!token) return
    setBusy(true)
    setError(null)
    try {
      await work()
      await load()
      onChanged?.()
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  async function submitTimes(event: React.FormEvent) {
    event.preventDefault()
    if (!token || composing === null) return

    const payload: ProposeInterviewWrite = {
      mode,
      durationMinutes: null,
      location: location.trim() || null,
      meetingUrl: meetingUrl.trim() || null,
      facilityNote: note.trim() || null,
      slots: slots
        .filter((slot) => slot.start)
        .map((slot) => ({ proposedStart: withSeconds(slot.start), durationMinutes: slot.durationMinutes })),
    }

    await run(async () => {
      if (composing) await rescheduleInterview(token, composing, payload)
      else await proposeInterview(token, applicationId, payload)
      resetComposer()
    })
  }

  async function submitOutcome() {
    if (!token || !outcome) return
    const text = outcomeNote.trim() || null
    await run(async () => {
      if (outcome.action === 'cancel') await cancelInterview(token, outcome.interview.interviewId, text)
      else if (outcome.action === 'complete') await completeInterview(token, outcome.interview.interviewId, text)
      else await markInterviewNoShow(token, outcome.interview.interviewId, text)
      setOutcome(null)
      setOutcomeNote('')
    })
  }

  if (!interviews) {
    return (
      <section className="card card-pad">
        <SkeletonLines count={3} />
      </section>
    )
  }

  const openStatuses = new Set(['Proposed', 'Confirmed', 'Rescheduled'])

  return (
    <section className="card">
      <div className="card-head">
        <h2>Interviews</h2>
        {composing === null ? (
          <button type="button" className="btn btn-outline btn-sm" onClick={() => setComposing('')}>
            <Icon name="calendar" size={14} /> Propose times
          </button>
        ) : null}
      </div>

      <div className="card-body">
        {error ? <Notice tone="error">{error}</Notice> : null}

        {composing !== null ? (
          <form onSubmit={submitTimes} className="scheduling-form">
            <p className="small muted" style={{ marginBottom: 12 }}>
              {composing
                ? 'A fresh set of times. Whatever was confirmed is cleared and the clinician picks again.'
                : `Offer between ${INTERVIEW_MIN_SLOTS} and ${INTERVIEW_MAX_SLOTS} times. The clinician picks one and it becomes the interview.`}
            </p>
            <div className="form-grid">
              <Field label="How">
                <Select value={mode} onChange={(e) => setMode(e.target.value as InterviewMode)}>
                  {(['Phone', 'Video', 'OnSite'] as InterviewMode[]).map((value) => (
                    <option key={value} value={value}>
                      {INTERVIEW_MODE_LABEL[value]}
                    </option>
                  ))}
                </Select>
              </Field>
              <Field label={mode === 'OnSite' ? 'Where' : 'Dial-in or room'}>
                <TextInput
                  value={location}
                  onChange={(e) => setLocation(e.target.value)}
                  maxLength={250}
                  placeholder={mode === 'OnSite' ? 'Main entrance, ask for Sam' : 'Optional'}
                />
              </Field>
              <Field label="Meeting link" className="span-2">
                <TextInput
                  type="url"
                  value={meetingUrl}
                  onChange={(e) => setMeetingUrl(e.target.value)}
                  maxLength={500}
                  placeholder="https://…"
                />
              </Field>
            </div>

            <span className="field-label" style={{ marginTop: 14, display: 'block' }}>
              Times on offer
            </span>
            <ul className="slot-list">
              {slots.map((slot, index) => (
                <li key={index} className="slot-draft">
                  <TextInput
                    type="datetime-local"
                    value={slot.start}
                    aria-label={`Proposed time ${index + 1}`}
                    onChange={(e) =>
                      setSlots(slots.map((x, i) => (i === index ? { ...x, start: e.target.value } : x)))
                    }
                    required={index < INTERVIEW_MIN_SLOTS}
                  />
                  <Select
                    value={String(slot.durationMinutes)}
                    aria-label={`Length of time ${index + 1}`}
                    onChange={(e) =>
                      setSlots(
                        slots.map((x, i) => (i === index ? { ...x, durationMinutes: Number(e.target.value) } : x)),
                      )
                    }
                  >
                    {[15, 30, 45, 60, 90].map((minutes) => (
                      <option key={minutes} value={minutes}>
                        {minutes} min
                      </option>
                    ))}
                  </Select>
                  {slots.length > INTERVIEW_MIN_SLOTS ? (
                    <button
                      type="button"
                      className="btn btn-ghost btn-sm"
                      aria-label={`Remove time ${index + 1}`}
                      onClick={() => setSlots(slots.filter((_, i) => i !== index))}
                    >
                      <Icon name="x" size={14} />
                    </button>
                  ) : null}
                </li>
              ))}
            </ul>
            {slots.length < INTERVIEW_MAX_SLOTS ? (
              <button
                type="button"
                className="btn btn-ghost btn-sm"
                onClick={() => setSlots([...slots, { start: '', durationMinutes: 30 }])}
              >
                <Icon name="plus" size={14} /> Another time
              </button>
            ) : null}

            <div style={{ marginTop: 14 }}>
              <span className="field-label">Private note</span>
              <TextArea
                value={note}
                onChange={(e) => setNote(e.target.value)}
                rows={2}
                maxLength={4000}
                placeholder="Panel: Dr Okafor and the department head. Never shown to the clinician."
              />
            </div>

            <div className="form-actions">
              <button type="submit" className="btn btn-primary" disabled={busy}>
                {busy ? 'Sending…' : composing ? 'Re-propose times' : 'Send the invitation'}
              </button>
              <button type="button" className="btn btn-ghost" onClick={resetComposer} disabled={busy}>
                Cancel
              </button>
            </div>
          </form>
        ) : null}

        {interviews.length === 0 && composing === null ? (
          <p className="small muted">
            No rounds yet. Proposing times moves this application to Interviewing.
          </p>
        ) : (
          interviews.map((interview) => (
            <div key={interview.interviewId} className="round">
              <div className="row" style={{ justifyContent: 'space-between', alignItems: 'flex-start', gap: 12 }}>
                <div>
                  <span className="strong">Round {interview.round}</span>{' '}
                  <span className="tiny faint">
                    {INTERVIEW_MODE_LABEL[interview.mode]} · proposed {formatRelative(interview.createdTimestamp)}
                  </span>
                  <div className="small" style={{ marginTop: 4 }}>
                    {interview.status === 'Confirmed'
                      ? formatWhen(interview.scheduledStart, interview.durationMinutes)
                      : `${interview.slots.length} times offered`}
                    {interview.location ? ` · ${interview.location}` : ''}
                  </div>
                </div>
                <InterviewStatusBadge status={interview.status} />
              </div>

              {interview.status !== 'Confirmed' && interview.slots.length > 0 ? (
                <ul className="slot-list muted" style={{ marginTop: 8 }}>
                  {interview.slots.map((slot) => (
                    <li key={slot.interviewSlotId} className="tiny faint">
                      {formatWhen(slot.proposedStart, slot.durationMinutes)}
                      {slot.isSelected ? ' · chosen' : ''}
                    </li>
                  ))}
                </ul>
              ) : null}

              {interview.clinicianNote ? (
                <p className="small" style={{ marginTop: 8 }}>
                  They said: “{interview.clinicianNote}”
                </p>
              ) : null}
              {interview.facilityNote ? (
                <p className="tiny faint" style={{ marginTop: 6 }}>
                  Your note: {interview.facilityNote}
                </p>
              ) : null}

              {/* The outcome form is inline rather than in a dialog: the note is the
                  point of recording an outcome, and a note the recruiter cannot see
                  while they confirm is a note they will not write. */}
              {outcome?.interview.interviewId === interview.interviewId ? (
                <div className="outcome-note">
                  <span className="field-label">
                    {outcome.action === 'cancel'
                      ? 'Why is it cancelled?'
                      : outcome.action === 'complete'
                        ? 'How did it go?'
                        : 'What happened?'}{' '}
                    (optional, never shown to the clinician)
                  </span>
                  <TextArea
                    value={outcomeNote}
                    onChange={(e) => setOutcomeNote(e.target.value)}
                    rows={2}
                    maxLength={4000}
                  />
                  <div className="form-actions">
                    <button
                      type="button"
                      className={`btn btn-sm ${outcome.action === 'complete' ? 'btn-primary' : 'btn-danger'}`}
                      disabled={busy}
                      onClick={() => void submitOutcome()}
                    >
                      {busy
                        ? 'Saving…'
                        : outcome.action === 'cancel'
                          ? 'Cancel the interview'
                          : outcome.action === 'complete'
                            ? 'Mark completed'
                            : 'Record the no-show'}
                    </button>
                    <button
                      type="button"
                      className="btn btn-ghost btn-sm"
                      disabled={busy}
                      onClick={() => {
                        setOutcome(null)
                        setOutcomeNote('')
                      }}
                    >
                      Never mind
                    </button>
                  </div>
                </div>
              ) : null}

              {openStatuses.has(interview.status) && outcome?.interview.interviewId !== interview.interviewId ? (
                <div className="row row-wrap" style={{ gap: 6, marginTop: 10 }}>
                  <button
                    type="button"
                    className="btn btn-ghost btn-sm"
                    disabled={busy}
                    onClick={() => setComposing(interview.interviewId)}
                  >
                    Reschedule
                  </button>
                  {interview.status === 'Confirmed' ? (
                    <>
                      <button
                        type="button"
                        className="btn btn-ghost btn-sm"
                        disabled={busy}
                        onClick={() => setOutcome({ interview, action: 'complete' })}
                      >
                        Mark completed
                      </button>
                      <button
                        type="button"
                        className="btn btn-ghost btn-sm"
                        disabled={busy}
                        onClick={() => setOutcome({ interview, action: 'no-show' })}
                      >
                        No show
                      </button>
                    </>
                  ) : null}
                  <button
                    type="button"
                    className="btn btn-ghost btn-sm"
                    disabled={busy}
                    onClick={() => setOutcome({ interview, action: 'cancel' })}
                  >
                    Cancel
                  </button>
                </div>
              ) : null}
            </div>
          ))
        )}
      </div>

    </section>
  )
}

/* -------------------------------------------------------------------- offers */

const BLANK_OFFER = {
  compValue: '',
  compUnit: 'Week' as CompUnit,
  startDate: '',
  durationWeeks: '',
  hoursPerWeek: '',
  expiresOn: '',
  terms: '',
}

export function OffersPanel({ applicationId, onChanged }: { applicationId: string; onChanged?: () => void }) {
  const token = useToken()
  const [offers, setOffers] = useState<Offer[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [drafting, setDrafting] = useState(false)
  const [form, setForm] = useState(BLANK_OFFER)
  const [pending, setPending] = useState<{ offer: Offer; action: 'extend' | 'rescind' } | null>(null)

  const load = useCallback(async () => {
    if (!token) return
    const list = await fetchApplicationOffers(token, applicationId)
    setOffers(list.items)
  }, [token, applicationId])

  useEffect(() => {
    let cancelled = false
    load().catch((err: Error) => {
      if (cancelled) return
      setError(err.message)
      setOffers((current) => current ?? [])
    })
    return () => {
      cancelled = true
    }
  }, [load])

  async function run(work: () => Promise<void>) {
    if (!token) return
    setBusy(true)
    setError(null)
    try {
      await work()
      await load()
      onChanged?.()
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  async function submitDraft(event: React.FormEvent) {
    event.preventDefault()
    if (!token) return

    const payload: OfferWrite = {
      compValue: Number(form.compValue),
      compUnit: form.compUnit,
      startDate: atMidnight(form.startDate),
      durationWeeks: form.durationWeeks === '' ? null : Number(form.durationWeeks),
      hoursPerWeek: form.hoursPerWeek.trim() || null,
      expiresOn: form.expiresOn ? atMidnight(form.expiresOn) : null,
      terms: form.terms.trim() || null,
    }

    await run(async () => {
      await createOffer(token, applicationId, payload)
      setForm(BLANK_OFFER)
      setDrafting(false)
    })
  }

  if (!offers) {
    return (
      <section className="card card-pad">
        <SkeletonLines count={3} />
      </section>
    )
  }

  return (
    <section className="card">
      <div className="card-head">
        <h2>Offers</h2>
        {!drafting ? (
          <button type="button" className="btn btn-outline btn-sm" onClick={() => setDrafting(true)}>
            <Icon name="plus" size={14} /> Draft an offer
          </button>
        ) : null}
      </div>

      <div className="card-body">
        {error ? <Notice tone="error">{error}</Notice> : null}

        {drafting ? (
          <form onSubmit={submitDraft} className="scheduling-form">
            <p className="small muted" style={{ marginBottom: 12 }}>
              A draft is yours alone. Nothing reaches the clinician until you extend it.
            </p>
            <div className="form-grid">
              <Field label="Rate">
                <TextInput
                  type="number"
                  min={0}
                  step="0.01"
                  value={form.compValue}
                  onChange={(e) => setForm({ ...form, compValue: e.target.value })}
                  required
                />
              </Field>
              <Field label="Quoted per">
                <Select
                  value={form.compUnit}
                  onChange={(e) => setForm({ ...form, compUnit: e.target.value as CompUnit })}
                >
                  {COMP_UNITS.map((option) => (
                    <option key={option.value} value={option.value}>
                      {option.label}
                    </option>
                  ))}
                </Select>
              </Field>
              <Field label="Starts">
                <TextInput
                  type="date"
                  value={form.startDate}
                  onChange={(e) => setForm({ ...form, startDate: e.target.value })}
                  required
                />
              </Field>
              <Field label="Expires" hint="Must be before the start date. Leave blank for an open offer.">
                <TextInput
                  type="date"
                  value={form.expiresOn}
                  onChange={(e) => setForm({ ...form, expiresOn: e.target.value })}
                />
              </Field>
              <Field label="Length in weeks">
                <TextInput
                  type="number"
                  min={1}
                  max={260}
                  value={form.durationWeeks}
                  onChange={(e) => setForm({ ...form, durationWeeks: e.target.value })}
                />
              </Field>
              <Field label="Hours per week">
                <TextInput
                  value={form.hoursPerWeek}
                  onChange={(e) => setForm({ ...form, hoursPerWeek: e.target.value })}
                  maxLength={60}
                  placeholder="36–40"
                />
              </Field>
              <Field label="Terms" className="span-2" hint="What the clinician reads before they answer.">
                <TextArea
                  value={form.terms}
                  onChange={(e) => setForm({ ...form, terms: e.target.value })}
                  rows={4}
                  maxLength={4000}
                  placeholder="Travel and lodging arranged. Malpractice with tail. Credentialing starts on acceptance."
                />
              </Field>
            </div>
            <div className="form-actions">
              <button type="submit" className="btn btn-primary" disabled={busy}>
                {busy ? 'Saving…' : 'Save draft'}
              </button>
              <button
                type="button"
                className="btn btn-ghost"
                onClick={() => {
                  setDrafting(false)
                  setForm(BLANK_OFFER)
                }}
                disabled={busy}
              >
                Cancel
              </button>
            </div>
          </form>
        ) : null}

        {offers.length === 0 && !drafting ? (
          <p className="small muted">No offers on this application yet.</p>
        ) : (
          offers.map((offer) => (
            <div key={offer.offerId} className="round">
              <div className="row" style={{ justifyContent: 'space-between', alignItems: 'flex-start', gap: 12 }}>
                <div>
                  <span className="strong num">{formatPay(offer.compValue, offer.compUnit)}</span>
                  <div className="small" style={{ marginTop: 4 }}>
                    Starts {formatDate(offer.startDate, 'Flexible')}
                    {offer.durationWeeks ? ` · ${offer.durationWeeks} weeks` : ''}
                    {offer.hoursPerWeek ? ` · ${offer.hoursPerWeek} hrs/wk` : ''}
                  </div>
                  <div className="tiny faint" style={{ marginTop: 4 }}>
                    {offer.expiresOn ? `Expires ${formatDate(offer.expiresOn, '')}` : 'No expiry'}
                    {offer.extendedTimestamp ? ` · extended ${formatRelative(offer.extendedTimestamp)}` : ''}
                    {offer.respondedTimestamp ? ` · answered ${formatRelative(offer.respondedTimestamp)}` : ''}
                  </div>
                </div>
                <OfferStatusBadge status={offer.status} />
              </div>

              {offer.terms ? (
                <p className="small" style={{ marginTop: 8, whiteSpace: 'pre-wrap' }}>
                  {offer.terms}
                </p>
              ) : null}
              {offer.clinicianResponseNote ? (
                <p className="small" style={{ marginTop: 8 }}>
                  They said: “{offer.clinicianResponseNote}”
                </p>
              ) : null}

              {/* An offer the API has already aged out reads Expired even though it
                  is still stored as Extended, so the buttons follow `status`, which
                  is the one that is true today. */}
              <div className="row row-wrap" style={{ gap: 6, marginTop: 10 }}>
                {offer.status === 'Draft' ? (
                  <button
                    type="button"
                    className="btn btn-go btn-sm"
                    disabled={busy}
                    onClick={() => setPending({ offer, action: 'extend' })}
                  >
                    <Icon name="send" size={13} /> Extend to the clinician
                  </button>
                ) : null}
                {offer.status === 'Extended' ? (
                  <button
                    type="button"
                    className="btn btn-ghost btn-sm"
                    disabled={busy}
                    onClick={() => setPending({ offer, action: 'rescind' })}
                  >
                    Rescind
                  </button>
                ) : null}
              </div>
            </div>
          ))
        )}
      </div>

      <ConfirmDialog
        open={pending !== null}
        title={pending?.action === 'extend' ? 'Extend this offer?' : 'Rescind this offer?'}
        text={
          pending?.action === 'extend'
            ? 'The clinician sees it immediately and the application moves to Offer. You can still rescind it while it is unanswered.'
            : 'The offer is pulled. It stays on the record as rescinded, and the clinician can no longer accept it.'
        }
        confirmLabel={pending?.action === 'extend' ? 'Extend it' : 'Rescind it'}
        tone={pending?.action === 'extend' ? 'primary' : 'danger'}
        busy={busy}
        onConfirm={() =>
          void run(async () => {
            if (!pending) return
            if (pending.action === 'extend') await extendOffer(token!, pending.offer.offerId)
            else await rescindOffer(token!, pending.offer.offerId)
            setPending(null)
          })
        }
        onCancel={() => setPending(null)}
      />
    </section>
  )
}
