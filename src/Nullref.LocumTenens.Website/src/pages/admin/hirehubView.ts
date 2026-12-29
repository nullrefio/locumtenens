import type {
  HirehubConnection,
  HirehubConnectionTest,
  HirehubSync,
  HirehubSyncStage,
  HirehubSyncStatus,
} from '../../lib/types'
import {
  formatDateTime,
  formatElapsed,
  formatNumber,
  formatRelative,
  formatTime,
  parseApiDate,
} from '../../lib/format'

/*
 * The wording and arithmetic behind the HireHub tab, kept out of the component so they can be
 * tested without rendering it (this project has no DOM test environment).
 */

/** How each sync status reads, and which `.status-*` color carries it. */
export const STATUS_COPY: Record<HirehubSyncStatus, { label: string; badge: string }> = {
  Queued: { label: 'Waiting to start', badge: 'status-reviewed' },
  Running: { label: 'Running', badge: 'status-new' },
  Completed: { label: 'Finished', badge: 'status-hired' },
  CompletedWithErrors: { label: 'Finished with errors', badge: 'status-interviewing' },
  Aborted: { label: 'Stopped', badge: 'status-withdrawn' },
  Failed: { label: 'Failed', badge: 'status-withdrawn' },
}

/** The four stages, in the order the worker sends them, so everything points at something HireHub has. */
export const STAGES: { key: 'users' | 'candidates' | 'jobs' | 'applications'; label: string }[] = [
  { key: 'users', label: 'Users' },
  // The API's stage is still called `candidates` (the model is shared with the sibling site).
  { key: 'candidates', label: 'Clinicians' },
  { key: 'jobs', label: 'Jobs' },
  { key: 'applications', label: 'Applications' },
]

/** Records a stage has dealt with, whatever the outcome. */
export function processed(stage: HirehubSyncStage): number {
  return stage.created + stage.updated + stage.unchanged + stage.skipped + stage.failed
}

export function stageSummary(stage: HirehubSyncStage): string {
  if (!stage.started) return 'Not reached'
  const parts = [
    `${formatNumber(stage.created)} new`,
    `${formatNumber(stage.updated)} updated`,
    `${formatNumber(stage.unchanged)} unchanged`,
  ]
  if (stage.skipped) parts.push(`${formatNumber(stage.skipped)} skipped`)
  if (stage.failed) parts.push(`${formatNumber(stage.failed)} refused`)
  return parts.join(' · ')
}

/** "Today, 9:41:07 PM" — the day in words, then the time. */
export function whenText(iso: string): string {
  return `${formatRelative(iso)}, ${formatTime(iso)}`
}

/** Milliseconds the whole run has taken (so far, while it is going); null before it starts. */
export function runElapsedMs(sync: HirehubSync, active: boolean, now: number): number | null {
  const start = parseApiDate(sync.startedTimestamp)
  if (!start) return null
  const end = parseApiDate(sync.finishedTimestamp)?.getTime() ?? (active ? now : null)
  return end === null ? null : Math.max(0, end - start.getTime())
}

/**
 * How long a stage has taken. Once it is done that is just the length; while it is the one running,
 * and some records are through, it also says how long it is likely to take in all ("12s of ~30s"),
 * extrapolated from the pace so far (the worker is paced, so the rate is steady).
 */
export function stageTime(
  stage: HirehubSyncStage,
  sync: HirehubSync,
  active: boolean,
  now: number,
): string | null {
  const start = parseApiDate(stage.startedTimestamp)
  if (!start) return null
  const finished = parseApiDate(stage.finishedTimestamp)
  const end =
    finished?.getTime() ?? (active ? now : parseApiDate(sync.finishedTimestamp)?.getTime())
  if (end === undefined) return null
  const elapsed = Math.max(0, end - start.getTime())
  if (finished || !active) return formatElapsed(elapsed)

  const done = processed(stage)
  if (done > 0 && stage.planned > done && elapsed >= 3000) {
    return `${formatElapsed(elapsed)} of ~${formatElapsed((elapsed * stage.planned) / done)}`
  }
  return formatElapsed(elapsed)
}

/** The line above the token box: whether a token exists, where it came from, its last four characters. */
export function tokenStatusText(connection: HirehubConnection | undefined): string {
  if (!connection) return ''
  if (connection.tokenSource === 'Stored') {
    return `A token ending in ${connection.tokenHint ?? '····'} is saved${
      connection.tokenSavedTimestamp ? ` (${formatDateTime(connection.tokenSavedTimestamp)})` : ''
    }.`
  }
  if (connection.tokenSource === 'Configuration') {
    return 'A token is supplied by the server’s configuration. Saving one here replaces it.'
  }
  return 'No token is saved yet.'
}

/** Why the Sync button is off, or '' when it is on (or the connection has not loaded yet). */
export function syncDisabledReason(
  connection: HirehubConnection | undefined,
  running: boolean,
): string {
  if (!connection) return ''
  if (!connection.hasToken) return 'Save an API token above to enable syncing.'
  if (!connection.isEnabled) return 'The integration is switched off.'
  if (running) return 'A sync is already queued or running.'
  return ''
}

/** The result of "Test connection", as one sentence. */
export function testResultText(test: HirehubConnectionTest): string {
  if (!test.succeeded) return test.message ?? 'HireHub did not accept the token.'
  return `Connected as ${test.clientName ?? 'your HireHub client'}${
    test.tokenName ? ` (token “${test.tokenName}”)` : ''
  }${test.tokenExpiresAt ? `, expires ${formatDateTime(test.tokenExpiresAt)}` : ''}.`
}
