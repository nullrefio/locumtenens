import type {
  CompactKind,
  CompactMemberStatus,
  LicensePath,
  LicenseStateResult,
  LicensureCompact,
  StateLicensingRequirement,
} from './api'

/**
 * Pure helpers for the License Planner: the wording of each path, the map colour mapping and the
 * small formatters. No React and no fetching, so Vitest covers all of it without a DOM.
 *
 * The wording is derived from the *kind* of path, never from the compact's name, because the
 * kinds mean different things: a multistate license is a license, a privilege is not, and an
 * expedited route (IMLC) is a faster application for a separate license. An expedited route must
 * never read as "already licensed".
 */

/** Best path first, the order the API ranks them in; the legend and the summary use it. */
export const PATH_ORDER: LicensePath[] = [
  'AlreadyLicensed',
  'CoveredByMultistate',
  'CompactPrivilege',
  'CompactExpedited',
  'StandardApplication',
  'NotAvailable',
]

export type PathTone = 'green' | 'blue' | 'amber' | 'neutral'

const PATH_TONE: Record<LicensePath, PathTone> = {
  AlreadyLicensed: 'green',
  CoveredByMultistate: 'green',
  CompactPrivilege: 'blue',
  CompactExpedited: 'amber',
  StandardApplication: 'neutral',
  NotAvailable: 'neutral',
}

/** The `Chip` tone for a path. A route that is not yet a license is never green. */
export function pathTone(path: LicensePath): PathTone {
  return PATH_TONE[path]
}

const PATH_LABEL: Record<LicensePath, string> = {
  AlreadyLicensed: 'Licensed',
  CoveredByMultistate: 'Covered by compact license',
  CompactPrivilege: 'Practice privilege',
  CompactExpedited: 'Faster application',
  StandardApplication: 'Apply to the board',
  NotAvailable: 'No information',
}

export function pathLabel(path: LicensePath): string {
  return PATH_LABEL[path]
}

/** A one-character mark drawn on the map tile, so the map never relies on colour alone. */
const PATH_GLYPH: Record<LicensePath, string> = {
  AlreadyLicensed: '✓',
  CoveredByMultistate: 'M',
  CompactPrivilege: 'P',
  CompactExpedited: 'E',
  StandardApplication: 'A',
  NotAvailable: '–',
}

export function pathGlyph(path: LicensePath): string {
  return PATH_GLYPH[path]
}

/**
 * The CSS class that colours a map tile (see `.lp-*` in index.css, which map each one to design
 * tokens). A standard application that a compact could speed up, if the home state were a
 * member, gets its own class so it reads as "maybe" rather than as plain "apply".
 */
export function pathMapClass(path: LicensePath, possibleIfHomeStateIsMember = false): string {
  if (path === 'StandardApplication' && possibleIfHomeStateIsMember) return 'lp-possible'
  switch (path) {
    case 'AlreadyLicensed':
      return 'lp-already'
    case 'CoveredByMultistate':
      return 'lp-multistate'
    case 'CompactPrivilege':
      return 'lp-privilege'
    case 'CompactExpedited':
      return 'lp-expedited'
    case 'StandardApplication':
      return 'lp-standard'
    default:
      return 'lp-none'
  }
}

/* ------------------------------------------------------------------ legend */

export const PATH_LEGEND: { path: LicensePath; label: string; text: string }[] = [
  {
    path: 'AlreadyLicensed',
    label: PATH_LABEL.AlreadyLicensed,
    text: 'You hold an active, unexpired license in this state for this credential.',
  },
  {
    path: 'CoveredByMultistate',
    label: PATH_LABEL.CoveredByMultistate,
    text: 'Your multistate license from your home state is valid here. No new application.',
  },
  {
    path: 'CompactPrivilege',
    label: PATH_LABEL.CompactPrivilege,
    text:
      'You may practise here under your home-state license through a compact. It is a privilege, not a ' +
      'full license, and often has limits such as telehealth only or a number of days.',
  },
  {
    path: 'CompactExpedited',
    label: PATH_LABEL.CompactExpedited,
    text:
      'A compact speeds up the application. You still apply for, pay for and receive a separate license ' +
      'in this state. You are not licensed there yet.',
  },
  {
    path: 'StandardApplication',
    label: PATH_LABEL.StandardApplication,
    text: 'No shortcut applies. Apply to the state board directly. A dashed outline means a compact might help if your home state is a member.',
  },
  {
    path: 'NotAvailable',
    label: PATH_LABEL.NotAvailable,
    text: 'This credential is not licensed there, or we have no information. Check with the board.',
  },
]

/* ----------------------------------------------------------------- numbers */

