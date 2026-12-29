import { describe, expect, it } from 'vitest'
import {
  demoPayFactorText,
  formatHourly,
  hasStaffBand,
  hourlyAxis,
  projectionHeadline,
  rentVsStipendText,
  toHourly,
  weeklyFromMonthly,
  worthHereText,
} from './payContext'

const pt = (year: number, supply: number | null, demand: number | null) => ({ year, supply, demand, adequacy: supply != null && demand ? supply / demand : null })

describe('toHourly', () => {
  it('divides by the unit the way the API does', () => {
    expect(toHourly(150, 'Hour')).toBe(150)
    expect(toHourly(1000, 'Day')).toBe(111.11)
    expect(toHourly(4800, 'Week')).toBe(120)
    expect(toHourly(165000, 'Year')).toBe(79.33)
  })
  it('has no figure for no pay', () => {
    expect(toHourly(null, 'Year')).toBeNull()
    expect(toHourly(undefined, 'Hour')).toBeNull()
  })
})

describe('formatHourly', () => {
  it('shows cents under a hundred and whole dollars above, and a dash for nothing', () => {
    expect(formatHourly(79.33)).toBe('$79.33/h')
    expect(formatHourly(60)).toBe('$60/h')
    expect(formatHourly(188.4)).toBe('$188/h')
    expect(formatHourly(null)).toBe('—')
  })
})

describe('projectionHeadline', () => {
  it('names a shortfall in FTEs and percent of demand', () => {
    const h = projectionHeadline([pt(2037, 900, 1000), pt(2038, 8300, 10000)])
    expect(h).toMatchObject({ kind: 'short', year: 2038, ftes: 1700, percent: 17 })
    expect(h?.text).toBe('short 1,700 FTEs (17%) in 2038')
  })
  it('names a surplus', () => {
    expect(projectionHeadline([pt(2038, 10300, 10000)])?.text).toBe('surplus of 300 FTEs (3%) in 2038')
  })
  it('calls a gap under half a percent balanced', () => {
    expect(projectionHeadline([pt(2038, 9980, 10000)])?.kind).toBe('balanced')
  })
  it('uses the last year that has both figures and is null without any', () => {
    expect(projectionHeadline([pt(2037, 90, 100), pt(2038, null, 100)])?.year).toBe(2037)
    expect(projectionHeadline([pt(2038, null, null)])).toBeNull()
    expect(projectionHeadline([])).toBeNull()
  })
})

describe('hourlyAxis', () => {
  it('covers every value with round ticks', () => {
    const axis = hourlyAxis([62, 80, 95, null, 140])
    expect(axis.min).toBeLessThanOrEqual(62)
    expect(axis.max).toBeGreaterThanOrEqual(140)
    expect(axis.ticks.length).toBeGreaterThan(2)
    for (const tick of axis.ticks) expect(tick).toBeGreaterThanOrEqual(axis.min)
  })
  it('has a default for nothing', () => {
    expect(hourlyAxis([null, undefined]).ticks.length).toBeGreaterThan(1)
  })
})

describe('worthHereText', () => {
  it('needs the parity and the advertised median', () => {
    expect(worthHereText({ stateName: 'Texas', statePriceParity: null, advertisedHourlyMedian: 100, advertisedMedianAtNationalPrices: 110 })).toBeNull()
    const text = worthHereText({ stateName: 'Texas', statePriceParity: 91.2, advertisedHourlyMedian: 100, advertisedMedianAtNationalPrices: 109.65 })
    expect(text).toContain('Texas')
    expect(text).toContain('91.2')
    expect(text).toContain('$100/h')
    expect(text).toContain('$110/h')
  })
})

describe('demoPayFactorText', () => {
  it('says demo pay is scaled by the state-to-national ratio', () => {
    const text = demoPayFactorText({ demoPayFactor: 1.08, demoPayFactorIsFallback: false, occupationTitle: 'Nurse Practitioners', stateName: 'Texas' })
    expect(text).toContain('Demo pay in this state is scaled by')
    expect(text).toContain('nurse practitioners')
    expect(text).toContain('×1.08')
  })
  it('says so when the all-practitioners ratio stood in', () => {
    const text = demoPayFactorText({ demoPayFactor: 0.97, demoPayFactorIsFallback: true, occupationTitle: 'Anesthesiologists', stateName: 'Wyoming' })
    expect(text).toContain('publishes no Wyoming median')
    expect(text).toContain('all healthcare practitioners')
  })
  it('is silent without a factor', () => {
    expect(demoPayFactorText({ demoPayFactor: null, demoPayFactorIsFallback: false, occupationTitle: null, stateName: null })).toBeNull()
  })
})

describe('hasStaffBand', () => {
  it('needs all three percentiles', () => {
    expect(hasStaffBand({ staffHourlyP25: 1, staffHourlyMedian: 2, staffHourlyP75: 3 })).toBe(true)
    expect(hasStaffBand({ staffHourlyP25: 1, staffHourlyMedian: null, staffHourlyP75: 3 })).toBe(false)
  })
})

describe('rent against the housing stipend', () => {
  it('turns monthly rent into a weekly figure (x12 / 52)', () => {
    expect(weeklyFromMonthly(1300)).toBe(300)
  })
  it('labels the figure as the all-renter median, not furnished short-term housing', () => {
    const text = rentVsStipendText(1300, 1200)
    expect(text).toContain('median gross rent for all renters')
    expect(text).toContain('not the price of furnished short-term housing')
    expect(text).toContain('$1,200 a week')
  })
  it('is silent without a rent and leaves the stipend out when none is entered', () => {
    expect(rentVsStipendText(null, 1200)).toBeNull()
    expect(rentVsStipendText(1300, null)).not.toContain('stipend is')
  })
})
