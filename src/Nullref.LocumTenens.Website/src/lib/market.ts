import type { MarketMetric, ShortageDiscipline, StateMetric } from './types'

/**
 * Wording, binning and formatting for the market data page (`/market`). Pure and unit-tested; the
 * components own the drawing.
 *
 * Two rules from the plan hold here and in every component that uses these helpers:
 * - **A missing figure is a dash, never a zero.** `null`/`undefined` format to `NOT_PUBLISHED`.
 * - **Public figures and demo figures are labelled as such.** Everything below is public data except
 *   the posting counts, which the page always calls "demo postings".
 */

export const NOT_PUBLISHED = '—'

/** Whole-percent text of a fraction: 0.8259 → "83%". Null is a dash. */
export function formatPercent(fraction: number | null | undefined, digits = 0): string {
  if (fraction == null) return NOT_PUBLISHED
  return `${(fraction * 100).toFixed(digits)}%`
}

/** One decimal for the small shares (agency hours, contract labor): 0.0584 → "5.8%". */
export function formatShare(fraction: number | null | undefined): string {
  return formatPercent(fraction, 1)
}

/** A price index, one decimal ("110.7"), where the country is 100. */
export function formatIndex(value: number | null | undefined): string {
  if (value == null) return NOT_PUBLISHED
  return value.toFixed(1)
}

/** "$244,180", rounded to the dollar. */
export function formatWage(value: number | null | undefined): string {
  if (value == null) return NOT_PUBLISHED
  return `$${Math.round(value).toLocaleString('en-US')}`
}

/** "$244k", for tight axes. */
export function formatWageShort(value: number): string {
  return `$${Math.round(value / 1000)}k`
}

/** Prints a value the way its metric is read. */
export function formatMetricValue(metric: StateMetric, value: number | null | undefined): string {
  if (value == null) return NOT_PUBLISHED
  if (metric.unit === 'Index') return formatIndex(value)
  return metric.metric === 'ProjectedAdequacy' ? formatPercent(value) : formatShare(value)
}

/* ------------------------------------------------------------------ binning */

/** A colour bin: `index` is 1-based and picks the `--map-seq-N` / `--map-div-N` token. */
export interface Bin {
  index: number
  /** Inclusive lower bound; the first bin has none. */
  from: number | null
  /** Exclusive upper bound; the last bin has none. */
  to: number | null
  label: string
}

/**
 * The bins for one measure. Fixed breaks rather than quantiles so a legend means the same thing on
 * every visit and a reader can compare two maps; each set is chosen for the data's real spread
 * (adequacy 28%–150%, agency share 1%–24%, hospital contract labor 1%–10%, price parity 86–111).
 */
export function binsFor(metric: MarketMetric): { kind: 'seq' | 'div'; bins: Bin[] } {
  switch (metric) {
    case 'ProjectedAdequacy':
      return {
        kind: 'div',
        bins: makeBins([0.4, 0.6, 0.8, 1, 1.2], (v) => formatPercent(v)),
      }
    case 'NursingHomeAgencyShare':
      return { kind: 'seq', bins: makeBins([0.03, 0.05, 0.08, 0.12], (v) => formatPercent(v)) }
    case 'HospitalContractLaborShare':
      return { kind: 'seq', bins: makeBins([0.02, 0.04, 0.06, 0.08], (v) => formatPercent(v)) }
    case 'PriceParity':
      return { kind: 'seq', bins: makeBins([92, 96, 100, 104], (v) => String(v)) }
  }
}

function makeBins(breaks: number[], fmt: (v: number) => string): Bin[] {
  const bins: Bin[] = []
  for (let i = 0; i <= breaks.length; i++) {
    const from = i === 0 ? null : breaks[i - 1]
    const to = i === breaks.length ? null : breaks[i]
    const label =
      from == null ? `under ${fmt(to as number)}` : to == null ? `${fmt(from)} and over` : `${fmt(from)} to ${fmt(to)}`
    bins.push({ index: i + 1, from, to, label })
  }
  return bins
}

