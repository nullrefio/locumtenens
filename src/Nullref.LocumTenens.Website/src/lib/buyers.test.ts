import { describe, expect, it } from 'vitest'
import { bandShare, claimedText, countyMethodText, countyShortageLines, formatDollarsShort, hospitalComparisonText, quarterLabel, ruralUrbanSentence } from './buyers'

describe('formatDollarsShort', () => {
  it('writes the size out and never prints a missing figure as zero', () => {
    expect(formatDollarsShort(1_234_000_000)).toBe('$1.2 billion')
    expect(formatDollarsShort(45_600_000)).toBe('$46 million')
    expect(formatDollarsShort(2_500_000)).toBe('$2.5 million')
    expect(formatDollarsShort(12_000)).toBe('$12,000')
    expect(formatDollarsShort(null)).toBe('—')
  })
})

describe('bandShare', () => {
  it('is a dash for an empty histogram', () => {
    expect(bandShare({ label: 'a', count: 0 }, [{ label: 'a', count: 0 }])).toBe('—')
    expect(bandShare({ label: 'a', count: 1 }, [{ label: 'a', count: 1 }, { label: 'b', count: 3 }])).toBe('25%')
  })
})

describe('claimedText', () => {
  it('says a blank line is none claimed', () => {
    expect(claimedText(40, 100)).toContain('counted as none claimed')
    expect(claimedText(0, 0)).toBe('—')
  })
})

describe('ruralUrbanSentence', () => {
  it('needs both shares', () => {
    expect(ruralUrbanSentence(0.04, null)).toBeNull()
    expect(ruralUrbanSentence(0.04, 0.06)).toBe('Rural hospitals spend 4.0% of salaries on contract labor, urban 6.0%.')
    expect(ruralUrbanSentence(0.05, 0.05)).toContain('about the same')
  })
})

describe('county wording', () => {
  it('names how the county was found', () => {
    expect(countyMethodText('city', 'Casper', 'WY')).toContain('Casper, WY')
    expect(countyMethodText('jobs', 'X', 'WY')).toContain('postings')
    expect(countyMethodText(null, 'X', 'WY')).toBeNull()
  })
  it('states the geographic designation apart from other kinds', () => {
    expect(countyShortageLines({ countyFips: null, primaryCare: null })).toEqual([])
    expect(countyShortageLines({ countyFips: '56025', primaryCare: null })).toEqual(['HRSA lists no primary care designation for this county.'])
    expect(countyShortageLines({ countyFips: '56025', primaryCare: { hasGeographic: false, otherScore: 12 } as never })).toEqual([
      'No geographic primary care shortage area.',
      'A population-group or facility designation also exists (score 12); it does not make the county a shortage area.',
    ])
    expect(countyShortageLines({ countyFips: '56025', primaryCare: { hasGeographic: true, geographicScore: 17, coverage: 'Partial' } as never })).toEqual([
      'Parts of this county are a primary care shortage area (HRSA score 17).',
    ])
  })
})

describe('hospitalComparisonText', () => {
  const base = { bedBand: '100 to 299 beds', widenedToState: false, hospitals: 12, median: 0.031, p25: 0.012, p75: 0.058, stateShare: null, nationalShare: null }
  it('reads the middle and the middle half with n', () => {
    expect(hospitalComparisonText(base as never, 'Texas')).toBe(
      'The middle hospital among 12 hospitals with 100 to 299 beds in Texas spends 3.1% of salaries on contract labor; the middle half spend between 1.2% and 5.8%.',
    )
  })
  it('says the group was widened and never invents a range from too few', () => {
    expect(hospitalComparisonText({ ...base, widenedToState: true } as never, 'Texas')).toContain('hospitals in Texas spends')
    expect(hospitalComparisonText({ ...base, hospitals: 3, median: null, p25: null, p75: null } as never, 'Texas')).toContain('Too few hospitals reported (3)')
  })
})

describe('quarterLabel', () => {
  it('reads a quarter the way people say it', () => {
    expect(quarterLabel('2026Q2')).toBe('Q2 2026')
    expect(quarterLabel('latest')).toBe('latest')
  })
})