/** True for a number worth showing. Zero, negative and missing all mean "not recorded". */
function usable(n: number | null | undefined): n is number {
  return typeof n === 'number' && Number.isFinite(n) && n > 0
}

/** "$450", "$1,250.50"; null when the fee is missing or not positive. Never "$0". */
export function formatFee(fee: number | null | undefined): string | null {
  if (!usable(fee)) return null
  const whole = Number.isInteger(fee)
  return fee.toLocaleString('en-US', {
    style: 'currency',
    currency: 'USD',
    minimumFractionDigits: whole ? 0 : 2,
    maximumFractionDigits: 2,
  })
}

/** "30–60 days", "about 45 days", "up to 60 days"; null when nothing usable is recorded. */
export function formatTypicalDays(
  low: number | null | undefined,
  high: number | null | undefined,
): string | null {
  const lo = usable(low) ? low : null
  const hi = usable(high) ? high : null
  if (lo != null && hi != null) {
    if (lo === hi) return `about ${lo} ${lo === 1 ? 'day' : 'days'}`
    const [a, b] = lo < hi ? [lo, hi] : [hi, lo]
    return `${a}–${b} days`
  }
  if (lo != null) return `at least ${lo} ${lo === 1 ? 'day' : 'days'}`
  if (hi != null) return `up to ${hi} ${hi === 1 ? 'day' : 'days'}`
  return null
}

const MONTHS = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
]

/** "March 3, 2026" from `yyyy-MM-dd` with no time-zone shift; null when it is not a date. */
export function formatAsOf(date: string | null | undefined): string | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(date ?? '')
  if (!match) return null
  const month = MONTHS[Number(match[2]) - 1]
  if (!month) return null
  return `${month} ${Number(match[3])}, ${match[1]}`
}

/** The oldest of several `yyyy-MM-dd` dates, since a page is only as fresh as its oldest row. */
export function oldestAsOf(dates: (string | null | undefined)[]): string | null {
  const valid = dates.filter((d): d is string => /^\d{4}-\d{2}-\d{2}/.test(d ?? '')).map((d) => d.slice(0, 10))
  if (valid.length === 0) return null
  return valid.reduce((a, b) => (a <= b ? a : b))
}

/* --------------------------------------------------------- compact status */

/** Only an `Issuing` member is a route. Enacted and Implementing are "coming"; Withdrawn is gone. */
export function isUsableRoute(status: CompactMemberStatus): boolean {
  return status === 'Issuing'
}

export function memberStatusLabel(status: CompactMemberStatus): string {
  switch (status) {
    case 'Issuing':
      return 'Issuing'
    case 'Implementing':
      return 'Coming: being put into operation'
    case 'Enacted':
      return 'Coming: passed into law'
    default:
      return 'Withdrawn'
  }
}

export function memberStatusTone(status: CompactMemberStatus): 'green' | 'amber' | 'neutral' {
  if (status === 'Issuing') return 'green'
  if (status === 'Withdrawn') return 'neutral'
  return 'amber'
}

export function memberStatusNote(status: CompactMemberStatus): string | null {
  if (status === 'Enacted' || status === 'Implementing') {
    return 'Not issuing yet, so it does not count as a route.'
  }
  if (status === 'Withdrawn') return 'This state has left the compact.'
  return null
}

export function compactKindLabel(kind: CompactKind): string {
  switch (kind) {
    case 'MultistateLicense':
      return 'Multistate license'
    case 'ExpeditedLicense':
      return 'Expedited license'
    default:
      return 'Practice privilege'
  }
}

export function compactKindExplainer(kind: CompactKind): string {
  switch (kind) {
    case 'MultistateLicense':
      return 'One license from your home state is valid in every issuing member state.'
    case 'ExpeditedLicense':
      return 'A faster route to a full license in each member state. You still hold one license per state.'
    default:
      return 'Practice in member states under your home-state license, often with limits such as telehealth only or a number of days.'
  }
}

/** Members grouped by whether they count as routes today. */
export function splitMembers(compact: Pick<LicensureCompact, 'members'>) {
  return {
    issuing: compact.members.filter((m) => m.status === 'Issuing'),
    coming: compact.members.filter((m) => m.status === 'Enacted' || m.status === 'Implementing'),
    withdrawn: compact.members.filter((m) => m.status === 'Withdrawn'),
  }
}

/* ------------------------------------------------------------ path wording */

export interface PathDescription {
  headline: string
  detail: string
}

/**
 * Plain-words headline and detail for one state's result. Everything comes from the path kind
 * plus the compact's name and notes when the API sent them; nothing is invented.
 */
