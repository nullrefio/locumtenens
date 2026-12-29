import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { JobStatusBadge, jobStatusLabel } from '../../components/StatusPills'
import { JobRateCheck } from '../../components/PayParts'
import { Checkbox, Field, Notice, Select, SkeletonLines, TextArea, TextInput } from '../../components/ui'
import { useToken } from '../../auth/auth'
import { useLookups } from '../../lib/lookups'
import { createJob, createJobFromTemplate, fetchJobTemplate, fetchMyJob, updateJob } from '../../lib/api'
import type { JobWrite } from '../../lib/api'
import { toInputDate } from '../../lib/format'
import { COMP_UNITS } from '../../lib/jobSearch'
import type { CompUnit, CreateJobFromTemplateWrite, JobStatus } from '../../lib/types'

const BLANK: JobWrite = {
  title: '',
  summary: null,
  disciplineId: '',
  specialtyId: '',
  jobTypeId: '',
  stateId: '',
  city: null,
  zip: null,
  setting: null,
  startDate: '',
  endDate: null,
  durationWeeks: 0,
  hoursPerWeek: null,
  shift: null,
  call: null,
  compUnit: 'Hour',
  compValue: 0,
  compValueMax: null,
  isTelehealth: false,
  isBoardCertificationRequired: true,
  requirements: [],
  description: [],
  highlights: [],
  openPositions: 1,
  publishImmediately: false,
  isFeatured: false,
  isHot: false,
}

/**
 * The post-a-job form: create, edit, and create-from-template.
 *
 * Two things it deliberately does not ask for. The owning facility — that comes
 * from the caller's token, never from the form, so a facility cannot post on
 * another's behalf even by editing the request. And the job reference id — that is
 * generated server-side, because a public job number a facility could choose is a
 * public job number two facilities will eventually choose the same value for.
 *
 * It does not ask for coordinates either, and could not: the API derives them
 * from the ZIP, falling back to the city and the state. That is why the ZIP field
 * is worth filling in even though nothing displays it — it is what puts the
 * posting inside a clinician's "within 50 miles" search.
 *
 * **A new posting is a draft unless the recruiter says otherwise.** The two
 * buttons are the whole difference: "Save as draft" leaves it invisible and
 * finishable, "Publish now" puts it in front of clinicians. On an edit there is
 * one button, because moving a live posting between statuses belongs on the
 * postings list with the rest of the lifecycle, not hidden inside a save.
 *
 * `?template=` prefills everything from a template and posts through the
 * template's own route, so the template's use count stays honest. Nothing links
 * the posting back to the template afterwards.
 *
 * The list fields (requirements, highlights, description) are edited as one line
 * per entry rather than through a repeater widget. It is faster to type, it pastes
 * cleanly out of a Word document, and it is what a recruiter already has in their
 * clipboard.
 */
