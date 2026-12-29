import { NOT_PUBLISHED, formatShare } from './market'
import type { CountBand, FacilityMarket } from './types'

/**
 * Wording and arithmetic for the buyer panels (V5, V6, V10 and the admin Buyer targets tab). Pure, so the
 * rules that matter on screen are testable: a missing figure is a dash and never a zero, a count of
 * hospitals is never a name, and a facility is never told the comparison hospitals are its own.
 */

/** "$1.2 billion", "$340 million", "$12,000"; a dash for nothing. */
export function formatDollarsShort(value: number | null | undefined): string {
  if (value == null) return NOT_PUBLISHED
  const abs = Math.abs(value)
  if (abs >= 1e9) return `$${(value / 1e9).toFixed(abs >= 1e10 ? 0 : 1)} billion`
  if (abs >= 1e6) return `$${(value / 1e6).toFixed(abs >= 1e7 ? 0 : 1)} million`
  return `$${Math.round(value).toLocaleString('en-US')}`
}

/** The share of the total a band holds, for the table twin: 0.42 → "42%". A dash with an empty total. */
export function bandShare(band: CountBand, bands: CountBand[]): string {
  const total = bands.reduce((sum, b) => sum + b.count, 0)
  return total === 0 ? NOT_PUBLISHED : `${Math.round((band.count / total) * 100)}%`
}

/** How the contract-labor claim count reads: "none claimed" is a statement about the filing, not a zero spend. */
export function claimedText(claimed: number, withSalaries: number): string {
  if (withSalaries === 0) return NOT_PUBLISHED
  return `${claimed} of ${withSalaries} hospitals claimed any contract labor; the rest left the line blank and are counted as none claimed.`
}

/** A rural/urban comparison sentence; null when either side has no published share. */
export function ruralUrbanSentence(rural: number | null | undefined, urban: number | null | undefined): string | null {
  if (rural == null || urban == null) return null
  const diff = Math.abs(rural - urban)
  if (diff < 0.0005) return `Rural and urban hospitals spend about the same share of salaries on contract labor (${formatShare(rural)}).`
  return `Rural hospitals spend ${formatShare(rural)} of salaries on contract labor, urban ${formatShare(urban)}.`
}

/** Where a facility's county came from, in words the page can print. */
export function countyMethodText(method: string | null | undefined, city: string | null | undefined, state: string | null | undefined): string | null {
  if (method === 'city') return `Found from your city, ${city ?? NOT_PUBLISHED}, ${state ?? ''} (the county of its most populous ZIP code).`.replace(' ,', ',')
  if (method === 'jobs') return 'Found from where most of your postings are (your city was not matched to a ZIP code).'
  return null
}

/**
 * The shortage lines for the facility's county: the geographic designation first (which is what makes a county a shortage
 * area), then, apart, any population-group or facility designation. Empty when no county is known.
 */
export function countyShortageLines(market: Pick<FacilityMarket, 'countyFips' | 'primaryCare'>): string[] {
  if (!market.countyFips) return []
  const row = market.primaryCare
  if (!row) return ['HRSA lists no primary care designation for this county.']
  const lines: string[] = []
  if (row.hasGeographic) {
    const lead = row.coverage === 'Partial' ? 'Parts of this county are' : 'This county is'
    lines.push(
      row.geographicScore == null
        ? `${lead} a primary care shortage area (score not published).`
        : `${lead} a primary care shortage area (HRSA score ${row.geographicScore}).`,
    )
  } else {
    lines.push('No geographic primary care shortage area.')
  }
  if (row.otherScore != null) {
    lines.push(`A population-group or facility designation also exists (score ${row.otherScore}); it does not make the county a shortage area.`)
  }
  return lines
}

/** The hospital comparison as one sentence, or a statement that too few reports exist to publish one. */
export function hospitalComparisonText(h: NonNullable<FacilityMarket['hospitals']>, stateName: string | null | undefined): string {
  const place = stateName ?? 'your state'
  const group = h.widenedToState || !h.bedBand ? `hospitals in ${place}` : `hospitals with ${h.bedBand.toLowerCase()} in ${place}`
  if (h.median == null || h.p25 == null || h.p75 == null) {
    return `Too few hospitals reported (${h.hospitals}) to publish a range for ${group}.`
  }
  return `The middle hospital among ${h.hospitals} ${group} spends ${formatShare(h.median)} of salaries on contract labor; the middle half spend between ${formatShare(h.p25)} and ${formatShare(h.p75)}.`
}

/** "2026Q2" as "Q2 2026"; anything else is returned as it came. */
export function quarterLabel(quarter: string): string {
  const m = /^(\d{4})Q([1-4])$/.exec(quarter)
  return m ? `Q${m[2]} ${m[1]}` : quarter
}
