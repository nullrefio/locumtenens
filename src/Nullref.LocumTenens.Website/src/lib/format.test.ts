import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  durationLabel,
  formatDate,
  formatDuration,
  formatLongDate,
  formatNumber,
  formatPay,
  formatPosted,
  formatRelative,
  initials,
  parseApiDate,
  payUnitLabel,
  statusClass,
  statusHeadline,
  toInputDate,
} from './format'

describe('formatPay', () => {
  it('always carries the unit suffix', () => {
    expect(formatPay(350, 'Hour')).toBe('$350/hr')
    expect(formatPay(2800, 'Day')).toBe('$2,800/day')
    expect(formatPay(9500, 'Week')).toBe('$9,500/wk')
    expect(formatPay(395000, 'Year')).toBe('$395,000/yr')
  })

  it('shows a range only when the maximum is above the minimum', () => {
    expect(formatPay(300, 'Hour', 350)).toBe('$300 – $350/hr')
    expect(formatPay(300, 'Hour', 300)).toBe('$300/hr')
    expect(formatPay(300, 'Hour', 250)).toBe('$300/hr')
    expect(formatPay(300, 'Hour', null)).toBe('$300/hr')
  })

  it('rounds to whole dollars', () => {
    expect(formatPay(99.6, 'Hour')).toBe('$100/hr')
    expect(formatPay(120.4, 'Hour', 150.5)).toBe('$120 – $151/hr')
  })
})

describe('payUnitLabel', () => {
  it('names each unit', () => {
    expect(payUnitLabel('Hour')).toBe('Hourly rate')
    expect(payUnitLabel('Day')).toBe('Daily rate')
    expect(payUnitLabel('Week')).toBe('Weekly rate')
    expect(payUnitLabel('Year')).toBe('Annual salary')
  })
})

describe('formatNumber', () => {
  it('groups thousands', () => {
    expect(formatNumber(1234567)).toBe('1,234,567')
    expect(formatNumber(0)).toBe('0')
  })

  it('shows a dash for missing values', () => {
    expect(formatNumber(null)).toBe('—')
    expect(formatNumber(undefined)).toBe('—')
    expect(formatNumber(Number.NaN)).toBe('—')
  })
})

describe('parseApiDate', () => {
  it('treats a zone-less API timestamp as UTC', () => {
    expect(parseApiDate('2026-01-02T03:04:05')?.toISOString()).toBe('2026-01-02T03:04:05.000Z')
  })

  it('keeps an explicit zone', () => {
    expect(parseApiDate('2026-01-02T03:04:05Z')?.toISOString()).toBe('2026-01-02T03:04:05.000Z')
    expect(parseApiDate('2026-01-02T03:04:05+02:00')?.toISOString()).toBe(
      '2026-01-02T01:04:05.000Z',
    )
  })

  it('returns null for empty or unparseable input', () => {
    expect(parseApiDate(null)).toBeNull()
    expect(parseApiDate(undefined)).toBeNull()
    expect(parseApiDate('')).toBeNull()
    expect(parseApiDate('not a date')).toBeNull()
  })
})

describe('formatDate / formatLongDate', () => {
  it('formats in UTC so a late-evening timestamp does not slip a day', () => {
    expect(formatDate('2026-03-05T23:30:00')).toBe('Mar 5, 2026')
    expect(formatLongDate('2026-03-05T23:30:00')).toBe('Mar 5, 2026')
  })

  it('falls back when there is no date', () => {
    expect(formatDate(null)).toBe('Ongoing')
    expect(formatDate(undefined, 'TBD')).toBe('TBD')
    expect(formatLongDate('')).toBe('Ongoing')
  })
})

describe('formatRelative', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date('2026-09-24T12:00:00Z'))
  })
  afterEach(() => {
    vi.useRealTimers()
  })

  it('describes recent dates in words', () => {
    expect(formatRelative('2026-09-24T08:00:00')).toBe('Today')
    expect(formatRelative('2026-09-25T08:00:00')).toBe('Today')
    expect(formatRelative('2026-09-23T11:00:00')).toBe('Yesterday')
    expect(formatRelative('2026-09-19T12:00:00')).toBe('5 days ago')
    expect(formatRelative('2026-08-26T12:00:00')).toBe('29 days ago')
  })

  it('switches to a calendar date after 30 days', () => {
    expect(formatRelative('2026-08-10T12:00:00')).toBe('Aug 10, 2026')
  })

  it('falls back when there is no date', () => {
    expect(formatRelative(null)).toBe('—')
    expect(formatRelative('', 'never')).toBe('never')
  })
})

describe('formatPosted', () => {
  it('buckets by age', () => {
    expect(formatPosted(-1)).toBe('Posted today')
    expect(formatPosted(0)).toBe('Posted today')
    expect(formatPosted(1)).toBe('Posted yesterday')
    expect(formatPosted(6)).toBe('Posted 6 days ago')
    expect(formatPosted(7)).toBe('Posted last week')
    expect(formatPosted(13)).toBe('Posted last week')
    expect(formatPosted(14)).toBe('Posted 2 weeks ago')
    expect(formatPosted(20)).toBe('Posted 2 weeks ago')
    expect(formatPosted(21)).toBe('Posted 3 weeks ago')
  })
})

describe('formatDuration / durationLabel', () => {
  it('returns null for a posting with no length', () => {
    expect(formatDuration({ durationWeeks: 0 })).toBeNull()
    expect(formatDuration({ durationWeeks: -2 })).toBeNull()
  })

  it('pluralizes weeks', () => {
    expect(formatDuration({ durationWeeks: 1 })).toBe('1 week')
    expect(formatDuration({ durationWeeks: 13 })).toBe('13 weeks')
  })

  it('falls back to the job type only when there is no length', () => {
    expect(durationLabel({ durationWeeks: 0, jobType: 'Permanent' })).toBe('Permanent')
    expect(durationLabel({ durationWeeks: 13, jobType: 'Locum Tenens' })).toBe('13 weeks')
  })
})

describe('initials', () => {
  it('takes the first letter of the first two words, upper-cased', () => {
    expect(initials('Jane  van Doe')).toBe('JV')
    expect(initials('  ada ')).toBe('A')
    expect(initials('')).toBe('')
  })
})

describe('application status', () => {
  it('builds the CSS class from the enum string', () => {
    expect(statusClass('Interviewing')).toBe('status status-interviewing')
    expect(statusClass('New')).toBe('status status-new')
  })

  it("reads each status from the clinician's side", () => {
    expect(statusHeadline('New')).toBe('Submitted')
    expect(statusHeadline('Reviewed')).toBe('Reviewed by the facility')
    expect(statusHeadline('Interviewing')).toBe('Interviewing')
    expect(statusHeadline('Offer')).toBe('Offer extended')
    expect(statusHeadline('Hired')).toBe('Hired')
  })
})

describe('toInputDate', () => {
  it('gives the UTC calendar date for an <input type="date">', () => {
    expect(toInputDate('2026-03-05T23:30:00')).toBe('2026-03-05')
    expect(toInputDate(null)).toBe('')
    expect(toInputDate('garbage')).toBe('')
  })
})