export function FacilityJobEditPage() {
  const { jobId } = useParams()
  const [searchParams] = useSearchParams()
  const token = useToken()
  const navigate = useNavigate()
  const { disciplines, specialties, states, jobTypes, jobCountForSpecialty } = useLookups()

  const isEdit = Boolean(jobId)
  const templateId = isEdit ? null : searchParams.get('template')

  const [form, setForm] = useState<JobWrite>(BLANK)
  const [status, setStatus] = useState<JobStatus | null>(null)
  const [templateName, setTemplateName] = useState<string | null>(null)
  const [requirementsText, setRequirementsText] = useState('')
  const [highlightsText, setHighlightsText] = useState('')
  const [descriptionText, setDescriptionText] = useState('')
  const [loading, setLoading] = useState(isEdit || Boolean(templateId))
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!token || !jobId) return
    let cancelled = false

    // The facility's own read, not the public one: a draft that has never been
    // published 404s there, and that is exactly the posting being edited.
    fetchMyJob(token, jobId)
      .then((job) => {
        if (cancelled) return
        setStatus(job.status)
        setForm({
          title: job.title,
          summary: job.summary ?? null,
          disciplineId: job.disciplineId,
          specialtyId: job.specialtyId,
          jobTypeId: job.jobTypeId,
          stateId: job.stateId,
          city: job.city ?? null,
          zip: job.zip ?? null,
          setting: job.setting ?? null,
          startDate: toInputDate(job.startDate),
          endDate: toInputDate(job.endDate) || null,
          durationWeeks: job.durationWeeks,
          hoursPerWeek: job.hoursPerWeek ?? null,
          shift: job.shift ?? null,
          call: job.call ?? null,
          compUnit: job.compUnit,
          compValue: job.compValue,
          compValueMax: job.compValueMax ?? null,
          isTelehealth: job.isTelehealth,
          isBoardCertificationRequired: job.isBoardCertificationRequired,
          requirements: job.requirements,
          description: job.description,
          highlights: job.highlights,
          openPositions: job.openPositions,
          publishImmediately: false,
          isFeatured: job.featured,
          isHot: job.hot,
        })
        setRequirementsText(job.requirements.join('\n'))
        setHighlightsText(job.highlights.join('\n'))
        setDescriptionText(job.description.join('\n\n'))
        setLoading(false)
      })
      .catch((err: Error) => {
        if (cancelled) return
        setError(err.message)
        setLoading(false)
      })

    return () => {
      cancelled = true
    }
  }, [token, jobId])

  useEffect(() => {
    if (!token || !templateId) return
    let cancelled = false

    fetchJobTemplate(token, templateId)
      .then((template) => {
        if (cancelled) return
        setTemplateName(template.name)
        setForm((current) => ({
          ...current,
          title: template.title,
          summary: template.summary ?? null,
          disciplineId: template.disciplineId,
          specialtyId: template.specialtyId,
          jobTypeId: template.jobTypeId,
          stateId: template.stateId ?? '',
          city: template.city ?? null,
          zip: template.zip ?? null,
          setting: template.setting ?? null,
          durationWeeks: template.durationWeeks ?? 0,
          hoursPerWeek: template.hoursPerWeek ?? null,
          shift: template.shift ?? null,
          call: template.call ?? null,
          compUnit: template.compUnit,
          compValue: template.compValue ?? 0,
          compValueMax: template.compValueMax ?? null,
          isTelehealth: template.isTelehealth,
          isBoardCertificationRequired: template.isBoardCertificationRequired,
          requirements: template.requirements,
          description: template.description,
          highlights: template.highlights,
        }))
        setRequirementsText(template.requirements.join('\n'))
        setHighlightsText(template.highlights.join('\n'))
        setDescriptionText(template.description.join('\n\n'))
        setLoading(false)
      })
      .catch((err: Error) => {
        if (cancelled) return
        setError(err.message)
        setLoading(false)
      })

    return () => {
      cancelled = true
    }
  }, [token, templateId])

  function set<K extends keyof JobWrite>(key: K, value: JobWrite[K]) {
    setForm((current) => ({ ...current, [key]: value }))
  }

  const specialtyOptions = useMemo(
    () =>
      [...specialties].sort((a, b) => {
        const diff = jobCountForSpecialty(b.id) - jobCountForSpecialty(a.id)
        return diff !== 0 ? diff : a.name.localeCompare(b.name)
      }),
    [specialties, jobCountForSpecialty],
  )

  /**
   * Which button was pressed, in a ref rather than state.
   *
   * Both buttons are real submit buttons so the browser still enforces every
   * `required` field — a "Publish now" that posts an empty title because it was a
   * plain button is the kind of thing that only shows up on the API's 422. The
   * click handler runs before the submit event, and a ref is read back
   * immediately, which a `useState` setter in the same tick is not.
   */
  const publishIntent = useRef(false)

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    if (!token) return
    const publish = isEdit ? false : publishIntent.current

    setBusy(true)
    setError(null)

    const payload: JobWrite = {
      ...form,
      summary: form.summary || null,
      city: form.city || null,
      zip: form.zip || null,
      setting: form.setting || null,
      endDate: form.endDate || null,
      hoursPerWeek: form.hoursPerWeek || null,
      shift: form.shift || null,
      call: form.call || null,
      compValueMax: form.compValueMax ? Number(form.compValueMax) : null,
      compValue: Number(form.compValue),
      durationWeeks: Number(form.durationWeeks),
      openPositions: Math.max(1, Number(form.openPositions)),
      publishImmediately: publish,
      requirements: splitLines(requirementsText),
      highlights: splitLines(highlightsText),
      description: splitParagraphs(descriptionText),
    }

    try {
      if (isEdit && jobId) {
        await updateJob(token, jobId, payload)
      } else if (templateId) {
        // Every field goes over as an override. The template's defaults are already
        // in the form, so sending them back is the same posting either way — and it
        // means a field the recruiter cleared stays cleared rather than being
        // refilled from the template.
        const fromTemplate: CreateJobFromTemplateWrite = {
          title: payload.title,
          summary: payload.summary,
          stateId: payload.stateId || null,
          city: payload.city,
          zip: payload.zip,
          startDate: payload.startDate,
          endDate: payload.endDate,
          setting: payload.setting,
          durationWeeks: payload.durationWeeks,
          hoursPerWeek: payload.hoursPerWeek,
          shift: payload.shift,
          call: payload.call,
          compUnit: payload.compUnit as CreateJobFromTemplateWrite['compUnit'],
          compValue: payload.compValue,
          compValueMax: payload.compValueMax,
          isTelehealth: payload.isTelehealth,
          isBoardCertificationRequired: payload.isBoardCertificationRequired,
          openPositions: payload.openPositions,
          isFeatured: payload.isFeatured,
          isHot: payload.isHot,
          publishImmediately: publish,
        }
        await createJobFromTemplate(token, templateId, fromTemplate)
      } else {
        await createJob(token, payload)
      }
      navigate('/facility/jobs', { replace: true })
    } catch (err) {
      setError((err as Error).message)
      setBusy(false)
    }
  }

  if (loading) {
    return (
      <div className="container dash">
        <div className="card card-pad">
          <SkeletonLines count={6} />
        </div>
      </div>
    )
  }

  const jobStates = states.filter((x) => x.isJobLocation)

  return (
    <div className="container dash">
      <div className="row" style={{ marginBottom: 16 }}>
        <Link to="/facility/jobs" className="btn btn-ghost btn-sm">
          <Icon name="chevronLeft" size={14} /> Back to postings
        </Link>
      </div>

      <form onSubmit={(event) => void submit(event)} className="stack" style={{ gap: 16 }}>
        <div className="section-head">
          <div>
            <h1 style={{ fontSize: 22 }}>{isEdit ? 'Edit posting' : 'Post a job'}</h1>
            <p>
              Everything here appears on the posting. Pay and dates are what a clinician filters on, so they are worth
              getting right.
              {templateName ? ` Started from the “${templateName}” template — change anything you like.` : ''}
            </p>
          </div>
          {status ? <JobStatusBadge status={status} /> : null}
        </div>

        {error ? <Notice tone="error">{error}</Notice> : null}

        {status && status !== 'Draft' ? (
          <Notice tone="info">
            This posting is {jobStatusLabel(status).toLowerCase()}. Saving changes it in place — to pause, fill or close
            it, use the buttons on <Link to="/facility/jobs">your postings</Link>.
          </Notice>
        ) : null}

        <section className="card">
          <div className="card-head">
            <h2>The role</h2>
          </div>
          <div className="card-body">
            <div className="form-grid">
              <Field label="Job title" className="span-2">
                <TextInput
                  value={form.title}
                  onChange={(e) => set('title', e.target.value)}
                  required
                  maxLength={300}
                  placeholder="Hospitalist Physician — Locum Tenens in Little Rock, AR | start ASAP"
                />
              </Field>

              <Field label="Specialty">
                <Select value={form.specialtyId} onChange={(e) => set('specialtyId', e.target.value)} required>
                  <option value="">Select…</option>
                  {specialtyOptions.map((specialty) => (
                    <option key={specialty.id} value={specialty.id}>
                      {specialty.name}
                    </option>
                  ))}
                </Select>
              </Field>

              <Field label="Credential required" hint="A specialty and a credential are separate filters here.">
                <Select value={form.disciplineId} onChange={(e) => set('disciplineId', e.target.value)} required>
                  <option value="">Select…</option>
                  {disciplines.map((discipline) => (
                    <option key={discipline.id} value={discipline.id}>
                      {discipline.longName}
                    </option>
                  ))}
                </Select>
              </Field>

              <Field label="Duration type">
                <Select value={form.jobTypeId} onChange={(e) => set('jobTypeId', e.target.value)} required>
                  <option value="">Select…</option>
                  {jobTypes.map((jobType) => (
                    <option key={jobType.id} value={jobType.id}>
                      {jobType.name}
                    </option>
                  ))}
                </Select>
              </Field>

              <Field label="Setting">
                <TextInput
                  value={form.setting ?? ''}
                  onChange={(e) => set('setting', e.target.value)}
                  maxLength={250}
                  placeholder="Level II Trauma Center"
                />
              </Field>

              <Field label="State">
                <Select value={form.stateId} onChange={(e) => set('stateId', e.target.value)} required>
                  <option value="">Select…</option>
                  {jobStates.map((state) => (
                    <option key={state.id} value={state.id}>
                      {state.name}
                    </option>
                  ))}
                </Select>
              </Field>

              <Field label="City">
                <TextInput value={form.city ?? ''} onChange={(e) => set('city', e.target.value)} maxLength={100} />
              </Field>

              <Field
                label="ZIP code"
                hint="How clinicians find this within a radius of where they are. Without it we fall back to the city."
              >
                <TextInput
                  value={form.zip ?? ''}
                  onChange={(e) => set('zip', e.target.value)}
                  maxLength={20}
                  inputMode="numeric"
                  placeholder="72201"
                />
              </Field>

              <Field label="Open positions" hint="More than one, and the posting stays open until they are all filled.">
                <TextInput
                  type="number"
                  min={1}
                  max={500}
                  value={form.openPositions}
                  onChange={(e) => set('openPositions', Number(e.target.value))}
                />
              </Field>

              <Field label="Summary" className="span-2" hint="One line, shown on the result card.">
                <TextInput
                  value={form.summary ?? ''}
                  onChange={(e) => set('summary', e.target.value)}
                  maxLength={400}
                />
              </Field>
            </div>
          </div>
        </section>

        <section className="card">
          <div className="card-head">
            <h2>Dates and schedule</h2>
          </div>
          <div className="card-body">
            <div className="form-grid">
              <Field label="Start date">
                <TextInput
                  type="date"
                  value={form.startDate}
                  onChange={(e) => set('startDate', e.target.value)}
                  required
                />
              </Field>
              <Field label="End date" hint="Leave blank for an open-ended or permanent role.">
                <TextInput type="date" value={form.endDate ?? ''} onChange={(e) => set('endDate', e.target.value)} />
              </Field>
              <Field label="Length in weeks" hint="Zero for a permanent role.">
                <TextInput
                  type="number"
                  min={0}
                  max={260}
                  value={form.durationWeeks}
                  onChange={(e) => set('durationWeeks', Number(e.target.value))}
                />
              </Field>
              <Field label="Hours per week">
                <TextInput
                  value={form.hoursPerWeek ?? ''}
                  onChange={(e) => set('hoursPerWeek', e.target.value)}
                  maxLength={60}
                  placeholder="36–40"
                />
              </Field>
              <Field label="Shift">
                <TextInput
                  value={form.shift ?? ''}
                  onChange={(e) => set('shift', e.target.value)}
                  maxLength={200}
                  placeholder="7 on / 7 off"
                />
              </Field>
              <Field label="Call">
                <TextInput
                  value={form.call ?? ''}
                  onChange={(e) => set('call', e.target.value)}
                  maxLength={100}
                  placeholder="1:4 call rotation"
                />
              </Field>
            </div>
          </div>
        </section>

        <section className="card">
          <div className="card-head">
            <h2>Compensation</h2>
          </div>
          <div className="card-body">
            <div className="form-grid">
              <Field label="Quoted per" hint="Clinicians filter on pay within a unit, so this is not cosmetic.">
                <Select value={form.compUnit} onChange={(e) => set('compUnit', e.target.value as CompUnit)}>
                  {COMP_UNITS.map((option) => (
                    <option key={option.value} value={option.value}>
                      {option.label}
                    </option>
                  ))}
                </Select>
              </Field>
              <div />
              <Field label="Rate">
                <TextInput
                  type="number"
                  min={0}
                  value={form.compValue}
                  onChange={(e) => set('compValue', Number(e.target.value))}
                  required
                />
              </Field>
              <Field label="Top of range" hint="Optional. Leave blank to quote a single figure.">
                <TextInput
                  type="number"
                  min={0}
                  value={form.compValueMax ?? ''}
                  onChange={(e) => set('compValueMax', e.target.value === '' ? null : Number(e.target.value))}
                />
              </Field>
            </div>
            {/* Where this rate falls against comparable advertised pay. Pay vs pay, not a bill-rate check. */}
            <div style={{ marginTop: 14 }} aria-live="polite">
              <JobRateCheck
                token={token}
                specialtySlug={specialties.find((x) => x.id === form.specialtyId)?.slug}
                stateSlug={states.find((x) => x.id === form.stateId)?.slug}
                disciplineSlug={disciplines.find((x) => x.id === form.disciplineId)?.slug}
                compUnit={form.compUnit}
                rate={Number(form.compValue) || 0}
                rateMax={form.compValueMax ? Number(form.compValueMax) : null}
              />
            </div>
          </div>
        </section>

        <section className="card">
          <div className="card-head">
            <h2>Details</h2>
          </div>
          <div className="card-body stack" style={{ gap: 16 }}>
            <Field label="At a glance" hint="One per line. These are the bullets at the top of the posting.">
              <TextArea
                value={highlightsText}
                onChange={(e) => setHighlightsText(e.target.value)}
                rows={5}
                placeholder={'Travel and lodging arranged and paid\nMalpractice with tail coverage included\nCredentialing handled end to end'}
              />
            </Field>

            <Field label="Requirements" hint="One per line.">
              <TextArea
                value={requirementsText}
                onChange={(e) => setRequirementsText(e.target.value)}
                rows={6}
                placeholder={'Board certified or board eligible\nActive state license, or IMLC eligibility\nCurrent DEA registration'}
              />
            </Field>

            <Field label="Full description" hint="Blank line between paragraphs.">
              <TextArea value={descriptionText} onChange={(e) => setDescriptionText(e.target.value)} rows={10} />
            </Field>

            <div className="row row-wrap" style={{ gap: 20 }}>
              <Checkbox
                label="Telehealth position"
                checked={form.isTelehealth}
                onChange={(next) => set('isTelehealth', next)}
              />
              <Checkbox
                label="Board certification required"
                checked={form.isBoardCertificationRequired}
                onChange={(next) => set('isBoardCertificationRequired', next)}
              />
              <Checkbox label="Mark as urgent" checked={form.isHot} onChange={(next) => set('isHot', next)} />
              <Checkbox label="Feature on the home page" checked={form.isFeatured} onChange={(next) => set('isFeatured', next)} />
            </div>

            {isEdit ? (
              <div className="form-actions">
                <button type="submit" className="btn btn-go btn-lg" disabled={busy}>
                  {busy ? 'Saving…' : 'Save changes'}
                </button>
                <Link to="/facility/jobs" className="btn btn-ghost">
                  Cancel
                </Link>
              </div>
            ) : (
              <>
                <div className="form-actions">
                  <button
                    type="submit"
                    className="btn btn-go btn-lg"
                    disabled={busy}
                    onClick={() => {
                      publishIntent.current = true
                    }}
                  >
                    {busy ? 'Working…' : 'Publish now'}
                  </button>
                  <button
                    type="submit"
                    className="btn btn-outline btn-lg"
                    disabled={busy}
                    onClick={() => {
                      publishIntent.current = false
                    }}
                  >
                    Save as draft
                  </button>
                  <Link to="/facility/jobs" className="btn btn-ghost">
                    Cancel
                  </Link>
                </div>
                <p className="tiny faint">
                  A draft is only visible to your facility. Nothing is indexed, nothing can be applied to, and you can
                  publish it from your postings list whenever it is ready.
                </p>
              </>
            )}
          </div>
        </section>
      </form>
    </div>
  )
}

function splitLines(text: string): string[] {
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean)
}

function splitParagraphs(text: string): string[] {
  return text
    .split(/\n\s*\n/)
    .map((paragraph) => paragraph.trim())
    .filter(Boolean)
}
