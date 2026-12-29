import { describe, expect, it } from 'vitest'
import {
  SHORTAGE_BINS,
  SHORTAGE_DISCIPLINES,
  SHORTAGE_HELP,
  countyGeometryUrl,
  ruralLabel,
  countyKind,
  coverageLabel,
  shortageBadgeText,
  shortageBin,
  NOT_PUBLISHED,
  PROJECTION_YEARS,
  binOf,
  binsFor,
  dotRadius,
  formatIndex,
  formatMetricValue,
  formatPercent,
  formatSourceAsOf,
  placeLabels,
  scatterDomain,
  formatShare,
  formatWage,
  formatWageShort,
  metricHeading,
  nationalLine,
  niceTicks,
  parseYear,
} from './market'
import type { StateMetric } from './types'

const metric = (over: Partial<StateMetric>): StateMetric =>
  ({
    metric: 'ProjectedAdequacy',
    title: 't',
    unit: 'Fraction',
    period: '2038',
    nationalValue: 0.8259,
    states: [],
    sources: [],
    caveat: '',
    professionLabel: 'Anesthesiology (physicians)',
    ...over,
  }) as StateMetric

describe('formatting', () => {
  it('prints a missing value as a dash and never as zero', () => {
    expect(formatPercent(null)).toBe(NOT_PUBLISHED)
    expect(formatPercent(undefined)).toBe(NOT_PUBLISHED)
    expect(formatShare(null)).toBe(NOT_PUBLISHED)
    expect(formatIndex(null)).toBe(NOT_PUBLISHED)
    expect(formatWage(null)).toBe(NOT_PUBLISHED)
    expect(formatMetricValue(metric({}), null)).toBe(NOT_PUBLISHED)
  })

  it('prints a real zero as a zero', () => {
    expect(formatPercent(0)).toBe('0%')
    expect(formatShare(0)).toBe('0.0%')
  })

  it('formats fractions, indexes and wages the way each is read', () => {
    expect(formatPercent(0.8259)).toBe('83%')
    expect(formatShare(0.0584)).toBe('5.8%')
    expect(formatIndex(110.72)).toBe('110.7')
    expect(formatWage(244180)).toBe('$244,180')
    expect(formatWageShort(244180)).toBe('$244k')
    expect(formatMetricValue(metric({}), 0.2821)).toBe('28%')
    expect(formatMetricValue(metric({ metric: 'NursingHomeAgencyShare' }), 0.2362)).toBe('23.6%')
    expect(formatMetricValue(metric({ metric: 'PriceParity', unit: 'Index' }), 88.8)).toBe('88.8')
  })
})

describe('binning', () => {
  it('has one more bin than breaks, in order, with readable labels', () => {
    const { kind, bins } = binsFor('ProjectedAdequacy')
    expect(kind).toBe('div')
    expect(bins).toHaveLength(6)
    expect(bins.map((b) => b.index)).toEqual([1, 2, 3, 4, 5, 6])
    expect(bins[0].label).toBe('under 40%')
    expect(bins[3].label).toBe('80% to 100%')
    expect(bins[5].label).toBe('120% and over')
  })

  it('puts a value in the bin whose upper break it is below, and a boundary in the upper bin', () => {
    const { bins } = binsFor('ProjectedAdequacy')
    expect(binOf(bins, 0.28)).toBe(1)
    expect(binOf(bins, 0.4)).toBe(2)
    expect(binOf(bins, 0.9999)).toBe(4)
    expect(binOf(bins, 1)).toBe(5)
    expect(binOf(bins, 1.75)).toBe(6)
  })

  it('has no bin for a missing value', () => {
    expect(binOf(binsFor('PriceParity').bins, null)).toBeNull()
    expect(binOf(binsFor('PriceParity').bins, undefined)).toBeNull()
  })

  it('uses a sequential ramp for the shares and the price level, a diverging one for adequacy', () => {
    expect(binsFor('NursingHomeAgencyShare').kind).toBe('seq')
    expect(binsFor('HospitalContractLaborShare').kind).toBe('seq')
    expect(binsFor('PriceParity').kind).toBe('seq')
    for (const m of ['NursingHomeAgencyShare', 'HospitalContractLaborShare', 'PriceParity'] as const) {
      expect(binsFor(m).bins).toHaveLength(5)
    }
  })
})

