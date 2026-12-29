import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { Checkbox, Field, Notice, Select, SkeletonLines, TextArea, TextInput } from '../../components/ui'
import { useToken } from '../../auth/auth'
import { useLookups } from '../../lib/lookups'
import { createJobTemplate, fetchJobTemplate, updateJobTemplate } from '../../lib/api'
import { COMP_UNITS } from '../../lib/jobSearch'
import type { CompUnit, JobTemplateWrite } from '../../lib/types'

/**
 * The template editor.
 *
 * It is the posting form minus the things a reusable skeleton cannot hold. There
 * is no start date and no end date: a template with a fixed start date is wrong
 * the day after it is saved, and the posting form asks for both anyway. The
 * state, the city and the rate *are* here but optional — a department that always
 * hires into the same hospital should not retype it, and one that staffs three
 * sites should be able to leave it blank and answer per posting.
 *
 * The list fields are one line per entry, as on the posting form, and for the same
 * reason: it is what a recruiter already has in their clipboard.
 */

const BLANK: JobTemplateWrite = {
  name: '',
  title: '',
  summary: null,
  disciplineId: '',
  specialtyId: '',
  jobTypeId: '',
  stateId: null,
  city: null,
  zip: null,
  setting: null,
  durationWeeks: null,
  hoursPerWeek: null,
  shift: null,
  call: null,
  compUnit: 'Week',
  compValue: null,
  compValueMax: null,
  isTelehealth: false,
  isBoardCertificationRequired: true,
  requirements: [],
  description: [],
  highlights: [],
}

