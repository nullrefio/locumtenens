import { useEffect, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { Field, Notice, Select, TextInput } from '../../components/ui'
import { useAuth, HOME_PATH } from '../../auth/auth'
import { useLookups } from '../../lib/lookups'
import { fetchClinicianProfile, loginClinician, registerClinician } from '../../lib/api'
import { applyMeta } from '../../lib/seo'
import { MockDataNote } from '../../components/MockDataNote'

/**
 * Sign in and sign up on one screen, switched by a tab.
 *
 * They share a page because a visitor arriving from a job posting does not yet know
 * which one they need, and bouncing them between two URLs to find out is where
 * sign-up funnels leak. `?next=` carries them back to whatever they were trying to
 * do — almost always an application.
 */
export function ClinicianLoginPage({ mode = 'login' }: { mode?: 'login' | 'register' }) {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const { signIn } = useAuth()
  const { disciplines, specialties, states, jobCountForSpecialty } = useLookups()

  const next = searchParams.get('next') ?? HOME_PATH.clinician

  const [email, setEmail] = useState('clinician1@test.com')
  const [password, setPassword] = useState('test')
  const [firstName, setFirstName] = useState('')
  const [lastName, setLastName] = useState('')
  const [disciplineId, setDisciplineId] = useState('')
  const [specialtyId, setSpecialtyId] = useState('')
  const [stateId, setStateId] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const isRegister = mode === 'register'

  useEffect(() => {
    applyMeta({
      title: isRegister ? 'Create a clinician account | LocumTenens' : 'Clinician sign in | LocumTenens',
      description: isRegister
        ? 'Create an account to apply, save jobs and set up alerts.'
        : 'Sign in to your LocumTenens clinician account.',
    })
  }, [isRegister])

  const specialtyOptions = [...specialties].sort((a, b) => {
    const diff = jobCountForSpecialty(b.id) - jobCountForSpecialty(a.id)
    return diff !== 0 ? diff : a.name.localeCompare(b.name)
  })

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)

    try {
      const result = isRegister
        ? await registerClinician({
            firstName,
            lastName,
            email,
            password,
            disciplineId: disciplineId || null,
            specialtyId: specialtyId || null,
            stateId: stateId || null,
          })
        : await loginClinician(email, password)

      // The token comes back without a name on it, so the header's avatar needs one
      // more request. Registration already knows it, which saves the round trip.
      let displayName = `${firstName} ${lastName}`.trim()
      if (!isRegister) {
        try {
          const profile = await fetchClinicianProfile(result.accessToken)
          displayName = `${profile.firstName} ${profile.lastName}`
        } catch {
          displayName = email
        }
      }

      signIn(result, displayName)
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
          <Link to={`/clinician/login${searchParams.toString() ? `?${searchParams}` : ''}`} className={!isRegister ? 'active' : ''}>
            Sign in
          </Link>
          <Link to={`/clinician/register${searchParams.toString() ? `?${searchParams}` : ''}`} className={isRegister ? 'active' : ''}>
            Create account
          </Link>
        </div>

        <div className="card card-pad">
          <h1>{isRegister ? 'Create your clinician account' : 'Welcome back'}</h1>
          <p className="muted small" style={{ marginTop: 4, marginBottom: 20 }}>
            {isRegister
              ? 'One account to apply, save jobs, set alerts and message facilities directly.'
              : 'Sign in to track your applications and pick up where you left off.'}
          </p>

          {error ? <Notice tone="error">{error}</Notice> : null}

          <form onSubmit={submit} className="stack" style={{ gap: 14, marginTop: error ? 14 : 0 }}>
            {isRegister ? (
              <div className="form-grid">
                <Field label="First name">
                  <TextInput value={firstName} onChange={(e) => setFirstName(e.target.value)} required autoComplete="given-name" />
                </Field>
                <Field label="Last name">
                  <TextInput value={lastName} onChange={(e) => setLastName(e.target.value)} required autoComplete="family-name" />
                </Field>
              </div>
            ) : null}

            <Field label="Email">
              <TextInput
                type="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                required
                autoComplete="email"
                placeholder="you@example.com"
              />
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
                {/* Asked here rather than deferred to the profile page: it is three
                    dropdowns, and it is what makes the first screen after sign-up
                    show relevant jobs instead of everything. */}
                <Field label="Your credential" hint="You can change this later.">
                  <Select value={disciplineId} onChange={(e) => setDisciplineId(e.target.value)}>
                    <option value="">Select…</option>
                    {disciplines.map((discipline) => (
                      <option key={discipline.id} value={discipline.id}>
                        {discipline.longName}
                      </option>
                    ))}
                  </Select>
                </Field>

                <Field label="Primary specialty">
                  <Select value={specialtyId} onChange={(e) => setSpecialtyId(e.target.value)}>
                    <option value="">Select…</option>
                    {specialtyOptions.map((specialty) => (
                      <option key={specialty.id} value={specialty.id}>
                        {specialty.name}
                      </option>
                    ))}
                  </Select>
                </Field>

                <Field label="Where you are based">
                  <Select value={stateId} onChange={(e) => setStateId(e.target.value)}>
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
              </>
            ) : null}

            {!isRegister ? (
              <p className="tiny" style={{ margin: 0, textAlign: 'right' }}>
                <Link to="/clinician/forgot-password">Forgot your password?</Link>
              </p>
            ) : null}

            <button type="submit" className="btn btn-primary btn-block btn-lg" disabled={busy}>
              {busy ? 'Please wait…' : isRegister ? 'Create account' : 'Sign in'}
            </button>
          </form>

          <MockDataNote kind="clinician" />

          <p className="tiny faint" style={{ marginTop: 16, textAlign: 'center' }}>
            Hiring rather than looking? <Link to="/facility/login">Facility sign in</Link>
          </p>
        </div>
      </div>
    </main>
  )
}
