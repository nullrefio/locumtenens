import { useCallback, useEffect, useState } from 'react'
import { Icon } from '../../components/Icons'
import { ConfirmDialog, Field, Notice, SkeletonLines, TextInput } from '../../components/ui'
import { useToken } from '../../auth/auth'
import {
  fetchHirehubConnection,
  fetchHirehubSyncs,
  isHirehubSyncActive,
  removeHirehubToken,
  saveHirehubConnection,
  startHirehubSync,
  testHirehubConnection,
} from '../../lib/api'
import { formatDateTime, formatElapsed, formatNumber } from '../../lib/format'
import type { HirehubConnection, HirehubSync } from '../../lib/types'
import {
  STAGES,
  STATUS_COPY,
  processed,
  runElapsedMs,
  stageSummary,
  stageTime,
  syncDisabledReason,
  testResultText,
  tokenStatusText,
  whenText,
} from './hirehubView'

/** How often the sync list is re-read while the newest sync is queued or running. */
const POLL_MS = 2500

/**
 * One request a button starts: its pending flag, the failure message and the answer. The same
 * shape as the `busy`/`error` pairs the other pages keep by hand, so a screen with four actions
 * does not carry four copies of them.
 */
function useAction<A extends unknown[], R>(work: (...args: A) => Promise<R>) {
  const [state, setState] = useState<{ pending: boolean; error: string | null; data: R | null }>({
    pending: false,
    error: null,
    data: null,
  })
  const run = useCallback(
    async (...args: A): Promise<R> => {
      setState({ pending: true, error: null, data: null })
      try {
        const data = await work(...args)
        setState({ pending: false, error: null, data })
        return data
      } catch (err) {
        setState({ pending: false, error: (err as Error).message, data: null })
        throw err
      }
    },
    [work],
  )
  const reset = useCallback(() => setState({ pending: false, error: null, data: null }), [])
  return { ...state, run, reset }
}

/** The current time, re-read every second while `active` so running clocks tick between polls. */
function useNow(active: boolean): number {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    if (!active) return
    // Refresh straight away (the clock may be stale from before the run began), then every second.
    const first = setTimeout(() => setNow(Date.now()), 0)
    const timer = setInterval(() => setNow(Date.now()), 1000)
    return () => {
      clearTimeout(first)
      clearInterval(timer)
    }
  }, [active])
  return now
}

function SyncStatusBadge({ status }: { status: HirehubSync['status'] }) {
  const copy = STATUS_COPY[status]
  return <span className={`status ${copy.badge}`}>{copy.label}</span>
}

function SyncProgress({ sync }: { sync: HirehubSync }) {
  const active = isHirehubSyncActive(sync)
  const now = useNow(active)
  const elapsed = runElapsedMs(sync, active, now)
  return (
    <div className="admin-sync">
      <div className="admin-sync-head">
        <SyncStatusBadge status={sync.status} />
        <span className="small muted">
          Asked for {whenText(sync.requestedTimestamp)}
          {sync.requestedBy ? ` by ${sync.requestedBy}` : ' automatically'}
          {' · '}
          {sync.since ? `changes since ${formatDateTime(sync.since)}` : 'everything'}
          {sync.finishedTimestamp ? ` · finished ${whenText(sync.finishedTimestamp)}` : ''}
          {elapsed !== null
            ? active
              ? ` · running for ${formatElapsed(elapsed)}`
              : ` · took ${formatElapsed(elapsed)}`
            : ''}
        </span>
      </div>

      {sync.message ? (
        <Notice tone={sync.status === 'Completed' ? 'success' : 'warn'}>{sync.message}</Notice>
      ) : null}

      <ul className="admin-stage-list">
        {STAGES.map(({ key, label }) => {
          const stage = sync[key]
          const done = processed(stage)
          const time = stageTime(stage, sync, active, now)
          return (
            <li key={key} className="admin-stage">
              <div className="admin-stage-top">
                <strong>{label}</strong>
                <span className="small muted">
                  {stage.started
                    ? `${formatNumber(done)} of ${formatNumber(stage.planned)}${time ? ` · ${time}` : ''}`
                    : '—'}
                </span>
              </div>
              <progress
                className="admin-progress"
                max={Math.max(stage.planned, 1)}
                value={stage.finished ? Math.max(stage.planned, 1) : done}
                aria-label={`${label} progress`}
              />
              <span className="field-hint">
                {stageSummary(stage)}
                {key === 'users' && stage.invitesSent
                  ? ` · ${formatNumber(stage.invitesSent)} invitation emails sent by HireHub`
                  : ''}
                {key === 'candidates' && stage.resumesUploaded
                  ? ` · ${formatNumber(stage.resumesUploaded)} résumés uploaded`
                  : ''}
              </span>
            </li>
          )
        })}
      </ul>

      {sync.failures.length > 0 ? (
        <details className="admin-failures">
          <summary>
            {formatNumber(sync.failures.length)} refused record
            {sync.failures.length === 1 ? '' : 's'} (first {formatNumber(sync.failures.length)}{' '}
            shown)
          </summary>
          <ul>
            {sync.failures.map((failure) => (
              <li key={`${failure.stage}-${failure.entityId}`}>
                <strong>{failure.stage}</strong> <code>{failure.entityId}</code>
                {failure.code ? ` — ${failure.code}` : ''}
                {failure.message ? `: ${failure.message}` : ''}
              </li>
            ))}
          </ul>
        </details>
      ) : null}
    </div>
  )
}