export function FacilityTemplateEditPage() {
  const { templateId } = useParams()
  const token = useToken()
  const navigate = useNavigate()
  const { disciplines, specialties, states, jobTypes, jobCountForSpecialty } = useLookups()

  const isEdit = Boolean(templateId)
  const [form, setForm] = useState<JobTemplateWrite>(BLANK)
  const [requirementsText, setRequirementsText] = useState('')
  const [highlightsText, setHighlightsText] = useState('')
  const [descriptionText, setDescriptionText] = useState('')
  const [loading, setLoading] = useState(isEdit)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!token || !templateId) return
    let cancelled = false

    fetchJobTemplate(token, templateId)
      .then((template) => {
        if (cancelled) return
        setForm({
          name: template.name,
          title: template.title,
          summary: template.summary,
          disciplineId: template.disciplineId,
          specialtyId: template.specialtyId,
          jobTypeId: template.jobTypeId,
          stateId: template.stateId,
          city: template.city,
          zip: template.zip,
          setting: template.setting,
          durationWeeks: template.durationWeeks,
          hoursPerWeek: template.hoursPerWeek,
          shift: template.shift,
          call: template.call,
          compUnit: template.compUnit,
          compValue: template.compValue,
          compValueMax: template.compValueMax,
          isTelehealth: template.isTelehealth,
          isBoardCertificationRequired: template.isBoardCertificationRequired,
          requirements: template.requirements,
          description: template.description,
          highlights: template.highlights,
        })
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

  function set<K extends keyof JobTemplateWrite>(key: K, value: JobTemplateWrite[K]) {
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

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    if (!token) return

    setBusy(true)
    setError(null)

    const payload: JobTemplateWrite = {
      ...form,
      summary: form.summary || null,
      city: form.city || null,
      zip: form.zip || null,
      setting: form.setting || null,
      stateId: form.stateId || null,
      hoursPerWeek: form.hoursPerWeek || null,
      shift: form.shift || null,
      call: form.call || null,
      durationWeeks: form.durationWeeks === null ? null : Number(form.durationWeeks),
      compValue: form.compValue === null ? null : Number(form.compValue),
      compValueMax: form.compValueMax === null ? null : Number(form.compValueMax),
      requirements: splitLines(requirementsText),
      highlights: splitLines(highlightsText),
      description: splitParagraphs(descriptionText),
    }

    try {
      if (isEdit && templateId) await updateJobTemplate(token, templateId, payload)
      else await createJobTemplate(token, payload)
      navigate('/facility/templates', { replace: true })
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
        <Link to="/facility/templates" className="btn btn-ghost btn-sm">
          <Icon name="chevronLeft" size={14} /> Back to templates
        </Link>
      </div>

      <form onSubmit={submit} className="stack" style={{ gap: 16 }}>
        <div className="section-head">
          <div>
            <h1 style={{ fontSize: 22 }}>{isEdit ? 'Edit template' : 'New template'}</h1>
            <p>
              Everything a posting made from this one starts with. Leave a field blank and the posting form asks for it
              instead.
            </p>
          </div>
        </div>

        {error ? <Notice tone="error">{error}</Notice> : null}

        <section className="card">
          <div className="card-head">
            <h2>The template</h2>
          </div>
          <div className="card-body">
            <div className="form-grid">
              <Field label="Template name" hint="What you will recognize it by in the list. Not shown to clinicians.">
                <TextInput
                  value={form.name}
                  onChange={(e) => set('name', e.target.value)}
                  required
                  maxLength={200}
                  placeholder="ED nights — Baxter County"
                />
              </Field>
              <Field label="Job title" hint="Shown on every posting made from this template.">
                <TextInput
                  value={form.title}
                  onChange={(e) => set('title', e.target.value)}
                  required
                  maxLength={300}
                  placeholder="Emergency Medicine Physician — Locum Tenens"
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

              <Field label="Credential required">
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

              <Field label="Summary" className="span-2" hint="One line, shown on the result card.">
                <TextInput value={form.summary ?? ''} onChange={(e) => set('summary', e.target.value)} maxLength={400} />
              </Field>
            </div>
          </div>
        </section>

        <section className="card">
          <div className="card-head">
            <h2>Where, usually</h2>
          </div>
          <div className="card-body">
            <p className="small muted" style={{ marginBottom: 14 }}>
              Optional. A template that staffs several sites should leave these blank and answer per posting.
            </p>
            <div className="form-grid">
              <Field label="State">
                <Select value={form.stateId ?? ''} onChange={(e) => set('stateId', e.target.value || null)}>
                  <option value="">Ask per posting</option>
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
              <Field label="ZIP" hint="What a posting's radius search is measured from.">
                <TextInput value={form.zip ?? ''} onChange={(e) => set('zip', e.target.value)} maxLength={20} />
              </Field>
            </div>
          </div>
        </section>

        <section className="card">
          <div className="card-head">
            <h2>Schedule and rate</h2>
          </div>
          <div className="card-body">
            <div className="form-grid">
              <Field label="Length in weeks" hint="Blank for a permanent role or one that varies.">
                <TextInput
                  type="number"
                  min={0}
                  max={260}
                  value={form.durationWeeks ?? ''}
                  onChange={(e) => set('durationWeeks', e.target.value === '' ? null : Number(e.target.value))}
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
              <Field label="Quoted per">
                <Select value={form.compUnit} onChange={(e) => set('compUnit', e.target.value as CompUnit)}>
                  {COMP_UNITS.map((option) => (
                    <option key={option.value} value={option.value}>
                      {option.label}
                    </option>
                  ))}
                </Select>
              </Field>
              <div />
              <Field label="Rate" hint="Blank to set it per posting.">
                <TextInput
                  type="number"
                  min={0}
                  value={form.compValue ?? ''}
                  onChange={(e) => set('compValue', e.target.value === '' ? null : Number(e.target.value))}
                />
              </Field>
              <Field label="Top of range" hint="Needs a rate to go with it.">
                <TextInput
                  type="number"
                  min={0}
                  value={form.compValueMax ?? ''}
                  onChange={(e) => set('compValueMax', e.target.value === '' ? null : Number(e.target.value))}
                />
              </Field>
            </div>
          </div>
        </section>

        <section className="card">
          <div className="card-head">
            <h2>Details</h2>
          </div>
          <div className="card-body stack" style={{ gap: 16 }}>
            <Field label="At a glance" hint="One per line.">
              <TextArea value={highlightsText} onChange={(e) => setHighlightsText(e.target.value)} rows={5} />
            </Field>
            <Field label="Requirements" hint="One per line.">
              <TextArea value={requirementsText} onChange={(e) => setRequirementsText(e.target.value)} rows={6} />
            </Field>
            <Field label="Full description" hint="Blank line between paragraphs.">
              <TextArea value={descriptionText} onChange={(e) => setDescriptionText(e.target.value)} rows={8} />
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
            </div>

            <div className="form-actions">
              <button type="submit" className="btn btn-go btn-lg" disabled={busy}>
                {busy ? 'Saving…' : isEdit ? 'Save template' : 'Create template'}
              </button>
              <Link to="/facility/templates" className="btn btn-ghost">
                Cancel
              </Link>
            </div>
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