describe('wording', () => {
  it('headlines each measure and states the national figure', () => {
    expect(metricHeading(metric({}))).toBe('Anesthesiology (physicians): how short, by 2038')
    expect(nationalLine(metric({}))).toBe('Nationally, projected supply is 83% of demand in 2038.')
    expect(nationalLine(metric({ metric: 'NursingHomeAgencyShare', period: '2026Q2', nationalValue: 0.0584 }))).toContain('5.8%')
    expect(nationalLine(metric({ metric: 'PriceParity', unit: 'Index', period: '2024', nationalValue: 100 }))).toContain('100.0')
  })

  it('says so when the national figure is not published', () => {
    expect(nationalLine(metric({ nationalValue: null }))).toContain(NOT_PUBLISHED)
  })
})

describe('year', () => {
  it('accepts only the years the picker offers', () => {
    for (const y of PROJECTION_YEARS) expect(parseYear(String(y))).toBe(y)
    expect(parseYear(null)).toBe(2038)
    expect(parseYear('1999')).toBe(2038)
    expect(parseYear('abc')).toBe(2038)
  })
})

describe('scatter helpers', () => {
  it('grows a dot with the square root of its postings, with a floor for none', () => {
    expect(dotRadius(0, 50)).toBeLessThan(dotRadius(1, 50))
    expect(dotRadius(50, 50)).toBe(15)
    expect(dotRadius(12, 0)).toBe(3.5)
    // Area, not radius, is proportional: four times the postings is twice the radius above the floor.
    const a = dotRadius(10, 100) - 3.5
    const b = dotRadius(40, 100) - 3.5
    expect(b / a).toBeCloseTo(2, 5)
  })

  it('picks round ticks that sit inside the range', () => {
    const ticks = niceTicks(0.3, 1.5)
    expect(ticks.length).toBeGreaterThan(1)
    expect(ticks.every((t) => t >= 0.3 && t <= 1.5 + 1e-9)).toBe(true)
    expect(niceTicks(100000, 500000)).toEqual([100000, 200000, 300000, 400000, 500000])
  })
})

describe('formatSourceAsOf', () => {
  it('spells out a date and a month and leaves the publishers other forms alone', () => {
    expect(formatSourceAsOf('2025-12-18')).toBe('December 18, 2025')
    expect(formatSourceAsOf('2025-05')).toBe('May 2025')
    expect(formatSourceAsOf('2024')).toBe('2024')
    expect(formatSourceAsOf('2026Q2')).toBe('2026Q2')
    expect(formatSourceAsOf('fiscal years beginning Oct 2023 – Sep 2024 (CMS 2024 file)')).toBe(
      'fiscal years beginning Oct 2023 – Sep 2024 (CMS 2024 file)',
    )
  })
})

describe('scatterDomain', () => {
  it('clips outliers to the 5th-95th percentile, in whole tenths', () => {
    const values = Array.from({ length: 47 }, (_, i) => 1 + i * 0.02).concat([2.9, 3.0, 3.5, 3.6])
    const { min, max } = scatterDomain(values)
    expect(min).toBeGreaterThanOrEqual(0)
    expect(max).toBeLessThan(3.5)
    expect(Math.round(min * 10)).toBeCloseTo(min * 10, 6)
  })

  it('never returns a domain narrower than 40 points', () => {
    const { min, max } = scatterDomain([1, 1, 1, 1])
    expect(max - min).toBeGreaterThanOrEqual(0.4 - 1e-9)
  })
})

