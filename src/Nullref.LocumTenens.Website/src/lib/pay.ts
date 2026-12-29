import { formatPay } from './format'
import type {
  CompUnit,
  Job,
  PayCalculatorInput,
  RateBand,
  RateBenchmark,
  RateBenchmarkLevel,
} from './types'

/**
 * Rate Benchmarks wording, validation and formatting. Pure: no React, no fetch.
 *
 * The rules this file keeps, because the page is only honest if they hold everywhere:
 * - A figure is advertised pay on this site's open postings, never pay received.
 * - A range is always one unit. Nothing here converts between hourly, weekly and annual.
 * - The federal per diem is a reference. It is never added to a calculation.
 * - A missing number is a dash or "not enough data", never a zero.
 */

/** States and territories the federal CONUS per diem does not cover. Mirrors the API. */
export const NON_CONUS_ABBRS: readonly string[] = ['AK', 'HI', 'PR', 'GU', 'VI', 'AS', 'MP']

export function isNonConus(abbr: string | null | undefined): boolean {
  return !!abbr && NON_CONUS_ABBRS.includes(abbr.toUpperCase())
}

/** The same order the search filter uses, and the order the unit picker shows. */
export const PAY_UNITS: readonly CompUnit[] = ['Hour', 'Day', 'Week', 'Year']

const UNIT_NOUN: Record<CompUnit, string> = {
  Hour: 'hourly',
  Day: 'daily',
  Week: 'weekly',
  Year: 'annual',
}

export function payUnitNoun(unit: CompUnit): string {
  return UNIT_NOUN[unit]
}

/* ---------------------------------------------------------------------- money */

/** `$1,234` — whole dollars, for weekly and contract figures. */
export function formatDollars(value: number | null | undefined): string {
  if (value == null || Number.isNaN(value)) return '—'
  return `$${Math.round(value).toLocaleString('en-US')}`
}

/** `$52.50` — cents kept, for an hourly-equivalent where the cents matter. */
export function formatDollarsAndCents(value: number | null | undefined): string {
  if (value == null || Number.isNaN(value)) return '—'
  return `$${value.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`
}

/* ------------------------------------------------------------------ benchmark */

/** `$85 – $110/hr`, or null when the market has no usable range. */
export function formatTypicalRange(b: Pick<RateBenchmark, 'hasData' | 'p25' | 'p75' | 'compUnit'>): string | null {
  if (!b.hasData || b.p25 == null || b.p75 == null) return null
  return formatPay(b.p25, b.compUnit, b.p75)
}

export function formatMedian(b: Pick<RateBenchmark, 'hasData' | 'median' | 'compUnit'>): string | null {
  if (!b.hasData || b.median == null) return null
  return formatPay(b.median, b.compUnit)
}

interface Requested {
  specialty?: string | null
  discipline?: string | null
  state?: string | null
}

/**
 * Says which wider market a figure came from. Null when the market asked for had enough
 * postings — the page then says nothing, because there is nothing to qualify.
 */
export function fallbackNote(
  level: RateBenchmarkLevel | null | undefined,
  requested: Requested,
  b: Pick<RateBenchmark, 'minimumPostings' | 'disciplineName' | 'specialtyName' | 'stateName'>,
): string | null {
  if (!level || level === 'Requested') return null
  const asked = [requested.specialty ?? requested.discipline, requested.state ? `in ${requested.state}` : null]
    .filter(Boolean)
    .join(' ')
  const shown =
    level === 'DisciplineInState'
      ? `all ${b.disciplineName ?? 'same-credential'} postings${b.stateName ? ` in ${b.stateName}` : ''}`
      : `${b.specialtyName ?? requested.specialty ?? 'this specialty'} postings nationwide`
  return `There are fewer than ${b.minimumPostings} postings for ${asked || 'that market'}, so this shows ${shown} instead.`
}

export function formatAsOf(iso: string | null | undefined): string {
  if (!iso) return ''
  const d = new Date(`${iso.slice(0, 10)}T00:00:00Z`)
  if (Number.isNaN(d.getTime())) return ''
  return d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric', timeZone: 'UTC' })
}

/** A short week label for the trend axis: `Oct 6`. */
export function weekLabel(iso: string): string {
  const d = new Date(`${iso.slice(0, 10)}T00:00:00Z`)
  if (Number.isNaN(d.getTime())) return iso
  return d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', timeZone: 'UTC' })
}

/* ----------------------------------------------------------------- rate check */

export function bandLabel(band: RateBand | null | undefined): string {
  switch (band) {
    case 'Low':
      return 'Below the typical range'
    case 'Typical':
      return 'Within the typical range'
    case 'High':
      return 'Above the typical range'
    default:
      return 'Not enough data to compare'
  }
}

export function bandTone(band: RateBand | null | undefined): 'amber' | 'green' | 'blue' | 'neutral' {
  switch (band) {
    case 'Low':
      return 'amber'
    case 'Typical':
      return 'green'
    case 'High':
      return 'blue'
    default:
      return 'neutral'
  }
}

/* ----------------------------------------------------------------- calculator */

export interface CalculatorForm {
  mode: 'hourly' | 'weekly'
  /** The hourly rate, or the weekly taxable figure, as typed. */
  rate: string
  hoursPerWeek: string
  weeks: string
  housing: string
  meals: string
  stateSlug: string
  city: string
}

