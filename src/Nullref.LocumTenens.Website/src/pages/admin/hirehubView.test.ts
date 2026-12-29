import { describe, expect, it } from 'vitest'
import type { HirehubConnection, HirehubSync, HirehubSyncStage } from '../../lib/types'
import {
  processed,
  runElapsedMs,
  stageSummary,
  stageTime,
  syncDisabledReason,
  testResultText,
  tokenStatusText,
} from './hirehubView'

const connection = (overrides: Partial<HirehubConnection> = {}): HirehubConnection => ({
  tokenSource: 'None',
  hasToken: false,
  tokenHint: null,
  tokenSavedTimestamp: null,
  isEnabled: true,
  canSync: false,
  baseUrl: 'https://integration.hirehub.cc',
  ...overrides,
})

const stage = (overrides: Partial<HirehubSyncStage> = {}): HirehubSyncStage => ({
  started: false,
  finished: false,
  planned: 0,
  created: 0,
  updated: 0,
  unchanged: 0,
  skipped: 0,
  failed: 0,
  invitesSent: 0,
  resumesUploaded: 0,
  ...overrides,
})

const sync = (overrides: Partial<HirehubSync> = {}): HirehubSync => ({
  id: '11111111-1111-1111-1111-111111111111',
  status: 'Completed',
  requestedBy: 'Ada Admin',
  since: null,
  requestedTimestamp: '2026-10-01T10:00:00Z',
  startedTimestamp: '2026-10-01T10:00:05Z',
  finishedTimestamp: '2026-10-01T10:05:00Z',
  stage: null,
  message: null,
  users: stage({ started: true, finished: true, planned: 4, created: 4 }),
  candidates: stage({ started: true, finished: true, planned: 10, created: 9, unchanged: 1 }),
  jobs: stage({ started: true, finished: true, planned: 6, created: 6 }),
  applications: stage({ started: true, finished: true, planned: 3, created: 3 }),
  failures: [],
  ...overrides,
})

const saved = connection({
  tokenSource: 'Stored',
  hasToken: true,
  tokenHint: '3456',
  tokenSavedTimestamp: '2026-10-01T09:00:00Z',
  canSync: true,
})

describe('syncDisabledReason', () => {
  it('says to save a token until one is saved', () => {
    expect(syncDisabledReason(connection(), false)).toBe(
      'Save an API token above to enable syncing.',
    )
  })

  it('says the integration is off when a token is saved but the switch is off', () => {
    expect(syncDisabledReason({ ...saved, isEnabled: false }, false)).toBe(
      'The integration is switched off.',
    )
  })

  it('says a run is in progress while one is queued or running', () => {
    expect(syncDisabledReason(saved, true)).toBe('A sync is already queued or running.')
  })

  it('has nothing to say when Sync is available, or before the connection loads', () => {
    expect(syncDisabledReason(saved, false)).toBe('')
    expect(syncDisabledReason(undefined, false)).toBe('')
  })
})

describe('tokenStatusText', () => {
  it('shows only the last four characters of a stored token', () => {
    expect(tokenStatusText(saved)).toMatch(/^A token ending in 3456 is saved \(.+\)\.$/)
  })

  it('says when the token comes from server configuration', () => {
    expect(tokenStatusText(connection({ tokenSource: 'Configuration', hasToken: true }))).toMatch(
      /supplied by the server/,
    )
  })

  it('says when there is no token, and is empty before the connection loads', () => {
    expect(tokenStatusText(connection())).toBe('No token is saved yet.')
    expect(tokenStatusText(undefined)).toBe('')
  })
})

describe('testResultText', () => {
  it('names the client and token on success', () => {
    expect(
      testResultText({
        succeeded: true,
        clientName: 'Locum Tenens',
        tokenName: 'site-sync',
        tokenExpiresAt: null,
      }),
    ).toBe('Connected as Locum Tenens (token “site-sync”).')
  })

  it('gives HireHub’s message on failure, or a plain one', () => {
    expect(testResultText({ succeeded: false, message: 'Token revoked.' })).toBe('Token revoked.')
    expect(testResultText({ succeeded: false })).toBe('HireHub did not accept the token.')
  })
})

describe('stageSummary and processed', () => {
  it('says a stage has not been reached until it starts', () => {
    expect(stageSummary(stage())).toBe('Not reached')
  })

  it('lists the outcomes, and only mentions skipped and refused records when there are some', () => {
    const s = stage({ started: true, created: 9, updated: 2, unchanged: 1 })
    expect(stageSummary(s)).toBe('9 new · 2 updated · 1 unchanged')
    expect(stageSummary({ ...s, skipped: 3, failed: 1 })).toBe(
      '9 new · 2 updated · 1 unchanged · 3 skipped · 1 refused',
    )
    expect(processed({ ...s, skipped: 3, failed: 1 })).toBe(16)
  })
})

describe('run and stage timing', () => {
  it('gives the total time once a sync is done (10:00:05 to 10:05:00)', () => {
    expect(runElapsedMs(sync(), false, 0)).toBe(295_000)
  })

  it('has no time before the run starts', () => {
    expect(runElapsedMs(sync({ startedTimestamp: null }), true, Date.now())).toBeNull()
  })

  it('ticks while the run is going', () => {
    const running = sync({ status: 'Running', finishedTimestamp: null })
    const now = Date.parse('2026-10-01T10:00:25Z')
    expect(runElapsedMs(running, true, now)).toBe(20_000)
  })

  it('gives a finished stage its length', () => {
    const users = stage({
      started: true,
      finished: true,
      planned: 4,
      created: 4,
      startedTimestamp: '2026-10-01T10:00:05Z',
      finishedTimestamp: '2026-10-01T10:00:35Z',
    })
    expect(stageTime(users, sync(), false, 0)).toBe('30s')
  })

  it('estimates the running stage from its pace (25 of 100 after 20s is about 1m 20s)', () => {
    const users = stage({
      started: true,
      planned: 100,
      created: 25,
      startedTimestamp: '2026-10-01T10:00:05Z',
    })
    const running = sync({ status: 'Running', finishedTimestamp: null, users })
    const now = Date.parse('2026-10-01T10:00:25Z')
    expect(stageTime(users, running, true, now)).toBe('20s of ~1m 20s')
  })

  it('does not estimate in the first seconds, when the pace is noise', () => {
    const users = stage({
      started: true,
      planned: 100,
      created: 1,
      startedTimestamp: '2026-10-01T10:00:05Z',
    })
    const running = sync({ status: 'Running', finishedTimestamp: null, users })
    const now = Date.parse('2026-10-01T10:00:07Z')
    expect(stageTime(users, running, true, now)).toBe('2s')
  })

  it('has no time for a stage that never started', () => {
    expect(stageTime(stage(), sync(), false, 0)).toBeNull()
  })
})