/** Which bin a value falls in; null for a missing value (the tile is drawn as "not published"). */
export function binOf(bins: Bin[], value: number | null | undefined): number | null {
  if (value == null) return null
  for (const bin of bins) {
    if (bin.to == null || value < bin.to) return bin.index
  }
  return bins[bins.length - 1].index
}

/* ------------------------------------------------------------------ wording */

/** The short heading a panel carries. */
export function metricHeading(metric: StateMetric): string {
  switch (metric.metric) {
    case 'ProjectedAdequacy':
      return `${metric.professionLabel ?? 'Workforce'}: how short, by ${metric.period}`
    case 'NursingHomeAgencyShare':
      return 'Nursing homes: hours bought from staffing agencies'
    case 'HospitalContractLaborShare':
      return 'Hospitals: contract labor as a share of salaries'
    case 'PriceParity':
      return 'What a dollar buys: price level by state'
  }
}

/** One sentence under the map that says what the national figure is. */
export function nationalLine(metric: StateMetric): string {
  const value = formatMetricValue(metric, metric.nationalValue)
  switch (metric.metric) {
    case 'ProjectedAdequacy':
      return `Nationally, projected supply is ${value} of demand in ${metric.period}.`
    case 'NursingHomeAgencyShare':
      return `Nationally, ${value} of RN, LPN and nursing-assistant hours in ${metric.period} were agency hours.`
    case 'HospitalContractLaborShare':
      return `Nationally, contract labor for direct patient care is ${value} of hospital salaries.`
    case 'PriceParity':
      return `The national average is ${value}; a state above it costs more to live in, below it less (${metric.period}).`
  }
}

/** The years the outlook map offers. HRSA publishes every year 2023 to 2038. */
export const PROJECTION_YEARS = [2025, 2030, 2035, 2038] as const

export const DEFAULT_PROJECTION_YEAR = 2038

/** The shortage map opens on a profession that is short (national 83% of demand in 2038); the scatter on one whose wages BLS publishes for most states. */
export const DEFAULT_MAP_PROFESSION = 'anesthesiology'
export const DEFAULT_SCATTER_PROFESSION = 'nurse-practitioners'

/** Reads `?year=` safely: anything but an offered year is the default. */
export function parseYear(value: string | null): number {
  const n = Number(value)
  return (PROJECTION_YEARS as readonly number[]).includes(n) ? n : DEFAULT_PROJECTION_YEAR
}

/* ------------------------------------------------------------------ scatter */

export interface ScatterDot {
  abbr: string
  name: string
  /** x: adequacy as a fraction. */
  adequacy: number
  /** y: median annual wage in dollars. */
  wage: number
  postings: number
}

/** Dot radius from a posting count: area-proportional, with a floor so a zero is still a visible dot. */
export function dotRadius(postings: number, maxPostings: number): number {
  const min = 3.5
  const max = 15
  if (maxPostings <= 0 || postings <= 0) return min
  return min + (max - min) * Math.sqrt(postings / maxPostings)
}

/** "Nice" round-number ticks across [min, max]. */
export function niceTicks(min: number, max: number, count = 4): number[] {
  if (max <= min) return [min]
  const raw = (max - min) / count
  const pow = Math.pow(10, Math.floor(Math.log10(raw)))
  const step = [1, 2, 2.5, 5, 10].map((m) => m * pow).find((s) => s >= raw) ?? raw
  const start = Math.ceil(min / step) * step
  const ticks: number[] = []
  for (let t = start; t <= max + step * 1e-6; t += step) ticks.push(Math.round(t * 1e6) / 1e6)
  return ticks
}

/**
 * The scatter's horizontal domain: the 5th to 95th percentile of the adequacies, widened to whole tenths and
 * never narrower than 40 points, so three or four outliers (one state is 350% of demand) do not squash the
 * other forty-seven into a strip. States outside it are drawn at the edge and labelled with their true value.
 */
