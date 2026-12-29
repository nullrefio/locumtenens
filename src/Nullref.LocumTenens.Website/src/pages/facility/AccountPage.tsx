import { useEffect, useState } from 'react'
import { Field, Modal, Notice, Select, SkeletonLines, TextArea, TextInput } from '../../components/ui'
import { TeamSeatsSection } from './TeamSeats'
import { useAuth, useToken } from '../../auth/auth'
import { useLookups } from '../../lib/lookups'
import {
  changeFacilityUserPassword,
  fetchFacilityUserProfile,
  fetchMyFacility,
  updateFacilityUserProfile,
  updateMyFacility,
} from '../../lib/api'
import type { FacilityInfo, FacilityUserProfile } from '../../lib/types'

/**
 * The facility user's own details and their organization's public page, on one
 * screen.
 *
 * Both belong here because a recruiter thinks of them as one thing — "our account" —
 * and splitting them across two routes means the organization details never get
 * filled in, which is what makes a facility page look abandoned.
 *
 * The facility's URL slug is deliberately not editable and is not rewritten on
 * rename: it is a public address that search engines and saved links already point
 * at, and correcting a typo in the name should not 404 every inbound link.
 */
export function FacilityAccountPage() {
  const token = useToken()
  const { setDisplayName } = useAuth()
  const { states } = useLookups()

  const [profile, setProfile] = useState<FacilityUserProfile | null>(null)
  const [facility, setFacility] = useState<FacilityInfo | null>(null)
  // Decoupled from `profile`/`facility` themselves — see the effect below's own
  // comment. Mirrors the pattern `JobsPage.tsx`/`TemplatesPage.tsx`/`AnalyticsPage.tsx`
  // already use: a `loading` flag that clears in both the success and the catch
  // path, so a failed fetch doesn't leave the page parked on its skeleton forever.
  const [loading, setLoading] = useState(true)
  const [userForm, setUserForm] = useState<Record<string, string>>({})
  const [facilityForm, setFacilityForm] = useState<Record<string, string>>({})
  const [savingUser, setSavingUser] = useState(false)
  const [savingFacility, setSavingFacility] = useState(false)
  const [message, setMessage] = useState<{ tone: 'success' | 'error'; text: string } | null>(null)

  const [passwordOpen, setPasswordOpen] = useState(false)
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [passwordBusy, setPasswordBusy] = useState(false)
  const [passwordMessage, setPasswordMessage] = useState<{ tone: 'success' | 'error'; text: string } | null>(null)

  useEffect(() => {
    if (!token) return
    let cancelled = false
    setLoading(true)

    Promise.all([fetchFacilityUserProfile(token), fetchMyFacility(token)])
      .then(([user, org]) => {
        if (cancelled) return
        setProfile(user)
        setFacility(org)
        setUserForm({
          firstName: user.firstName,
          lastName: user.lastName,
          jobTitle: user.jobTitle ?? '',
          city: user.city ?? '',
          stateId: user.stateId ?? '',
          postalCode: user.postalCode ?? '',
          phoneOffice: user.phoneOffice ?? '',
          phoneMobile: user.phoneMobile ?? '',
        })
        setFacilityForm({
          name: org.name,
          city: org.city ?? '',
          stateId: org.stateId ?? '',
          setting: org.setting ?? '',
          websiteUrl: org.websiteUrl ?? '',
          phone: org.phone ?? '',
          bedCount: org.bedCount ? String(org.bedCount) : '',
          about: org.about ?? '',
        })
      })
      // `profile`/`facility` are single objects, not lists — there's no empty-array
      // fallback that would let the real form render, so this only clears `loading`
      // (below) and leaves them null; the render branch just past the skeleton one
      // shows the error instead of silently returning to the skeleton forever, which
      // is what happened here before `loading` existed — see `AGENTS.md`'s "Known
      // gaps" on `InterviewsPage.tsx`/`OffersPage.tsx`/`CredentialsPage.tsx`/
      // `TeamSeats.tsx`/`ApplicationScheduling.tsx` for the same swallowed-error shape
      // this page shared with them.
      .catch((err: Error) => !cancelled && setMessage({ tone: 'error', text: err.message }))
      .finally(() => !cancelled && setLoading(false))

    return () => {
      cancelled = true
    }
  }, [token])

  async function saveUser(event: React.FormEvent) {
    event.preventDefault()
    if (!token) return

    setSavingUser(true)
    setMessage(null)
    try {
      const updated = await updateFacilityUserProfile(token, {
        ...userForm,
        jobTitle: userForm.jobTitle || null,
        city: userForm.city || null,
        stateId: userForm.stateId || null,
        postalCode: userForm.postalCode || null,
        phoneOffice: userForm.phoneOffice || null,
        phoneMobile: userForm.phoneMobile || null,
      })
      setProfile(updated)
      setDisplayName(`${updated.firstName} ${updated.lastName}`)
      setMessage({ tone: 'success', text: 'Your details were saved.' })
    } catch (err) {
      setMessage({ tone: 'error', text: (err as Error).message })
    } finally {
      setSavingUser(false)
    }
  }

  async function saveFacility(event: React.FormEvent) {
    event.preventDefault()
    if (!token) return

    setSavingFacility(true)
    setMessage(null)
    try {
      const updated = await updateMyFacility(token, {
        ...facilityForm,
        city: facilityForm.city || null,
        stateId: facilityForm.stateId || null,
        setting: facilityForm.setting || null,
        websiteUrl: facilityForm.websiteUrl || null,
        phone: facilityForm.phone || null,
        bedCount: facilityForm.bedCount ? Number(facilityForm.bedCount) : null,
        about: facilityForm.about || null,
      })
      setFacility(updated)
      setMessage({ tone: 'success', text: 'Organization details were saved.' })
    } catch (err) {
      setMessage({ tone: 'error', text: (err as Error).message })
    } finally {
      setSavingFacility(false)
    }
  }

  async function changePassword(event: React.FormEvent) {
    event.preventDefault()
    if (!token) return

    setPasswordBusy(true)
    setPasswordMessage(null)
    try {
      await changeFacilityUserPassword(token, currentPassword, newPassword)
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

  if (loading) {
    return (
      <div className="container dash">
        <div className="card card-pad">
          <SkeletonLines count={5} />
        </div>
      </div>
    )
  }

  if (!profile || !facility) {
    return (
      <div className="container dash">
        <div className="section-head">
          <div>
            <h1 style={{ fontSize: 22 }}>Account</h1>
          </div>
        </div>
        <Notice tone="error">{message?.text ?? 'Something went wrong loading your account.'}</Notice>
      </div>
    )
  }

  const jobStates = states.filter((x) => x.isJobLocation)

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Account</h1>
          <p>Your details, and how your organization appears to clinicians.</p>
        </div>
      </div>

      {message ? <Notice tone={message.tone}>{message.text}</Notice> : null}

      <div className="stack" style={{ gap: 16, marginTop: message ? 16 : 0 }}>
        <form className="card" onSubmit={saveFacility}>
          <div className="card-head">
            <h2>Organization</h2>
            <a href={`/facilities/${facility.slug}`} className="small" target="_blank" rel="noreferrer">
              View public page
            </a>
          </div>
          <div className="card-body">
            <div className="form-grid">
              <Field label="Name" className="span-2">
                <TextInput
                  value={facilityForm.name ?? ''}
                  onChange={(e) => setFacilityForm({ ...facilityForm, name: e.target.value })}
                  required
                  maxLength={250}
                />
              </Field>
              <Field label="Setting">
                <TextInput
                  value={facilityForm.setting ?? ''}
                  onChange={(e) => setFacilityForm({ ...facilityForm, setting: e.target.value })}
                  maxLength={250}
                  placeholder="Level II Trauma Center"
                />
              </Field>
              <Field label="Staffed beds" hint="Leave blank for an outpatient organization.">
                <TextInput
                  type="number"
                  min={0}
                  value={facilityForm.bedCount ?? ''}
                  onChange={(e) => setFacilityForm({ ...facilityForm, bedCount: e.target.value })}
                />
              </Field>
              <Field label="City">
                <TextInput
                  value={facilityForm.city ?? ''}
                  onChange={(e) => setFacilityForm({ ...facilityForm, city: e.target.value })}
                />
              </Field>
              <Field label="State">
                <Select
                  value={facilityForm.stateId ?? ''}
                  onChange={(e) => setFacilityForm({ ...facilityForm, stateId: e.target.value })}
                >
                  <option value="">Not set</option>
                  {jobStates.map((state) => (
                    <option key={state.id} value={state.id}>
                      {state.name}
                    </option>
                  ))}
                </Select>
              </Field>
              <Field label="Website">
                <TextInput
                  type="url"
                  value={facilityForm.websiteUrl ?? ''}
                  onChange={(e) => setFacilityForm({ ...facilityForm, websiteUrl: e.target.value })}
                />
              </Field>
              <Field label="Phone">
                <TextInput
                  value={facilityForm.phone ?? ''}
                  onChange={(e) => setFacilityForm({ ...facilityForm, phone: e.target.value })}
                />
              </Field>
              <Field label="About" className="span-2" hint="Shown on your facility page and on every posting.">
                <TextArea
                  value={facilityForm.about ?? ''}
                  onChange={(e) => setFacilityForm({ ...facilityForm, about: e.target.value })}
                  rows={5}
                />
              </Field>
            </div>
            <div className="form-actions">
              <button type="submit" className="btn btn-primary" disabled={savingFacility}>
                {savingFacility ? 'Saving…' : 'Save organization'}
              </button>
            </div>
          </div>
        </form>

        {/* The seats belong on this page rather than a route of their own: a
            recruiter thinks of "our account" as one thing, and a team screen
            nobody navigates to is a team screen where the leaver keeps their
            login. */}
        <TeamSeatsSection selfId={profile.facilityUserId} />

        <form className="card" onSubmit={saveUser}>
          <div className="card-head">
            <h2>Your details</h2>
          </div>
          <div className="card-body">
            <div className="form-grid">
              <Field label="First name">
                <TextInput
                  value={userForm.firstName ?? ''}
                  onChange={(e) => setUserForm({ ...userForm, firstName: e.target.value })}
                  required
                />
              </Field>
              <Field label="Last name">
                <TextInput
                  value={userForm.lastName ?? ''}
                  onChange={(e) => setUserForm({ ...userForm, lastName: e.target.value })}
                  required
                />
              </Field>
              <Field label="Email">
                <TextInput value={profile.email} readOnly disabled />
              </Field>
              <Field label="Job title">
                <TextInput
                  value={userForm.jobTitle ?? ''}
                  onChange={(e) => setUserForm({ ...userForm, jobTitle: e.target.value })}
                  maxLength={150}
                />
              </Field>
              <Field label="Office phone">
                <TextInput
                  value={userForm.phoneOffice ?? ''}
                  onChange={(e) => setUserForm({ ...userForm, phoneOffice: e.target.value })}
                />
              </Field>
              <Field label="Mobile">
                <TextInput
                  value={userForm.phoneMobile ?? ''}
                  onChange={(e) => setUserForm({ ...userForm, phoneMobile: e.target.value })}
                />
              </Field>
            </div>
            <div className="form-actions">
              <button type="submit" className="btn btn-primary" disabled={savingUser}>
                {savingUser ? 'Saving…' : 'Save details'}
              </button>
            </div>
          </div>
        </form>

        <div className="card">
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
        </div>
      </div>

      <Modal open={passwordOpen} title="Change password" onClose={() => setPasswordOpen(false)}>
        <form onSubmit={changePassword}>
          {passwordMessage ? (
            <div style={{ marginTop: 10 }}>
              <Notice tone={passwordMessage.tone}>{passwordMessage.text}</Notice>
            </div>
          ) : null}
          <div className="form-grid" style={{ marginTop: 14 }}>
            <Field label="Current password">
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
