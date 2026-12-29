import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from './Icons'
import { Notice, TextInput } from './ui'
import { useAuth } from '../auth/auth'
import { createSavedSearch } from '../lib/api'
import { toApiQuery } from '../lib/jobSearch'
import type { Filters } from '../lib/jobSearch'
import type { JobQuery } from '../lib/api'

/**
 * Turns the current filters into a saved search with alerts.
 *
 * This is the one feature that converts a visitor into a returning one, so it sits
 * on the results page rather than being buried in the account area. Signed out, it
 * says what it would do and points at sign-up — a disabled button with no
 * explanation teaches nobody anything.
 */
export function SaveSearchButton({ filters, locked }: { filters: Filters; locked?: Partial<JobQuery> }) {
  const { session } = useAuth()
  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const [saving, setSaving] = useState(false)
  const [saved, setSaved] = useState(false)
  const [error, setError] = useState<string | null>(null)

  if (session && session.userType !== 'clinician') return null

  if (!session) {
    return (
      <Link to="/clinician/register" className="btn btn-ghost btn-sm">
        <Icon name="bell" size={14} /> Save<span className="save-search-extra"> this search and get alerts</span>
      </Link>
    )
  }

  if (saved) {
    return (
      <Link to="/clinician/alerts" className="btn btn-ghost btn-sm">
        <Icon name="checkCircle" size={14} /> Search saved<span className="save-search-extra"> — manage alerts</span>
      </Link>
    )
  }

  async function save(event: React.FormEvent) {
    event.preventDefault()
    if (!session || !name.trim()) return

    setSaving(true)
    setError(null)
    try {
      // Paging and sort are dropped server-side: a saved search is criteria, not a
      // position in a result list.
      await createSavedSearch(session.token, name.trim(), toApiQuery(filters, locked))
      setSaved(true)
      setOpen(false)
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setSaving(false)
    }
  }

  if (!open) {
    return (
      <button type="button" className="btn btn-outline btn-sm" onClick={() => setOpen(true)}>
        <Icon name="bell" size={14} /> Save<span className="save-search-extra"> this search</span>
      </button>
    )
  }

  return (
    <form onSubmit={save} className="row" style={{ gap: 8 }}>
      <TextInput
        autoFocus
        value={name}
        onChange={(e) => setName(e.target.value)}
        placeholder="Name this search"
        maxLength={100}
        style={{ height: 32, width: 220 }}
      />
      <button type="submit" className="btn btn-primary btn-sm" disabled={saving || !name.trim()}>
        {saving ? 'Saving…' : 'Save'}
      </button>
      <button type="button" className="btn btn-ghost btn-sm" onClick={() => setOpen(false)}>
        Cancel
      </button>
      {error ? <Notice tone="error">{error}</Notice> : null}
    </form>
  )
}