export const BLANK_CALCULATOR: CalculatorForm = {
  mode: 'hourly',
  rate: '',
  hoursPerWeek: '36',
  weeks: '13',
  housing: '',
  meals: '',
  stateSlug: '',
  city: '',
}

/** An empty box is zero for a stipend and "not given" for everything else. */
function parse(text: string): number | null {
  const cleaned = text.replace(/[$,\s]/g, '')
  if (cleaned === '') return null
  const n = Number(cleaned)
  return Number.isFinite(n) ? n : Number.NaN
}

/**
 * Why the form cannot be sent yet, or null when it can. Mirrors the API's limits so a visitor
 * sees the problem beside the box rather than a 400 after the fact.
 */
export function calculatorIssue(form: CalculatorForm): string | null {
  const rate = parse(form.rate)
  if (rate === null) return null // nothing typed yet: not an error, just not ready
  if (Number.isNaN(rate) || rate <= 0) return 'Enter the rate as a positive number.'
  if (rate > 1_000_000) return 'That rate is larger than the calculator accepts.'

  const hours = parse(form.hoursPerWeek)
  if (hours === null || Number.isNaN(hours) || hours < 1 || hours > 168) return 'Hours per week must be between 1 and 168.'

  const weeks = parse(form.weeks)
  if (weeks === null || Number.isNaN(weeks) || !Number.isInteger(weeks) || weeks < 1 || weeks > 104) {
    return 'Weeks must be a whole number between 1 and 104.'
  }

  for (const [label, text] of [
    ['Housing stipend', form.housing],
    ['Meals stipend', form.meals],
  ] as const) {
    const n = parse(text)
    if (n !== null && (Number.isNaN(n) || n < 0 || n > 1_000_000)) return `${label} must be zero or more.`
  }
  return null
}

/** The request for a form that passes `calculatorIssue` and has a rate; null otherwise. */
export function buildCalculatorInput(form: CalculatorForm): PayCalculatorInput | null {
  const rate = parse(form.rate)
  if (rate === null || calculatorIssue(form) !== null) return null
  return {
    hourlyRate: form.mode === 'hourly' ? rate : null,
    weeklyTaxablePay: form.mode === 'weekly' ? rate : null,
    hoursPerWeek: parse(form.hoursPerWeek) ?? 0,
    weeks: parse(form.weeks) ?? 0,
    housingStipendWeekly: parse(form.housing) ?? 0,
    mealsStipendWeekly: parse(form.meals) ?? 0,
    // The federal reference is fetched on its own and shown beside the answer. Asking the
    // calculate endpoint for it would make a state with no rate fail the whole calculation.
    useGsaReference: false,
    stateSlug: null,
    city: null,
  }
}

/** A stable key for the request, so a result is never shown against a different input. */
export function calculatorKey(input: PayCalculatorInput | null): string | null {
  return input ? JSON.stringify(input) : null
}

/** Leading number of a posting's free-text hours (`"36"`, `"36-40"`, `"40 hrs"`), or null. */
export function parseHours(text: string | null | undefined): number | null {
  if (!text) return null
  const match = /\d+(\.\d+)?/.exec(text)
  if (!match) return null
  const n = Number(match[0])
  return n >= 1 && n <= 168 ? n : null
}

/**
 * Pre-fills the calculator from a posting. Only what the posting states is used: an hourly
 * rate stays hourly, a weekly figure stays weekly, an annual salary becomes a weekly one
 * (÷ 52). A daily rate is left blank because the posting does not say how many days a week.
 * The posting's stipends are not a field on this site, so they start at zero — the visitor
 * types what the recruiter quoted.
 */
export function calculatorFromJob(
  job: Pick<Job, 'compUnit' | 'compValue' | 'durationWeeks' | 'hoursPerWeek' | 'stateSlug' | 'city'>,
): CalculatorForm {
  const form: CalculatorForm = {
    ...BLANK_CALCULATOR,
    stateSlug: job.stateSlug ?? '',
    city: job.city ?? '',
  }
  const hours = parseHours(job.hoursPerWeek)
  if (hours) form.hoursPerWeek = String(hours)
  if (job.durationWeeks && job.durationWeeks >= 1 && job.durationWeeks <= 104) {
    form.weeks = String(job.durationWeeks)
  }
  switch (job.compUnit) {
    case 'Hour':
      form.mode = 'hourly'
      form.rate = String(job.compValue)
      break
    case 'Week':
      form.mode = 'weekly'
      form.rate = String(job.compValue)
      break
    case 'Year':
      form.mode = 'weekly'
      form.rate = String(Math.round((job.compValue / 52) * 100) / 100)
      break
    default:
      break
  }
  return form
}

/* ------------------------------------------------------------------ demo note */

/**
 * Whether to tell the visitor the figures are seeded demo data. There is no API flag for
 * "mock data is loaded", so this follows the same rule as `MockDataNote`: development builds,
 * plus any build made with `VITE_DEMO_DATA=true` (the demo deployment). A production build
 * pointed at real postings leaves it off.
 */
export function showsDemoNote(): boolean {
  const env = (import.meta as { env?: Record<string, string | boolean | undefined> }).env
  return !!env && (env.DEV === true || env.VITE_DEMO_DATA === 'true')
}