export function describePath(result: Pick<
  LicenseStateResult,
  'path' | 'stateName' | 'compactName' | 'compactCode' | 'compactNotes' | 'possibleIfHomeStateIsMember' | 'requirement'
>): PathDescription {
  const compact = result.compactName ?? result.compactCode ?? 'a compact'
  const state = result.stateName
  const notes = result.compactNotes ? ` Limits: ${result.compactNotes}` : ''

  switch (result.path) {
    case 'AlreadyLicensed':
      return { headline: `Licensed in ${state}`, detail: 'You hold an active license here.' }
    case 'CoveredByMultistate':
      return {
        headline: `Covered in ${state}`,
        detail: `Your multistate license from your home state is valid here through ${compact}.`,
      }
    case 'CompactPrivilege':
      return {
        headline: `Practice privilege in ${state}`,
        detail: `${compact} lets you practise here under your home-state license. This is a privilege, not a ${state} license.${notes}`,
      }
    case 'CompactExpedited': {
      const days = formatTypicalDays(
        result.requirement?.typicalProcessingDaysLow,
        result.requirement?.typicalProcessingDaysHigh,
      )
      return {
        headline: `Faster route to a ${state} license`,
        detail:
          `${compact} speeds up the application, but you still apply for a separate ${state} license` +
          `${days ? `, typically ${days}` : ''}. You are not licensed there until it is issued.`,
      }
    }
    case 'StandardApplication':
      return {
        headline: `Apply to the ${state} board`,
        detail: result.possibleIfHomeStateIsMember
          ? `${compact} could make this faster if your home state is a member. Choose your home state to check.`
          : 'No compact route applies to you here, so this is a standard application.',
      }
    default:
      return {
        headline: `No information for ${state}`,
        detail: 'This credential is not licensed there, or we do not have data yet. Check with the state board.',
      }
  }
}

/**
 * The sentence on a job page for the signed-in clinician's path to that job's state. Null when
 * there is nothing honest to say (signed out, no data). The expedited sentence carries the
 * processing days only when the requirement row has them.
 */
export function jobPathText(
  path: LicensePath | null | undefined,
  stateName: string,
  extra?: {
    compactCode?: string | null
    requirement?: Pick<StateLicensingRequirement, 'typicalProcessingDaysLow' | 'typicalProcessingDaysHigh'> | null
  },
): string | null {
  switch (path) {
    case 'AlreadyLicensed':
      return "You're licensed here"
    case 'CoveredByMultistate':
      return 'Your compact license covers this state'
    case 'CompactPrivilege':
      return `Your home-state license gives you a practice privilege in ${stateName}${extra?.compactCode ? ` through ${extra.compactCode}` : ''}`
    case 'CompactExpedited': {
      const days = formatTypicalDays(
        extra?.requirement?.typicalProcessingDaysLow,
        extra?.requirement?.typicalProcessingDaysHigh,
      )
      return `Eligible through ${extra?.compactCode ?? 'a compact'}${days ? `, typically ${days}` : ''}`
    }
    case 'StandardApplication':
      return `Needs a ${stateName} license`
    default:
      return null
  }
}

/** Reads the path the API attached to a job, whether or not the generated type has the field yet. */
export function licensePathOf(job: object): LicensePath | null {
  const value = (job as { licensePathForCaller?: LicensePath | null }).licensePathForCaller
  return value ?? null
}

/** Counts results by path, for the summary line above the map. */
export function countByPath(results: Pick<LicenseStateResult, 'path'>[]): Record<LicensePath, number> {
  const counts = Object.fromEntries(PATH_ORDER.map((p) => [p, 0])) as Record<LicensePath, number>
  for (const r of results) counts[r.path] += 1
  return counts
}

/* ------------------------------------------------------------------ JSON-LD */

/**
 * schema.org structured data for a state-requirement page, built only from what the API sent.
 * Any field that is missing is left out rather than guessed.
 */
export function requirementJsonLd(input: {
  url: string
  disciplineName: string
  stateName: string
  requirement: StateLicensingRequirement
}) {
  const { requirement: r } = input
  const name = `${input.disciplineName} license in ${input.stateName}`
  const fee = r.applicationFeeUsd
  const service: Record<string, unknown> = {
    '@type': 'GovernmentService',
    name,
    serviceType: 'Professional licensure',
    areaServed: { '@type': 'State', name: input.stateName },
    provider: { '@type': 'GovernmentOrganization', name: r.boardName, url: r.boardUrl },
  }
  if (usable(fee)) {
    service.offers = { '@type': 'Offer', price: String(fee), priceCurrency: 'USD' }
  }
  const page: Record<string, unknown> = {
    '@context': 'https://schema.org',
    '@type': 'WebPage',
    name,
    url: input.url,
    mainEntity: service,
  }
  if (/^\d{4}-\d{2}-\d{2}/.test(r.asOfDate)) page.dateModified = r.asOfDate.slice(0, 10)
  return page
}