describe('placeLabels', () => {
  const bounds = { left: 0, right: 400, top: 0, bottom: 300 }

  it('labels every dot, inside when big and beside when small', () => {
    const out = placeLabels(
      [
        { id: 'TX', x: 100, y: 100, r: 14, text: 'TX' },
        { id: 'VT', x: 300, y: 200, r: 4, text: 'VT' },
      ],
      bounds,
    )
    expect(out.get('TX')?.inside).toBe(true)
    expect(out.get('VT')?.inside).toBe(false)
  })

  it('moves a label that would sit on another one', () => {
    const out = placeLabels(
      [
        { id: 'AA', x: 100, y: 100, r: 4, text: 'AA' },
        { id: 'BB', x: 104, y: 100, r: 4, text: 'BB' },
      ],
      bounds,
    )
    const a = out.get('AA')
    const b = out.get('BB')
    expect(a && b && (a.x !== b.x || a.y !== b.y)).toBe(true)
  })

  it('reads edge markers inward', () => {
    const out = placeLabels([{ id: 'WY', x: 400, y: 100, r: 5, text: 'WY 355%', inward: 'left' }], bounds)
    expect(out.get('WY')?.anchor).toBe('end')
  })
})

describe('county shortage helpers', () => {
  it('labels the five score bins 0 to 26 without gaps', () => {
    expect(SHORTAGE_BINS.map((b) => b.label)).toEqual(['0 to 6', '7 to 12', '13 to 17', '18 to 21', '22 to 26'])
  })

  it('shades a designated county by score and leaves an undesignated one unshaded', () => {
    expect(shortageBin(0, true)).toBe(1)
    expect(shortageBin(6, true)).toBe(1)
    expect(shortageBin(7, true)).toBe(2)
    expect(shortageBin(21, true)).toBe(4)
    expect(shortageBin(26, true)).toBe(5)
    expect(shortageBin(null, false)).toBeNull()
    expect(shortageBin(20, false)).toBeNull()
  })

  it('draws a county by its geographic designation, hatching one with only a population or facility designation', () => {
    expect(countyKind({ isGeographic: true, isDesignated: true })).toBe('geographic')
    expect(countyKind({ isGeographic: false, isDesignated: true })).toBe('other')
    expect(countyKind({ isGeographic: false, isDesignated: false })).toBe('none')
  })

  it('words the badge as a fact about the county, with the score', () => {
    expect(shortageBadgeText(14)).toBe('In a primary care shortage area (HRSA score 14)')
    expect(shortageBadgeText(null)).toBe('In a primary care shortage area')
    expect(shortageBadgeText(14, 'Whole')).toBe('In a primary care shortage area (HRSA score 14)')
    expect(shortageBadgeText(14, 'Partial')).toBe('Parts of this county are a primary care shortage area (HRSA score 14)')
  })

  it('keeps the three eligibility facts apart in the help text', () => {
    const text = SHORTAGE_HELP.join(' ')
    expect(text).toContain('Medicare 10%')
    expect(text).toContain('geographic HPSA')
    expect(text).toContain('NHSC-approved site')
    expect(text).toContain('multi-year')
    expect(text).toContain('Confirm')
  })

  it('offers primary care, mental health and dental tabs in that order', () => {
    expect(SHORTAGE_DISCIPLINES.map((d) => d.key)).toEqual(['Primary', 'Mental', 'Dental'])
  })

  it('formats a rural status, with a dash for unknown', () => {
    expect(ruralLabel('Partially Rural')).toBe('partially rural')
    expect(ruralLabel('Unknown')).toBe(NOT_PUBLISHED)
    expect(coverageLabel('Whole')).toBe('Whole county')
    expect(coverageLabel('Partial')).toBe('Parts of the county')
    expect(coverageLabel(null)).toBe(NOT_PUBLISHED)
    expect(ruralLabel(null)).toBe(NOT_PUBLISHED)
  })

  it('builds the geometry URL from the base path', () => {
    expect(countyGeometryUrl('tx')).toBe('/market/counties/TX.json')
    expect(countyGeometryUrl('TX', '/app')).toBe('/app/market/counties/TX.json')
  })
})
