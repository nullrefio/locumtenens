import { useEffect, useState } from 'react'
import { Notice } from './ui'
import { fetchNpiCheck, runNpiCheck } from '../lib/api'
import { npiCheckMessage } from '../lib/npiCheckView'
import type { NpiCheck } from '../lib/types'

/**
 * The clinician's NPI check: shows the stored result and runs a fresh one on request. The check
 * uses the NPI and last name saved on the profile, so `version` changes whenever either is saved
 * and the stored result is read again (the server clears it when they change).
 */
export function NpiCheckPanel({
  token,
  hasNpi,
  version,
}: {
  token: string
  hasNpi: boolean
  version: string
}) {
  const [check, setCheck] = useState<NpiCheck | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let cancelled = false
    if (hasNpi) {
      fetchNpiCheck(token)
        .then((result) => !cancelled && setCheck(result))
        .catch((err: Error) => !cancelled && setError(err.message))
    }
    return () => {
      cancelled = true
    }
  }, [token, hasNpi, version])

  async function run() {
    setBusy(true)
    setError(null)
    try {
      setCheck(await runNpiCheck(token))
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div data-testid="npi-check" style={{ marginTop: 6 }}>
      <p className="small muted">{npiCheckMessage(check, hasNpi)}</p>
      {error ? <Notice tone="error">{error}</Notice> : null}
      {hasNpi ? (
        <button type="button" className="btn btn-outline btn-sm" onClick={run} disabled={busy}>
          {busy ? 'Checking…' : 'Check against the NPI registry'}
        </button>
      ) : null}
    </div>
  )
}