/**
 * The HireHub integration: where the API token goes in, and the Sync button that pushes the site's
 * users, clinicians, jobs and applications across.
 *
 * The token is write-only. It is stored encrypted on the server and no response carries it back,
 * so this screen can only say that one is saved and show its last four characters. Sync stays
 * disabled until a token is saved and the integration is switched on (`canSync` from the API).
 * Pressing it only queues the run; a background worker on the API does the sending, which is why
 * progress is polled rather than awaited.
 *
 * Site admins only. The route is guarded by `AdminLayout`, but the API is what refuses anyone else.
 */
export function AdminHirehubTab() {
  const token = useToken()

  const [connection, setConnection] = useState<HirehubConnection | undefined>(undefined)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [syncs, setSyncs] = useState<HirehubSync[]>([])

  const saveWork = useCallback(
    (model: { apiToken?: string; isEnabled: boolean }) => saveHirehubConnection(token!, model),
    [token],
  )
  const removeWork = useCallback(() => removeHirehubToken(token!), [token])
  const testWork = useCallback(() => testHirehubConnection(token!), [token])
  const startWork = useCallback((fullSync: boolean) => startHirehubSync(token!, fullSync), [token])
  const save = useAction(saveWork)
  const remove = useAction(removeWork)
  const test = useAction(testWork)
  const start = useAction(startWork)

  const [apiToken, setApiToken] = useState('')
  // True after "Change token" is pressed: the only way to type into the field once a token exists.
  const [changing, setChanging] = useState(false)
  const [enabledDraft, setEnabledDraft] = useState<boolean | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [confirmRemove, setConfirmRemove] = useState(false)
  const [confirmSync, setConfirmSync] = useState(false)
  const [fullSync, setFullSync] = useState(false)

  // Stable callbacks: the dialog re-focuses its Cancel button whenever `onCancel` changes identity.
  const closeRemove = useCallback(() => setConfirmRemove(false), [])
  const closeSync = useCallback(() => setConfirmSync(false), [])

  useEffect(() => {
    if (!token) return
    let cancelled = false
    fetchHirehubConnection(token)
      .then((result) => !cancelled && setConnection(result))
      .catch(
        (err: Error) =>
          !cancelled && setLoadError(err.message || 'Loading the HireHub connection failed.'),
      )
    fetchHirehubSyncs(token)
      .then((list) => !cancelled && setSyncs(list))
      .catch(() => {
        // The list is secondary; the connection card shows the failure that matters.
      })
    return () => {
      cancelled = true
    }
  }, [token])

  const latest = syncs[0] ?? null
  const running = isHirehubSyncActive(latest)

  // Poll while the newest sync is queued or running, so the progress bars move; stop when it ends.
  useEffect(() => {
    if (!token || !running) return
    let cancelled = false
    const timer = setInterval(() => {
      fetchHirehubSyncs(token)
        .then((list) => !cancelled && setSyncs(list))
        .catch(() => {
          // A missed poll is harmless; the next one tries again.
        })
    }, POLL_MS)
    return () => {
      cancelled = true
      clearInterval(timer)
    }
  }, [token, running])

  const enabled = enabledDraft ?? connection?.isEnabled ?? true
  const hasToken = connection?.hasToken ?? false
  const enabledChanged = connection !== undefined && enabled !== connection.isEnabled
  // With a token saved the box is locked; it is only typed into while adding the first token or
  // after the admin has explicitly chosen "Change token".
  const editing = !hasToken || changing
  const canSave = editing ? apiToken.trim().length > 0 : enabledChanged
  const canSync = Boolean(connection?.canSync) && !running

  function startChange() {
    setNotice(null)
    test.reset()
    setApiToken('')
    setChanging(true)
    // Wait for the box to be enabled before focusing it.
    setTimeout(() => document.getElementsByName('hirehub-api-token')[0]?.focus(), 0)
  }

  function cancelChange() {
    setApiToken('')
    setChanging(false)
  }

  async function submitSave() {
    setNotice(null)
    test.reset()
    const newToken = editing ? apiToken.trim() : ''
    try {
      const updated = await save.run({ apiToken: newToken || undefined, isEnabled: enabled })
      setConnection(updated)
      setNotice(
        newToken
          ? changing
            ? 'The token was changed.'
            : 'The token was saved.'
          : 'The setting was saved.',
      )
      setApiToken('')
      setChanging(false)
      setEnabledDraft(null)
    } catch {
      // Shown from the action's own error state.
    }
  }

  async function submitRemove() {
    setConfirmRemove(false)
    setNotice(null)
    test.reset()
    try {
      setConnection(await remove.run())
      setApiToken('')
      setChanging(false)
      setNotice('The token was removed. Sync is disabled until a new one is saved.')
    } catch {
      // Shown from the action's own error state.
    }
  }

  async function submitSync() {
    setConfirmSync(false)
    setNotice(null)
    try {
      await start.run(fullSync)
      setSyncs(await fetchHirehubSyncs(token!))
    } catch {
      // Shown from the action's own error state (a failed refresh just leaves the old list).
    }
  }

  const actionError = save.error ?? remove.error

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>HireHub</h1>
          <p>
            Where the site&apos;s HireHub API token lives, and the button that sends everything
            across.
          </p>
        </div>
      </div>

      <div className="admin-hirehub">
        <section className="card">
          <div className="card-head">
            <h2>Connection</h2>
          </div>
          <div className="card-body stack">
            {loadError ? <Notice tone="error">{loadError}</Notice> : null}

            {!connection && !loadError ? (
              <SkeletonLines count={3} />
            ) : connection ? (
              <>
                <p className="admin-token-status" role="status">
                  <Icon name={hasToken ? 'check' : 'info'} size={16} />
                  <span>{tokenStatusText(connection)}</span>
                </p>

                {actionError ? <Notice tone="error">{actionError}</Notice> : null}
                {notice ? <Notice tone="success">{notice}</Notice> : null}

                <form
                  className="stack"
                  onSubmit={(event) => {
                    event.preventDefault()
                    void submitSave()
                  }}
                >
                  <Field
                    label="HireHub API token"
                    hint={
                      !hasToken
                        ? 'Create an integration token in HireHub and paste it here. It is stored encrypted and is never shown again.'
                        : changing
                          ? 'Paste the new token. It replaces the saved one when you press Save new token.'
                          : 'A token is saved and locked. Use Change token to replace it, or Remove token to delete it.'
                    }
                  >
                    <TextInput
                      type="password"
                      name="hirehub-api-token"
                      // Locked: show a mask, never the token (the server never sends it back).
                      value={editing ? apiToken : '••••••••••••••••'}
                      maxLength={400}
                      autoComplete="new-password"
                      spellCheck={false}
                      placeholder={changing ? 'Paste the new token here' : 'Paste the token here'}
                      disabled={!editing || save.pending}
                      onChange={(event) => setApiToken(event.target.value)}
                    />
                  </Field>
                  <label className="checkbox">
                    <input
                      type="checkbox"
                      checked={enabled}
                      disabled={save.pending}
                      onChange={(event) => setEnabledDraft(event.target.checked)}
                    />
                    <span>
                      Integration switched on (turn off to stop all sending without removing the
                      token)
                    </span>
                  </label>
                  <div className="form-actions">
                    {editing ? (
                      <>
                        {changing ? (
                          <button
                            type="button"
                            className="btn btn-ghost"
                            disabled={save.pending}
                            onClick={cancelChange}
                          >
                            Cancel
                          </button>
                        ) : null}
                        <button
                          type="submit"
                          className="btn btn-primary"
                          disabled={!canSave || save.pending}
                        >
                          {save.pending ? 'Saving…' : changing ? 'Save new token' : 'Save token'}
                        </button>
                      </>
                    ) : (
                      <>
                        {connection.tokenSource === 'Stored' ? (
                          <button
                            type="button"
                            className="btn btn-ghost"
                            disabled={remove.pending}
                            onClick={() => setConfirmRemove(true)}
                          >
                            Remove token
                          </button>
                        ) : null}
                        <button
                          type="button"
                          className="btn btn-outline"
                          disabled={test.pending}
                          onClick={() => {
                            setNotice(null)
                            void test.run().catch(() => {
                              // Shown from the action's own error state.
                            })
                          }}
                        >
                          <Icon name="refresh" size={15} />{' '}
                          {test.pending ? 'Testing…' : 'Test connection'}
                        </button>
                        {enabledChanged ? (
                          <button type="submit" className="btn btn-primary" disabled={save.pending}>
                            {save.pending ? 'Saving…' : 'Save setting'}
                          </button>
                        ) : null}
                        <button
                          type="button"
                          className="btn btn-primary"
                          disabled={save.pending}
                          onClick={startChange}
                        >
                          Change token
                        </button>
                      </>
                    )}
                  </div>
                </form>

                {test.data ? (
                  <Notice tone={test.data.succeeded ? 'success' : 'error'}>
                    {testResultText(test.data)}
                  </Notice>
                ) : null}
                {test.error ? <Notice tone="error">{test.error}</Notice> : null}
                <p className="small muted">Sends to {connection.baseUrl}.</p>
              </>
            ) : null}
          </div>
        </section>

        <section className="card">
          <div className="card-head">
            <h2>Sync to HireHub</h2>
          </div>
          <div className="card-body stack">
            <p className="small muted">
              Sends the site&apos;s <strong>users</strong>, then <strong>clinicians</strong>,{' '}
              <strong>jobs</strong> and <strong>applications</strong>, in that order, so everything
              points at something HireHub already has. Records already sent are updated, not
              duplicated. Draft jobs and seats that have not accepted their invitation are not sent.
              Once one sync has finished cleanly, the server also sends later changes by itself at
              the interval it is configured with (runs it starts are marked automatic).
            </p>
            <Notice tone="warn">
              HireHub emails every <em>new</em> user a link to set a password. Check the seat list
              first: demo or test addresses will receive real email.
            </Notice>

            {start.error ? <Notice tone="error">{start.error}</Notice> : null}

            <div className="admin-sync-action">
              <button
                type="button"
                className="btn btn-primary"
                disabled={!canSync || start.pending}
                aria-describedby="hirehub-sync-why"
                onClick={() => setConfirmSync(true)}
              >
                <Icon name="refresh" size={15} />{' '}
                {start.pending ? 'Starting…' : running ? 'Sync in progress…' : 'Sync'}
              </button>
              <span id="hirehub-sync-why" className="field-hint">
                {syncDisabledReason(connection, running)}
              </span>
            </div>

            {latest ? (
              <>
                <h3 className="admin-subhead">{running ? 'Current sync' : 'Latest sync'}</h3>
                <SyncProgress sync={latest} />
              </>
            ) : (
              <p className="small muted">Nothing has been synced yet.</p>
            )}

            {syncs.length > 1 ? (
              <>
                <h3 className="admin-subhead">Earlier syncs</h3>
                <ul className="admin-history">
                  {syncs.slice(1).map((sync) => {
                    const took = runElapsedMs(sync, false, 0)
                    return (
                      <li key={sync.id}>
                        <SyncStatusBadge status={sync.status} />
                        <span>
                          {formatDateTime(sync.requestedTimestamp)}
                          {sync.requestedBy ? ` · ${sync.requestedBy}` : ' · automatic'}
                          {' · '}
                          {sync.since ? 'changes only' : 'everything'}
                          {' · '}
                          {took === null ? '' : `took ${formatElapsed(took)} · `}
                          {formatNumber(
                            sync.users.created +
                              sync.candidates.created +
                              sync.jobs.created +
                              sync.applications.created,
                          )}{' '}
                          new
                          {sync.message ? ` · ${sync.message}` : ''}
                        </span>
                      </li>
                    )
                  })}
                </ul>
              </>
            ) : null}
          </div>
        </section>
      </div>

      <ConfirmDialog
        open={confirmRemove}
        title="Remove the HireHub token?"
        text="Nothing is sent to HireHub until a token is saved again. Records already there are untouched."
        confirmLabel="Remove token"
        busyLabel="Removing…"
        busy={remove.pending}
        onConfirm={() => void submitRemove()}
        onCancel={closeRemove}
      />

      <ConfirmDialog
        open={confirmSync}
        title="Start the HireHub sync?"
        text="This sends the site's users, clinicians, jobs and applications to HireHub. It runs in the background and can take several minutes on a large catalog. HireHub will email a set-password link to each user it has not seen before."
        confirmLabel="Start sync"
        busyLabel="Starting…"
        tone="primary"
        busy={start.pending}
        onConfirm={() => void submitSync()}
        onCancel={closeSync}
      >
        <label className="checkbox admin-dialog-option">
          <input
            type="checkbox"
            checked={fullSync}
            onChange={(event) => setFullSync(event.target.checked)}
          />
          <span>Send everything again, not just what changed since the last clean sync</span>
        </label>
      </ConfirmDialog>
    </div>
  )
}
