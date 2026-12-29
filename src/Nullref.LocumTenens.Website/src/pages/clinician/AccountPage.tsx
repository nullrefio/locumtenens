import { NpiCheckPanel } from '../../components/NpiCheckPanel'
import { useEffect, useState } from 'react'
import { Checkbox, Field, Modal, Notice, Select, SkeletonLines, TextArea, TextInput } from '../../components/ui'
import { ProfileCompletenessPanel, useProfileCompleteness } from '../../components/ProfileCompleteness'
import { useAuth, useToken } from '../../auth/auth'
import { useLookups } from '../../lib/lookups'
import { changeClinicianPassword, fetchClinicianProfile, updateClinicianProfile } from '../../lib/api'
import { toInputDate } from '../../lib/format'
import type { ClinicianProfile } from '../../lib/types'

/**
 * The clinician profile — identity, contact details, and the professional block a
 * facility actually reads on an applicant card.
 *
 * Every optional field is sent explicitly on save, null included. A "only what
 * changed" payload means a field can never be *cleared*, which turns "remove my
 * LinkedIn" into a silent no-op — the kind of bug users report as "it didn't save"
 * and nobody can reproduce.
 */
export function ClinicianAccountPage() {
  const token = useToken()
  const { setDisplayName } = useAuth()
  const { disciplines, specialties, states, jobCountForSpecialty } = useLookups()
  const completeness = useProfileCompleteness()

  const [profile, setProfile] = useState<ClinicianProfile | null>(null)
  const [form, setForm] = useState<Record<string, unknown> | null>(null)
  const [licenses, setLicenses] = useState<string[]>([])
  const [saving, setSaving] = useState(false)
  const [saved, setSaved] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const [passwordOpen, setPasswordOpen] = useState(false)
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [passwordBusy, setPasswordBusy] = useState(false)
  const [passwordMessage, setPasswordMessage] = useState<{ tone: 'success' | 'error'; text: string } | null>(null)

  useEffect(() => {
    if (!token) return
    let cancelled = false
    fetchClinicianProfile(token)
      .then((result) => {
        if (cancelled) return
        setProfile(result)
        setLicenses(result.licensedStateAbbrs)
        setForm({
          firstName: result.firstName,
          lastName: result.lastName,
          city: result.city ?? '',
          stateId: result.stateId ?? '',
          postalCode: result.postalCode ?? '',
          phoneHome: result.phoneHome ?? '',
          phoneMobile: result.phoneMobile ?? '',
          headline: result.headline ?? '',
          disciplineId: result.disciplineId ?? '',
          specialtyId: result.specialtyId ?? '',
          yearsExperience: result.yearsExperience ?? '',
          npiNumber: result.npiNumber ?? '',
          resumeSummary: result.resumeSummary ?? '',
          linkedInUrl: result.linkedInUrl ?? '',
          availableFrom: toInputDate(result.availableFrom),
          isOpenToWork: result.isOpenToWork,
        })
      })
      .catch((err: Error) => !cancelled && setError(err.message))
    return () => {
      cancelled = true
    }
  }, [token])

  function set(key: string, value: unknown) {
    setForm((current) => ({ ...(current ?? {}), [key]: value }))
    setSaved(false)
  }

  function toggleLicense(abbr: string) {
    setLicenses((current) => (current.includes(abbr) ? current.filter((x) => x !== abbr) : [...current, abbr].sort()))
    setSaved(false)
  }

  async function save(event: React.FormEvent) {
    event.preventDefault()
    if (!token || !form) return

    setSaving(true)
    setError(null)
    try {
      const payload = {
        ...form,
        // Empty strings become null so a cleared field is genuinely cleared rather
        // than stored as "".
        city: form.city || null,
        stateId: form.stateId || null,
        postalCode: form.postalCode || null,
        phoneHome: form.phoneHome || null,
        phoneMobile: form.phoneMobile || null,
        headline: form.headline || null,
        disciplineId: form.disciplineId || null,
        specialtyId: form.specialtyId || null,
        yearsExperience: form.yearsExperience === '' ? null : Number(form.yearsExperience),
        npiNumber: form.npiNumber || null,
        resumeSummary: form.resumeSummary || null,
        linkedInUrl: form.linkedInUrl || null,
        availableFrom: form.availableFrom || null,
        licensedStateAbbrs: licenses,
      }

      const updated = await updateClinicianProfile(token, payload)
      setProfile(updated)
      setDisplayName(`${updated.firstName} ${updated.lastName}`)
      setSaved(true)
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setSaving(false)
    }
  }

  async function changePassword(event: React.FormEvent) {
    event.preventDefault()
    if (!token) return

    setPasswordBusy(true)
    setPasswordMessage(null)
    try {
      await changeClinicianPassword(token, currentPassword, newPassword)
      setPasswordMessage({ tone: 'success', text: 'Password changed.' })
      setCurrentPassword('')
      setNewPassword('')
      setPasswordOpen(false)
    } catch (err) {
      setPasswordMessage({ tone: 'error', text: (err as Error).message })
    } finally {
      setPasswordBusy(false)
    }
  }

  if (error && (!profile || !form)) {
    return (
      <div className="container dash">
        <div className="section-head">
          <div>
            <h1 style={{ fontSize: 22 }}>Your profile</h1>
          </div>
        </div>
        <Notice tone="error">{error}</Notice>
      </div>
    )
  }

  if (!profile || !form) {
    return (
      <div className="container dash">
        <div className="card card-pad">
          <SkeletonLines count={5} />
        </div>
      </div>
    )
  }

  const specialtyOptions = [...specialties].sort((a, b) => {
    const diff = jobCountForSpecialty(b.id) - jobCountForSpecialty(a.id)
    return diff !== 0 ? diff : a.name.localeCompare(b.name)
  })

  const jobStates = states.filter((x) => x.isJobLocation)

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Your profile</h1>
          <p>This is what a facility sees on your applicant card, next to whatever you write them.</p>
        </div>
      </div>

      {error ? <Notice tone="error">{error}</Notice> : null}
      {saved ? <Notice tone="success">Profile saved.</Notice> : null}

      {/* The meter sits above the form rather than beside the heading, because it
          is now a list of links into the very fields below it — and two of the
          twelve checks are not on this page at all. */}
      <div style={{ marginTop: 16 }}>
        <ProfileCompletenessPanel data={completeness} limit={6} heading="What is still missing" />
      </div>

      <form onSubmit={save} className="stack" style={{ gap: 16, marginTop: 16 }}>
        <section className="card">
          <div className="card-head">
            <h2>Professional</h2>
          </div>
          <div className="card-body">
            <div className="form-grid">
              <Field label="Headline" className="span-2" hint="One line. The first thing a recruiter reads.">
                <TextInput
                  value={String(form.headline ?? '')}
                  onChange={(e) => set('headline', e.target.value)}
                  maxLength={200}
                  placeholder="Board-certified hospitalist, 11 years, multi-state licensed"
                />
              </Field>

              <Field label="Credential">
                <Select value={String(form.disciplineId ?? '')} onChange={(e) => set('disciplineId', e.target.value)}>
                  <option value="">Not set</option>
                  {disciplines.map((discipline) => (
                    <option key={discipline.id} value={discipline.id}>
                      {discipline.longName}
                    </option>
                  ))}
                </Select>
              </Field>

              <Field label="Primary specialty">
                <Select value={String(form.specialtyId ?? '')} onChange={(e) => set('specialtyId', e.target.value)}>
                  <option value="">Not set</option>
                  {specialtyOptions.map((specialty) => (
                    <option key={specialty.id} value={specialty.id}>
                      {specialty.name}
                    </option>
                  ))}
                </Select>
              </Field>

              <Field label="Years of experience">
                <TextInput
                  type="number"
                  min={0}
                  max={70}
                  value={String(form.yearsExperience ?? '')}
                  onChange={(e) => set('yearsExperience', e.target.value)}
                />
              </Field>

              <Field label="NPI number">
                <TextInput
                  value={String(form.npiNumber ?? '')}
                  onChange={(e) => set('npiNumber', e.target.value)}
                  maxLength={20}
                />
                {token && profile ? (
                  <NpiCheckPanel
                    token={token}
                    hasNpi={!!profile.npiNumber}
                    version={`${profile.npiNumber ?? ''}|${profile.lastName}`}
                  />
                ) : null}
              </Field>

              <Field label="Available from">
                <TextInput
                  type="date"
                  value={String(form.availableFrom ?? '')}
                  onChange={(e) => set('availableFrom', e.target.value)}
                />
              </Field>

              <Field label="LinkedIn">
                <TextInput
                  type="url"
                  value={String(form.linkedInUrl ?? '')}
                  onChange={(e) => set('linkedInUrl', e.target.value)}
                  maxLength={300}
                  placeholder="https://www.linkedin.com/in/…"
                />
              </Field>

              <Field label="CV summary" className="span-2" hint="A few sentences. Facilities read this before your message.">
                <TextArea
                  value={String(form.resumeSummary ?? '')}
                  onChange={(e) => set('resumeSummary', e.target.value)}
                  rows={5}
                  maxLength={10000}
                />
              </Field>
            </div>

            <div style={{ marginTop: 16 }}>
              <Checkbox
                label="I am open to new assignments"
                checked={Boolean(form.isOpenToWork)}
                onChange={(next) => set('isOpenToWork', next)}
              />
            </div>
          </div>
        </section>

        {/* Licensure is the single biggest predictor of whether a placement
            completes, so it gets its own block rather than a comma-separated text
            field nobody fills in. */}
        <section className="card">
          <div className="card-head">
            <h2>State licenses</h2>
            <span className="tiny faint num">{licenses.length} selected</span>
          </div>
          <div className="card-body">
            <p className="small muted" style={{ marginBottom: 12 }}>
              Facilities filter on this first. Every state you are already licensed in shortens the credentialing
              timeline for a job there.
            </p>
            <div className="row row-wrap" style={{ gap: 6 }}>
              {jobStates.map((state) => {
                const on = licenses.includes(state.abbr)
                return (
                  <button
                    key={state.id}
                    type="button"
                    className={`chip${on ? ' chip-green' : ''}`}
                    style={{ cursor: 'pointer' }}
                    onClick={() => toggleLicense(state.abbr)}
                    aria-pressed={on}
                  >
                    {state.abbr}
                  </button>
                )
              })}
            </div>
          </div>
        </section>

        <section className="card">
          <div className="card-head">
            <h2>Contact</h2>
          </div>
          <div className="card-body">
            <div className="form-grid">
              <Field label="First name">
                <TextInput value={String(form.firstName ?? '')} onChange={(e) => set('firstName', e.target.value)} required />
              </Field>
              <Field label="Last name">
                <TextInput value={String(form.lastName ?? '')} onChange={(e) => set('lastName', e.target.value)} required />
              </Field>
              <Field label="Email">
                <TextInput value={profile.email} readOnly disabled />
              </Field>
              <Field label="Mobile">
                <TextInput value={String(form.phoneMobile ?? '')} onChange={(e) => set('phoneMobile', e.target.value)} />
              </Field>
              <Field label="City">
                <TextInput value={String(form.city ?? '')} onChange={(e) => set('city', e.target.value)} />
              </Field>
              <Field label="State">
                <Select value={String(form.stateId ?? '')} onChange={(e) => set('stateId', e.target.value)}>
                  <option value="">Not set</option>
                  {jobStates.map((state) => (
                    <option key={state.id} value={state.id}>
                      {state.name}
                    </option>
                  ))}
                </Select>
              </Field>
              <Field label="Postal code">
                <TextInput value={String(form.postalCode ?? '')} onChange={(e) => set('postalCode', e.target.value)} />
              </Field>
            </div>

            <div className="form-actions">
              <button type="submit" className="btn btn-primary" disabled={saving}>
                {saving ? 'Saving…' : 'Save profile'}
              </button>
            </div>
          </div>
        </section>
      </form>

      <section className="card" style={{ marginTop: 16 }}>
        <div className="card-head">
          <h2>Password</h2>
        </div>
        <div className="card-body">
          <p className="small muted">Change the password you use to sign in.</p>
          <div className="form-actions" style={{ marginTop: 12 }}>
            <button type="button" className="btn btn-outline" onClick={() => setPasswordOpen(true)}>
              Change password
            </button>
          </div>
        </div>
      </section>

      <Modal open={passwordOpen} title="Change password" onClose={() => setPasswordOpen(false)}>
        <form onSubmit={changePassword}>
          {passwordMessage ? (
            <div style={{ marginTop: 10 }}>
              <Notice tone={passwordMessage.tone}>{passwordMessage.text}</Notice>
            </div>
          ) : null}
          <div className="form-grid" style={{ marginTop: 14 }}>
            <Field label="Current password" hint="Asked for because a signed-in session is not proof of identity.">
              <TextInput
                type="password"
                value={currentPassword}
                onChange={(e) => setCurrentPassword(e.target.value)}
                autoComplete="current-password"
                autoFocus
              />
            </Field>
            <Field label="New password" hint="At least 10 characters, with a letter and a number.">
              <TextInput
                type="password"
                value={newPassword}
                onChange={(e) => setNewPassword(e.target.value)}
                autoComplete="new-password"
              />
            </Field>
          </div>
          <div className="dialog-actions">
            <button type="submit" className="btn btn-primary" disabled={passwordBusy || !currentPassword || !newPassword}>
              {passwordBusy ? 'Changing…' : 'Change password'}
            </button>
            <button type="button" className="btn btn-ghost" onClick={() => setPasswordOpen(false)} disabled={passwordBusy}>
              Cancel
            </button>
          </div>
        </form>
      </Modal>
    </div>
  )
}
