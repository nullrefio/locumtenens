import type { ApplicationStatus, CompUnit, JobListItem } from './types'

const UNIT_SUFFIX: Record<CompUnit, string> = {
  Hour: '/hr',
  Day: '/day',
  Week: '/wk',
  Year: '/yr',
}

const UNIT_LABEL: Record<CompUnit, string> = {
  Hour: 'Hourly rate',
  Day: 'Daily rate',
  Week: 'Weekly rate',
  Year: 'Annual salary',
}

/**
 * Compensation is stored as a number plus a unit, never as a preformatted string,
 * so the display text is built here. Never assume a unit: a $350/hr contract
 * rendered as "$350/wk" is the single most damaging bug this kind of site can
 * ship, and it is invisible in every test that does not read the label.
 */
export function formatPay(value: number, unit: CompUnit, valueMax?: number | null): string {
  const suffix = UNIT_SUFFIX[unit]
  if (valueMax && valueMax > value) {
    return `$${compact(value)} – $${compact(valueMax)}${suffix}`
  }
  return `$${compact(value)}${suffix}`
}

export function payUnitLabel(unit: CompUnit): string {
  return UNIT_LABEL[unit]
}

function compact(value: number): string {
  return Math.round(value).toLocaleString('en-US')
}

export function formatNumber(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) return '—'
  return value.toLocaleString('en-US')
}

/**
 * The API serializes NodaTime values as ISO-8601 with no zone marker, but they are
 * UTC. Re-anchoring before parsing is what stops "applied 2 days ago" drifting by
 * the viewer's offset.
 */
export function parseApiDate(iso: string | null | undefined): Date | null {
  if (!iso) return null
  const withZone = /(Z|[+-]\d{2}:\d{2})$/.test(iso) ? iso : `${iso}Z`
  const d = new Date(withZone)
  return Number.isNaN(d.getTime()) ? null : d
}

export function formatDate(iso: string | null | undefined, fallback = 'Ongoing'): string {
  const d = parseApiDate(iso)
  if (!d) return fallback
  return d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric', timeZone: 'UTC' })
}

export function formatLongDate(iso: string | null | undefined, fallback = 'Ongoing'): string {
  const d = parseApiDate(iso)
  if (!d) return fallback
  return d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric', timeZone: 'UTC' })
}

export function formatRelative(iso: string | null | undefined, fallback = '—'): string {
  const d = parseApiDate(iso)
  if (!d) return fallback
  const days = Math.floor((Date.now() - d.getTime()) / 86_400_000)
  if (days <= 0) return 'Today'
  if (days === 1) return 'Yesterday'
  if (days < 30) return `${days} days ago`
  return formatDate(iso, fallback)
}

/** A date and a clock time — a sync request, a token's expiry. */
export function formatDateTime(iso: string | null | undefined, fallback = '—'): string {
  const d = parseApiDate(iso)
  if (!d) return fallback
  return d.toLocaleString('en-US', {
    month: 'short',
    day: 'numeric',
    year: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  })
}

/** A clock time only, to the second — "9:41:07 PM". */
export function formatTime(iso: string | null | undefined, fallback = '—'): string {
  const d = parseApiDate(iso)
  if (!d) return fallback
  return d.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit', second: '2-digit' })
}

/**
 * A length of time in milliseconds: "45s", "2m 05s", "1h 03m". (`formatDuration` above is a
 * posting's length in weeks, which is why this one is not called that.)
 */
export function formatElapsed(ms: number): string {
  const total = Math.max(0, Math.round(ms / 1000))
  if (total < 60) return `${total}s`
  const minutes = Math.floor(total / 60)
  const seconds = total % 60
  if (minutes < 60) return `${minutes}m ${String(seconds).padStart(2, '0')}s`
  return `${Math.floor(minutes / 60)}h ${String(minutes % 60).padStart(2, '0')}m`
}

export function formatPosted(daysAgo: number): string {
  if (daysAgo <= 0) return 'Posted today'
  if (daysAgo === 1) return 'Posted yesterday'
  if (daysAgo < 7) return `Posted ${daysAgo} days ago`
  if (daysAgo < 14) return 'Posted last week'
  return `Posted ${Math.floor(daysAgo / 7)} weeks ago`
}

export function formatMessageTime(iso: string): string {
  const d = parseApiDate(iso)
  if (!d) return ''
  const now = new Date()
  const sameDay =
    d.getFullYear() === now.getFullYear() && d.getMonth() === now.getMonth() && d.getDate() === now.getDate()
  if (sameDay) return d.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit' })
  const days = Math.floor((now.getTime() - d.getTime()) / 86_400_000)
  if (days < 7) return d.toLocaleDateString('en-US', { weekday: 'short' })
  return d.toLocaleDateString('en-US', { month: 'short', day: 'numeric' })
}

/**
 * A posting's length, or null when it has none.
 *
 * Permanent roles have no duration, and returning the job type here instead
 * would print "Permanent · Permanent" everywhere the caller already shows the
 * type beside it. Null lets the caller drop the segment entirely.
 */
export function formatDuration(job: Pick<JobListItem, 'durationWeeks'>): string | null {
  if (job.durationWeeks <= 0) return null
  if (job.durationWeeks === 1) return '1 week'
  return `${job.durationWeeks} weeks`
}

/**
 * The same fact as formatDuration, but for places that show it on its own.
 *
 * A permanent posting has no length, so the honest label there is the job type.
 * Use this when nothing beside it already names the type; use formatDuration
 * when something does.
 */
export function durationLabel(job: Pick<JobListItem, 'durationWeeks' | 'jobType'>): string {
  return formatDuration(job) ?? job.jobType
}

export function initials(name: string): string {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .map((part) => part[0])
    .slice(0, 2)
    .join('')
    .toUpperCase()
}

export function statusClass(status: ApplicationStatus): string {
  return `status status-${status.toLowerCase()}`
}

/** Reads from the clinician's side. The enum name is the facility's word for it. */
export function statusHeadline(status: ApplicationStatus): string {
  switch (status) {
    case 'New':
      return 'Submitted'
    case 'Reviewed':
      return 'Reviewed by the facility'
    case 'Interviewing':
      return 'Interviewing'
    case 'Offer':
      return 'Offer extended'
    case 'Hired':
      return 'Hired'
  }
}

export function toInputDate(iso: string | null | undefined): string {
  const d = parseApiDate(iso)
  if (!d) return ''
  return d.toISOString().slice(0, 10)
}