export function scatterDomain(values: number[]): { min: number; max: number } {
  if (values.length === 0) return { min: 0, max: 1 }
  const sorted = [...values].sort((a, b) => a - b)
  const at = (q: number) => {
    const pos = q * (sorted.length - 1)
    const lo = Math.floor(pos)
    const hi = Math.ceil(pos)
    return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo)
  }
  let min = Math.max(0, Math.floor(at(0.05) * 10) / 10)
  let max = Math.ceil(at(0.95) * 10) / 10
  if (max - min < 0.4) {
    const mid = (min + max) / 2
    min = Math.max(0, Math.floor((mid - 0.2) * 10) / 10)
    max = min + 0.4
  }
  return { min, max }
}

export interface LabelItem {
  id: string
  x: number
  y: number
  r: number
  text: string
  /** Edge markers carry a long label and must read inward. */
  inward?: 'left' | 'right'
}

export interface PlacedLabel {
  x: number
  y: number
  anchor: 'start' | 'middle' | 'end'
  /** True when the label sits inside its dot. */
  inside: boolean
}

const CHAR_W = 6
const LABEL_H = 11

/**
 * Gives every dot a label. A big dot carries its label inside; a small one tries the right, left, above and
 * below in turn and keeps the first position that overlaps no label already placed (else the least bad).
 * Pure so it can be tested; the chart only draws what it returns.
 */
export function placeLabels(items: LabelItem[], bounds: { left: number; right: number; top: number; bottom: number }): Map<string, PlacedLabel> {
  const placed = new Map<string, PlacedLabel>()
  const rects: { x0: number; x1: number; y0: number; y1: number }[] = []
  const rectOf = (p: PlacedLabel, text: string) => {
    const w = text.length * CHAR_W
    const x0 = p.anchor === 'start' ? p.x : p.anchor === 'end' ? p.x - w : p.x - w / 2
    return { x0, x1: x0 + w, y0: p.y - LABEL_H + 2, y1: p.y + 2 }
  }
  const overlaps = (a: { x0: number; x1: number; y0: number; y1: number }) =>
    rects.reduce((n, b) => n + (a.x0 < b.x1 && a.x1 > b.x0 && a.y0 < b.y1 && a.y1 > b.y0 ? 1 : 0), 0)
  const inBounds = (a: { x0: number; x1: number; y0: number; y1: number }) =>
    a.x0 >= bounds.left - 4 && a.x1 <= bounds.right + 4 && a.y0 >= bounds.top - 4 && a.y1 <= bounds.bottom + 4

  // Dots that label themselves (big ones) go first so the small ones route around them.
  const ordered = [...items].sort((a, b) => Number(b.r >= 8 && !b.inward) - Number(a.r >= 8 && !a.inward) || b.r - a.r)
  for (const item of ordered) {
    const candidates: PlacedLabel[] = []
    if (item.r >= 8 && !item.inward) candidates.push({ x: item.x, y: item.y + 3.2, anchor: 'middle', inside: true })
    const right: PlacedLabel = { x: item.x + item.r + 3, y: item.y + 3.5, anchor: 'start', inside: false }
    const left: PlacedLabel = { x: item.x - item.r - 3, y: item.y + 3.5, anchor: 'end', inside: false }
    if (item.inward === 'left') candidates.push(left, right)
    else if (item.inward === 'right') candidates.push(right, left)
    else candidates.push(right, left)
    candidates.push(
      { x: item.x, y: item.y - item.r - 3, anchor: 'middle', inside: false },
      { x: item.x, y: item.y + item.r + 11, anchor: 'middle', inside: false },
      { x: item.x + item.r + 3, y: item.y - item.r, anchor: 'start', inside: false },
      { x: item.x - item.r - 3, y: item.y + item.r + 8, anchor: 'end', inside: false },
    )
    let best = candidates[0]
    let bestScore = Infinity
    for (const c of candidates) {
      const rect = rectOf(c, item.text)
      const score = overlaps(rect) * 10 + (inBounds(rect) ? 0 : 5)
      if (score < bestScore) {
        best = c
        bestScore = score
        if (score === 0) break
      }
    }
    placed.set(item.id, best)
    rects.push(rectOf(best, item.text))
  }
  return placed
}

/* ------------------------------------------------------------------ sources */

const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December']

