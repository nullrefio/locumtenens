import { describe, expect, it } from 'vitest'
import {
  BLANK_CALCULATOR,
  bandLabel,
  bandTone,
  buildCalculatorInput,
  calculatorFromJob,
  calculatorIssue,
  calculatorKey,
  fallbackNote,
  formatAsOf,
  formatDollars,
  formatDollarsAndCents,
  formatMedian,
  formatTypicalRange,
  isNonConus,
  parseHours,
  weekLabel,
} from './pay'
import type { CalculatorForm } from './pay'
import type { RateBenchmark } from './types'

const benchmark = (over: Partial<RateBenchmark> = {}): RateBenchmark =>
  ({
    hasData: true,
    compUnit: 'Hour',
    level: 'Requested',
    postingCount: 12,
    p25: 85,
    median: 98.5,
    p75: 110,
    minimumPostings: 5,
    ...over,
  }) as RateBenchmark

const form = (over: Partial<CalculatorForm> = {}): CalculatorForm => ({ ...BLANK_CALCULATOR, rate: '50', ...over })

describe('typical range formatting', () => {
  it('shows the 25th–75th percentile in the market unit', () => {
    expect(formatTypicalRange(benchmark())).toBe('$85 – $110/hr')
    expect(formatTypicalRange(benchmark({ compUnit: 'Week', p25: 2800, p75: 3400 }))).toBe('$2,800 – $3,400/wk')
    expect(formatTypicalRange(benchmark({ compUnit: 'Year', p25: 210000, p75: 260000 }))).toBe('$210,000 – $260,000/yr')
  })

  it('shows the median on its own', () => {
    expect(formatMedian(benchmark())).toBe('$99/hr')
  })

  it('never invents a number for a market without data', () => {
    expect(formatTypicalRange(benchmark({ hasData: false, p25: null, p75: null }))).toBeNull()
    expect(formatMedian(benchmark({ hasData: false, median: null }))).toBeNull()
    // A "has data" answer missing a bound is still not a range.
    expect(formatTypicalRange(benchmark({ p75: null }))).toBeNull()
  })

  it('collapses to one figure when the bounds are equal', () => {
    expect(formatTypicalRange(benchmark({ p25: 90, p75: 90 }))).toBe('$90/hr')
  })
})

describe('money formatting', () => {
  it('rounds whole dollars and keeps cents where asked', () => {
    expect(formatDollars(2800)).toBe('$2,800')
    expect(formatDollars(2799.6)).toBe('$2,800')
    expect(formatDollarsAndCents(77.7777)).toBe('$77.78')
    expect(formatDollarsAndCents(50)).toBe('$50.00')
  })

  it('shows a dash, never zero, for a missing value', () => {
    expect(formatDollars(null)).toBe('—')
    expect(formatDollars(undefined)).toBe('—')
    expect(formatDollars(Number.NaN)).toBe('—')
    expect(formatDollarsAndCents(null)).toBe('—')
  })
})

describe('fallback wording', () => {
  const names = { minimumPostings: 5, disciplineName: 'Nurse Practitioner', specialtyName: 'Allergy', stateName: 'Ohio' }

  it('says nothing when the market asked for had enough postings', () => {
    expect(fallbackNote('Requested', { specialty: 'Allergy', state: 'Ohio' }, names)).toBeNull()
    expect(fallbackNote(null, {}, names)).toBeNull()
  })

  it('names the credential-in-state market it widened to', () => {
    const note = fallbackNote('DisciplineInState', { specialty: 'Allergy', state: 'Ohio' }, names)
    expect(note).toContain('fewer than 5 postings for Allergy in Ohio')
    expect(note).toContain('all Nurse Practitioner postings in Ohio')
  })

  it('names the national market it widened to', () => {
    const note = fallbackNote('SpecialtyNationally', { specialty: 'Allergy', state: 'Ohio' }, names)
    expect(note).toContain('Allergy postings nationwide')
  })
})

describe('dates', () => {
  it('formats API dates without shifting the day', () => {
    expect(formatAsOf('2026-10-24')).toBe('Oct 24, 2026')
    expect(formatAsOf('2026-10-24T00:00:00')).toBe('Oct 24, 2026')
    expect(formatAsOf(null)).toBe('')
    expect(weekLabel('2026-10-05')).toBe('Oct 5')
  })
})

describe('the rate check bands', () => {
  it('words each band and the no-data case', () => {
    expect(bandLabel('Low')).toBe('Below the typical range')
    expect(bandLabel('Typical')).toBe('Within the typical range')
    expect(bandLabel('High')).toBe('Above the typical range')
    expect(bandLabel(null)).toBe('Not enough data to compare')
  })

  it('does not colour a missing comparison as good or bad', () => {
    expect(bandTone('Low')).toBe('amber')
    expect(bandTone('Typical')).toBe('green')
    expect(bandTone(undefined)).toBe('neutral')
  })
})

