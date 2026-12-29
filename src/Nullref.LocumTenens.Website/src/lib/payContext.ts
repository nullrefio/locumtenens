import { formatWage, niceTicks, NOT_PUBLISHED } from './market'
import type { CompUnit, PayContext, ProjectionPoint } from './types'

/**
 * Wording and arithmetic for the projection chart (V3) and the pay-context bar (V4). Pure and unit-tested; the
 * components own the drawing. The same rule as the rest of the market pages: a missing figure is "not published",
 * never a zero, and public figures (BLS, HRSA, BEA) are kept apart from this site's demo figures.
 */

/** Hours a pay unit is worth on the hourly axis. Mirrors the API (`PayHours` in Infrastructure, which the seeder also uses for its daily rates); the API's rule text is the one shown. */
export const HOURS_PER_UNIT: Record<CompUnit, number> = { Hour: 1, Day: 9, Week: 40, Year: 2080 }

/** The conversion, in words, printed under the bar. The API sends the same sentence; this is the fallback while it loads. */
export const CONVERSION_RULE =
  'Advertised pay is converted to an hourly figure: daily rates are divided by 9, weekly by 40 and annual by 2,080.'

/** A posting's own pay on the hourly axis (two decimals), or null when it has none. */
export function toHourly(value: number | null | undefined, unit: CompUnit): number | null {
  if (value == null) return null
  return Math.round((value / HOURS_PER_UNIT[unit]) * 100) / 100
}

/** "$188/h", with cents only under $100. */
export function formatHourly(value: number | null | undefined): string {
  if (value == null) return NOT_PUBLISHED
  const text = value >= 100 ? Math.round(value).toLocaleString('en-US') : value.toFixed(2).replace(/\.00$/, '')
  return `$${text}/h`
}

export type OutlookKind = 'short' | 'surplus' | 'balanced'

export interface ProjectionHeadline {
  kind: OutlookKind
  year: number
  /** FTEs short (positive) or in surplus (positive), rounded to the nearest ten. */
  ftes: number
  /** The gap as a whole percent of projected demand. */
  percent: number
  text: string
}

/**
 * The line at the end of the chart: the last projected year's gap. "short 4,200 FTEs (17%) in 2038", or
 * "surplus of 300 FTEs (3%) in 2038", or balanced when the two are within half a percent. Null when the last
 * year lacks either figure.
 */
export function projectionHeadline(points: ProjectionPoint[]): ProjectionHeadline | null {
  const last = [...points].reverse().find((p) => p.supply != null && p.demand != null && p.demand > 0)
  if (!last || last.supply == null || last.demand == null) return null
  const gap = last.demand - last.supply
  const percent = Math.round((Math.abs(gap) / last.demand) * 100)
  const ftes = Math.round(Math.abs(gap) / 10) * 10
  if (Math.abs(gap) / last.demand < 0.005) {
    return { kind: 'balanced', year: last.year, ftes: 0, percent: 0, text: `supply and demand are balanced in ${last.year}` }
  }
  const n = ftes.toLocaleString('en-US')
  return gap > 0
    ? { kind: 'short', year: last.year, ftes, percent, text: `short ${n} FTEs (${percent}%) in ${last.year}` }
    : { kind: 'surplus', year: last.year, ftes, percent, text: `surplus of ${n} FTEs (${percent}%) in ${last.year}` }
}

/** The values on the hourly axis: a domain with a little air, and round ticks. */
export function hourlyAxis(values: (number | null | undefined)[]): { min: number; max: number; ticks: number[] } {
  const real = values.filter((v): v is number => v != null && Number.isFinite(v))
  if (real.length === 0) return { min: 0, max: 100, ticks: [0, 50, 100] }
  const lo = Math.min(...real)
  const hi = Math.max(...real)
  const pad = Math.max((hi - lo) * 0.12, hi * 0.04, 1)
  const min = Math.max(0, Math.floor((lo - pad) / 5) * 5)
  const max = Math.ceil((hi + pad) / 5) * 5
  const ticks = niceTicks(min, max, 4)
  return { min, max: Math.max(max, ticks[ticks.length - 1] ?? max), ticks }
}

/** What the state's prices make of the advertised median, as one sentence; null without both figures. */
export function worthHereText(ctx: Pick<PayContext, 'stateName' | 'statePriceParity' | 'advertisedHourlyMedian' | 'advertisedMedianAtNationalPrices'>): string | null {
  if (ctx.statePriceParity == null || ctx.advertisedHourlyMedian == null || ctx.advertisedMedianAtNationalPrices == null) return null
  const parity = ctx.statePriceParity.toFixed(1)
  return `Worth here: prices in ${ctx.stateName ?? 'this state'} run at ${parity} where the US average is 100, so an advertised median of ${formatHourly(ctx.advertisedHourlyMedian)} buys what ${formatHourly(ctx.advertisedMedianAtNationalPrices)} would at national-average prices.`
}

/** The line that says seeded pay in a state is scaled; null when there is no factor (no state, or an occupation BLS has no figure for). */
export function demoPayFactorText(ctx: Pick<PayContext, 'demoPayFactor' | 'demoPayFactorIsFallback' | 'occupationTitle' | 'stateName'>): string | null {
  if (ctx.demoPayFactor == null) return null
  const factor = ctx.demoPayFactor.toFixed(2)
  const base = ctx.occupationTitle ? ctx.occupationTitle.toLowerCase() : 'this occupation'
  const body = ctx.demoPayFactorIsFallback
    ? `BLS publishes no ${ctx.stateName ? `${ctx.stateName} ` : 'state '}median for ${base}, so the state-to-national wage ratio for all healthcare practitioners stands in (×${factor})`
    : `BLS's state-to-national wage ratio for ${base} (×${factor})`
  return `Demo pay in this state is scaled by ${body}, held between ×0.85 and ×1.20.`
}

/** True when BLS publishes a staff median for the market's state (or country). */
export function hasStaffBand(ctx: Pick<PayContext, 'staffHourlyP25' | 'staffHourlyMedian' | 'staffHourlyP75'>): boolean {
  return ctx.staffHourlyMedian != null && ctx.staffHourlyP25 != null && ctx.staffHourlyP75 != null
}

/** Median gross rent a month turned into a weekly figure for comparison with a weekly stipend: ×12 ÷ 52. */
export function weeklyFromMonthly(monthly: number): number {
  return Math.round((monthly * 12) / 52)
}

/** The sentence under the calculator's housing box. Rent is an all-renter median, not furnished short-term housing. */
export function rentVsStipendText(monthlyRent: number | null | undefined, housingWeekly: number | null | undefined): string | null {
  if (monthlyRent == null) return null
  const weekly = weeklyFromMonthly(monthlyRent)
  const base = `${formatWage(monthlyRent)} a month is the median gross rent for all renters in this county (about ${formatWage(weekly)} a week). It is not the price of furnished short-term housing, which usually costs more.`
  if (housingWeekly == null || housingWeekly <= 0) return base
  return `${base} Your housing stipend is ${formatWage(housingWeekly)} a week.`
}
