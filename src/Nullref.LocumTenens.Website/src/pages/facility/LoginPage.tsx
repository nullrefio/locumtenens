import { useEffect, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { Field, Notice, Select, TextInput } from '../../components/ui'
import { MockDataNote } from '../../components/MockDataNote'
import { useAuth, HOME_PATH } from '../../auth/auth'
import { useLookups } from '../../lib/lookups'
import { canAccessAdmin, fetchFacilityUserProfile, loginFacilityUser, registerFacilityUser } from '../../lib/api'
import { applyMeta } from '../../lib/seo'

/**
 * Facility sign-in and sign-up.
 *
 * Registration creates the organization and its first user in one request: a
 * facility with no users cannot be reached, and a facility user with no
 * organization cannot post. Joining an existing facility is a separate, invitation-
 * based flow — letting someone attach themselves to an organization by picking it
 * from a dropdown would be an obvious hole.
 */
export function FacilityLoginPage({ mode = 'login' }: { mode?: 'login' | 'register' }) {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const { signIn } = useAuth()
  const { states } = useLookups()

  const next = searchParams.get('next') ?? HOME_PATH.facility
  const isRegister = mode === 'register'

  const [email, setEmail] = useState('facility1@test.com')
  const [password, setPassword] = useState('test')
  const [firstName, setFirstName] = useState('')
  const [lastName, setLastName] = useState('')
  const [jobTitle, setJobTitle] = useState('')
  const [facilityName, setFacilityName] = useState('')
  const [facilityCity, setFacilityCity] = useState('')
  const [facilityStateId, setFacilityStateId] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    applyMeta({
      title: isRegister ? 'Create a facility account | LocumTenens' : 'Facility sign in | LocumTenens',
      description: isRegister
        ? 'Create a facility account to post jobs and work your applicant pipeline.'
        : 'Sign in to your LocumTenens facility account.',
    })
  }, [isRegister])

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)

    try {
      const result = isRegister
        ? await registerFacilityUser({
            firstName,
            lastName,
            email,
            password,
            jobTitle: jobTitle || null,
            facilityName,
            facilityCity: facilityCity || null,
            facilityStateId: facilityStateId || null,
          })
        : await loginFacilityUser(email, password)

      let displayName = `${firstName} ${lastName}`.trim()
      let isSiteAdmin = false
      if (!isRegister) {
        try {
          const profile = await fetchFacilityUserProfile(result.accessToken)
          displayName = `${profile.firstName} ${profile.lastName}`
          isSiteAdmin = canAccessAdmin(profile)
        } catch {
          displayName = email
        }
      }

      signIn(result, displayName, isSiteAdmin)
      navigate(next, { replace: true })
    } catch (err) {
      setError((err as Error).message)
      setBusy(false)
    }
  }

  return (
    <main className="auth-wrap">
      <div className="auth-card">
        <div className="auth-tabs">
          <Link to="/facility/login" className={!isRegister ? 'active' : ''}>
            Sign in
          </Link>
          <Link to="/facility/register" className={isRegister ? 'active' : ''}>
            Create account
          </Link>
        </div>

        <div className="card card-pad">
          <h1>{isRegister ? 'Create a facility account' : 'Facility sign in'}</h1>
          <p className="muted small" style={{ marginTop: 4, marginBottom: 20 }}>
            {isRegister
              ? 'Post roles, see who applied, and move them through a five-stage pipeline.'
              : 'Sign in to your postings and applicant inbox.'}
          </p>

          {error ? <Notice tone="error">{error}</Notice> : null}

          <form onSubmit={submit} className="stack" style={{ gap: 14, marginTop: error ? 14 : 0 }}>
            {isRegister ? (
              <>
                <div className="form-grid">
                  <Field label="First name">
                    <TextInput value={firstName} onChange={(e) => setFirstName(e.target.value)} required />
                  </Field>
                  <Field label="Last name">
                    <TextInput value={lastName} onChange={(e) => setLastName(e.target.value)} required />
                  </Field>
                </div>
                <Field label="Your job title">
                  <TextInput
                    value={jobTitle}
                    onChange={(e) => setJobTitle(e.target.value)}
                    placeholder="Director of Provider Recruitment"
                  />
                </Field>
              </>
            ) : null}

            <Field label="Work email">
              <TextInput type="email" value={email} onChange={(e) => setEmail(e.target.value)} required autoComplete="email" />
            </Field>

            <Field label="Password">
              <TextInput
                type="password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                required
                autoComplete={isRegister ? 'new-password' : 'current-password'}
              />
            </Field>

            {isRegister ? (
              <>
                <Field label="Facility or organization name">
                  <TextInput value={facilityName} onChange={(e) => setFacilityName(e.target.value)} required />
                </Field>
                <div className="form-grid">
                  <Field label="City">
                    <TextInput value={facilityCity} onChange={(e) => setFacilityCity(e.target.value)} />
                  </Field>
                  <Field label="State">
                    <Select value={facilityStateId} onChange={(e) => setFacilityStateId(e.target.value)}>
                      <option value="">Select…</option>
                      {states
                        .filter((x) => x.isJobLocation)
                        .map((state) => (
                          <option key={state.id} value={state.id}>
                            {state.name}
                          </option>
                        ))}
                    </Select>
                  </Field>
                </div>
              </>
            ) : null}

            {!isRegister ? (
              <p className="tiny" style={{ margin: 0, textAlign: 'right' }}>
                <Link to="/facility/forgot-password">Forgot your password?</Link>
              </p>
            ) : null}

            <button type="submit" className="btn btn-go btn-block btn-lg" disabled={busy}>
              {busy ? 'Please wait…' : isRegister ? 'Create account' : 'Sign in'}
            </button>
          </form>

          <MockDataNote kind="facility" />

          <p className="tiny faint" style={{ marginTop: 16, textAlign: 'center' }}>
            Looking for work instead? <Link to="/clinician/login">Clinician sign in</Link>
          </p>
        </div>
      </div>
    </main>
  )
}