/**
 * A publisher's "as of", for reading: `2025-12-18` → "December 18, 2025", `2025-05` → "May 2025". Anything
 * else (a year, a quarter such as `2026Q2`, a span) is printed as the publisher states it. Done by hand,
 * not through `Date`, so a day never slips across a time zone.
 */
export function formatSourceAsOf(asOf: string): string {
  const day = /^(\d{4})-(\d{2})-(\d{2})$/.exec(asOf)
  if (day) return `${MONTHS[Number(day[2]) - 1] ?? day[2]} ${Number(day[3])}, ${day[1]}`
  const month = /^(\d{4})-(\d{2})$/.exec(asOf)
  if (month) return `${MONTHS[Number(month[2]) - 1] ?? month[2]} ${month[1]}`
  return asOf
}

/* ------------------------------------------------------------------ county shortage areas */

/** The three HRSA shortage-area disciplines the county map offers, in the order of its tabs. */
export const SHORTAGE_DISCIPLINES: { key: ShortageDiscipline; label: string; noun: string }[] = [
  { key: 'Primary', label: 'Primary care', noun: 'primary care' },
  { key: 'Mental', label: 'Mental health', noun: 'mental health' },
  { key: 'Dental', label: 'Dental health', noun: 'dental health' },
]

/** HRSA scores run 0 to 26 and a higher score is a greater shortage. */
export const SHORTAGE_BINS: Bin[] = makeBins([7, 13, 18, 22], (v) => String(v)).map((bin, i, all) => ({
  ...bin,
  label: i === all.length - 1 ? `${bin.from} to 26` : i === 0 ? `0 to ${(bin.to as number) - 1}` : `${bin.from} to ${(bin.to as number) - 1}`,
}))

/** What a county is drawn as: a shade (geographic designation), a hatch (only a population-group or facility one) or empty. */
export type CountyKind = 'geographic' | 'other' | 'none'

export function countyKind(c: { isGeographic: boolean; isDesignated: boolean }): CountyKind {
  return c.isGeographic ? 'geographic' : c.isDesignated ? 'other' : 'none'
}

/** The map shade of a county: the bin of its GEOGRAPHIC score, or null when it has no geographic designation. */
export function shortageBin(geographicScore: number | null | undefined, isGeographic: boolean): number | null {
  if (!isGeographic) return null
  return binOf(SHORTAGE_BINS, geographicScore ?? 0)
}

/** The wording on a job row and the job page: a fact about the county, never a promise about the clinician. */
export function shortageBadgeText(score: number | null | undefined, coverage?: string | null): string {
  const lead = coverage === 'Partial' ? 'Parts of this county are a primary care shortage area' : 'In a primary care shortage area'
  return score == null ? lead : `${lead} (HRSA score ${score})`
}

/** "whole county" or "parts of the county", for a table cell or a card line. */
export function coverageLabel(coverage: string | null | undefined): string {
  return coverage === 'Whole' ? 'Whole county' : coverage === 'Partial' ? 'Parts of the county' : NOT_PUBLISHED
}

/** The help text beside every shortage badge and filter. Three facts clinicians confuse, stated apart. */
export const SHORTAGE_HELP = [
  'The badge means HRSA lists a geographic shortage area in the county, the whole county or parts of it. Designations for a population group or a single facility (a health center, a clinic, a prison) are shown apart and do not set it.',
  'The Medicare 10% HPSA bonus applies only to services in a geographic HPSA, not to every shortage designation.',
  'NHSC loan repayment needs an NHSC-approved site and a multi-year service commitment; a shortage area alone does not qualify a site.',
  'Designations change. Confirm a site and its status with HRSA before relying on either.',
]

/** "Rural", "Partially Rural", "Non-Rural" as a sentence fragment; "unknown" is not published. */
export function ruralLabel(status: string | null | undefined): string {
  return status && status !== 'Unknown' ? status.toLowerCase() : NOT_PUBLISHED
}

/** The URL a county's shape is served from: one small file per state, loaded only when its map is shown. */
export function countyGeometryUrl(stateAbbr: string, base = '/'): string {
  return `${base.endsWith('/') ? base : `${base}/`}market/counties/${stateAbbr.toUpperCase()}.json`
}