describe('the federal per diem', () => {
  it('has no reference for Alaska, Hawaii and the territories', () => {
    for (const abbr of ['AK', 'hi', 'PR', 'GU', 'VI', 'AS', 'MP']) expect(isNonConus(abbr)).toBe(true)
    expect(isNonConus('TX')).toBe(false)
    expect(isNonConus(null)).toBe(false)
  })
})

describe('calculator validation', () => {
  it('is quiet until a rate is typed', () => {
    expect(calculatorIssue(form({ rate: '' }))).toBeNull()
    expect(buildCalculatorInput(form({ rate: '' }))).toBeNull()
  })

  it('rejects a non-positive or non-numeric rate', () => {
    expect(calculatorIssue(form({ rate: '0' }))).toMatch(/positive/)
    expect(calculatorIssue(form({ rate: '-5' }))).toMatch(/positive/)
    expect(calculatorIssue(form({ rate: 'abc' }))).toMatch(/positive/)
  })

  it('applies the API limits to hours, weeks and stipends', () => {
    expect(calculatorIssue(form({ hoursPerWeek: '0' }))).toMatch(/Hours per week/)
    expect(calculatorIssue(form({ hoursPerWeek: '169' }))).toMatch(/Hours per week/)
    expect(calculatorIssue(form({ weeks: '0' }))).toMatch(/Weeks/)
    expect(calculatorIssue(form({ weeks: '105' }))).toMatch(/Weeks/)
    expect(calculatorIssue(form({ weeks: '12.5' }))).toMatch(/whole number/)
    expect(calculatorIssue(form({ housing: '-1' }))).toMatch(/Housing stipend/)
    expect(calculatorIssue(form({ meals: 'x' }))).toMatch(/Meals stipend/)
    expect(calculatorIssue(form())).toBeNull()
  })

  it('treats a blank stipend as zero and allows $ and commas in what is typed', () => {
    const input = buildCalculatorInput(form({ rate: '$1,980', mode: 'weekly', housing: '', meals: '$250' }))
    expect(input).toMatchObject({ weeklyTaxablePay: 1980, hourlyRate: null, housingStipendWeekly: 0, mealsStipendWeekly: 250 })
  })
})

describe('calculator request', () => {
  it('sends exactly one of hourly rate and weekly taxable pay', () => {
    const hourly = buildCalculatorInput(form({ mode: 'hourly' }))!
    expect(hourly.hourlyRate).toBe(50)
    expect(hourly.weeklyTaxablePay).toBeNull()
    const weekly = buildCalculatorInput(form({ mode: 'weekly' }))!
    expect(weekly.weeklyTaxablePay).toBe(50)
    expect(weekly.hourlyRate).toBeNull()
  })

  it('never asks the calculate endpoint for the per diem', () => {
    // The reference is fetched separately so it can never alter, or fail, the calculation.
    expect(buildCalculatorInput(form({ stateSlug: 'texas' }))!.useGsaReference).toBe(false)
  })

  it('keys the request by its whole content', () => {
    const a = calculatorKey(buildCalculatorInput(form()))
    const b = calculatorKey(buildCalculatorInput(form({ weeks: '14' })))
    expect(a).not.toBeNull()
    expect(a).not.toBe(b)
    expect(calculatorKey(null)).toBeNull()
  })
})

describe('pre-filling from a posting', () => {
  const job = { compUnit: 'Hour', compValue: 85, durationWeeks: 26, hoursPerWeek: '40', stateSlug: 'ohio', city: 'Dayton' } as const

  it('keeps an hourly rate hourly and reads the hours and weeks', () => {
    expect(calculatorFromJob(job)).toMatchObject({
      mode: 'hourly',
      rate: '85',
      hoursPerWeek: '40',
      weeks: '26',
      stateSlug: 'ohio',
      city: 'Dayton',
      housing: '',
      meals: '',
    })
  })

  it('keeps a weekly figure weekly', () => {
    expect(calculatorFromJob({ ...job, compUnit: 'Week', compValue: 3000 })).toMatchObject({ mode: 'weekly', rate: '3000' })
  })

  it('turns an annual salary into a weekly figure, and says nothing for a daily rate', () => {
    expect(calculatorFromJob({ ...job, compUnit: 'Year', compValue: 260000 })).toMatchObject({ mode: 'weekly', rate: '5000' })
    expect(calculatorFromJob({ ...job, compUnit: 'Day', compValue: 900 }).rate).toBe('')
  })

  it('falls back to the defaults when the posting does not say', () => {
    const f = calculatorFromJob({ ...job, hoursPerWeek: null, durationWeeks: 0 })
    expect(f.hoursPerWeek).toBe(BLANK_CALCULATOR.hoursPerWeek)
    expect(f.weeks).toBe(BLANK_CALCULATOR.weeks)
  })

  it('reads the leading number of free-text hours', () => {
    expect(parseHours('36')).toBe(36)
    expect(parseHours('36-40')).toBe(36)
    expect(parseHours('40 hrs')).toBe(40)
    expect(parseHours('varies')).toBeNull()
    expect(parseHours('0')).toBeNull()
    expect(parseHours(null)).toBeNull()
  })
})
