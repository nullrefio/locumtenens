import { useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Field, Notice, TextInput } from '../components/ui'
import { LOGIN_PATH } from '../auth/auth'
import type { UserType } from '../auth/auth'
import { acceptSeatInvitation, requestPasswordReset, resetPassword } from '../lib/api'
import { applyMeta } from '../lib/seo'

/**
 * Forgetting a password, and setting a new one — for both account types.
 *
 * One pair of components rather than two. The behavior behind them is one service:
 * `PasswordService` looks the address up in both login-able tables and reads the
 * account off the token when it is redeemed, so a clinician and a facility user are
 * making the same request. The API exposes it under both controllers so that neither
 * portal sends someone to the other one's URL, which is the only thing `user` picks
 * here besides the copy and where the page sends them afterwards.
 *
 * The request form always says the same thing back, whether or not the address is
 * on file, because the API answers identically for the same reason: an endpoint
 * that distinguishes the two is a way to find out who has an account here.
 */

const WHO: Record<UserType, { noun: string; registerPath: string }> = {
  clinician: { noun: 'clinician', registerPath: '/clinician/register' },
  facility: { noun: 'facility', registerPath: '/facility/register' },
}

export function ForgotPasswordPage({ user }: { user: UserType }) {
  const [email, setEmail] = useState('')
  const [busy, setBusy] = useState(false)
  const [sent, setSent] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    applyMeta({
      title: 'Reset your password | LocumTenens',
      description: 'Send yourself a link to set a new password.',
    })
  }, [])

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await requestPasswordReset(user, email.trim())
      setSent(true)
    } catch (err) {
      // Only a malformed address or the service being down reaches here — an
      // address that is simply unknown comes back 204 like any other.
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <h1>Forgot your password</h1>
          <p className="lede">
            Tell us the address on your {WHO[user].noun} account and we will send a link that sets a new password.
          </p>
        </div>
      </div>

      <div className="container narrow-form">
        {sent ? (
          <div className="card card-pad">
            <Notice tone="success">
              If that address has an account, a reset link is on its way. It is good for one use and expires shortly, so
              open it soon.
            </Notice>
            <p className="small muted" style={{ marginTop: 14 }}>
              Nothing arrived? Check the spelling, then{' '}
              <button type="button" className="btn btn-ghost btn-sm" onClick={() => setSent(false)}>
                try another address
              </button>
              .
            </p>
            <div className="form-actions">
              <Link to={LOGIN_PATH[user]} className="btn btn-outline">
                Back to sign in
              </Link>
            </div>
          </div>
        ) : (
          <form className="card card-pad" onSubmit={submit}>
            {error ? <Notice tone="error">{error}</Notice> : null}
            <Field label="Email address">
              <TextInput
                type="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                autoComplete="email"
                required
              />
            </Field>
            <div className="form-actions">
              <button type="submit" className="btn btn-primary" disabled={busy || !email.trim()}>
                {busy ? 'Sending…' : 'Send the link'}
              </button>
              <Link to={LOGIN_PATH[user]} className="btn btn-ghost">
                Back to sign in
              </Link>
            </div>
            <p className="tiny faint" style={{ marginTop: 14 }}>
              No account yet? <Link to={WHO[user].registerPath}>Create one</Link>.
            </p>
          </form>
        )}
      </div>
    </main>
  )
}

/**
 * Redeems the token from the emailed link.
 *
 * `?email=` and `?token=` come from the link and are prefilled but stay editable:
 * a mail client that wraps a long URL truncates the token, and a form that cannot
 * be corrected leaves the reader with nothing to do about it.
 *
 * `?invitation=1` sends the same values to the invitation route instead, which
 * additionally activates the seat. It is the same token and the same redemption —
 * the separate route exists because "set your password" and "accept your
 * invitation" are not the same sentence to the person reading the page.
 */
export function ResetPasswordPage({ user }: { user: UserType }) {
  const [searchParams] = useSearchParams()
  const isInvitation = searchParams.get('invitation') === '1'

  const [email, setEmail] = useState(searchParams.get('email') ?? '')
  const [token, setToken] = useState(searchParams.get('token') ?? '')
  const [password, setPassword] = useState('')
  const [confirmation, setConfirmation] = useState('')
  const [busy, setBusy] = useState(false)
  const [done, setDone] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    applyMeta({
      title: isInvitation ? 'Accept your invitation | LocumTenens' : 'Set a new password | LocumTenens',
      description: 'Set the password for your account.',
    })
  }, [isInvitation])

  const mismatch = confirmation.length > 0 && confirmation !== password

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    if (mismatch) return
    setBusy(true)
    setError(null)
    try {
      if (isInvitation) await acceptSeatInvitation(email.trim(), token.trim(), password)
      else await resetPassword(user, email.trim(), token.trim(), password)
      setDone(true)
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <h1>{isInvitation ? 'Accept your invitation' : 'Set a new password'}</h1>
          <p className="lede">
            {isInvitation
              ? 'Choose a password and your seat is active.'
              : 'Choose a new password. The link you followed can only be used once.'}
          </p>
        </div>
      </div>

      <div className="container narrow-form">
        {done ? (
          <div className="card card-pad">
            <Notice tone="success">
              {isInvitation ? 'Your seat is active.' : 'Your password has been changed.'} Sign in with it now.
            </Notice>
            <div className="form-actions">
              <Link to={LOGIN_PATH[user]} className="btn btn-primary">
                Sign in
              </Link>
            </div>
          </div>
        ) : (
          <form className="card card-pad" onSubmit={submit}>
            {error ? <Notice tone="error">{error}</Notice> : null}
            <div className="form-grid">
              <Field label="Email address">
                <TextInput
                  type="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  autoComplete="username"
                  required
                />
              </Field>
              <Field label="Code from the link" hint="Prefilled from the link. Paste it again if your mail client broke it.">
                <TextInput value={token} onChange={(e) => setToken(e.target.value)} required />
              </Field>
              <Field label="New password" hint="At least 10 characters, with a letter and a number.">
                <TextInput
                  type="password"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  autoComplete="new-password"
                  required
                />
              </Field>
              <Field label="Type it again" error={mismatch ? 'These two do not match.' : null}>
                <TextInput
                  type="password"
                  value={confirmation}
                  onChange={(e) => setConfirmation(e.target.value)}
                  autoComplete="new-password"
                  required
                />
              </Field>
            </div>
            <div className="form-actions">
              <button
                type="submit"
                className="btn btn-primary"
                disabled={busy || mismatch || !password || !token.trim() || !email.trim()}
              >
                {busy ? 'Saving…' : isInvitation ? 'Activate my seat' : 'Set my password'}
              </button>
              <Link to={LOGIN_PATH[user]} className="btn btn-ghost">
                Back to sign in
              </Link>
            </div>
          </form>
        )}
      </div>
    </main>
  )
}
