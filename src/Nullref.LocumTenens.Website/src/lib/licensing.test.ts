import { describe, expect, it } from 'vitest'
import {
  PATH_LEGEND,
  PATH_ORDER,
  compactKindExplainer,
  countByPath,
  describePath,
  formatAsOf,
  formatFee,
  formatTypicalDays,
  isUsableRoute,
  jobPathText,
  licensePathOf,
  memberStatusLabel,
  oldestAsOf,
  pathGlyph,
  pathMapClass,
  pathTone,
  requirementJsonLd,
  splitMembers,
} from './licensing'
import type { LicensePath, StateLicensingRequirement } from './api'
import { layoutTiles } from './tileGrid'

const base = {
  stateName: 'Texas',
  compactName: 'Interstate Medical Licensure Compact',
  compactCode: 'IMLC',
  compactNotes: null,
  possibleIfHomeStateIsMember: false,
  requirement: null,
}

describe('map colour mapping', () => {
  it('gives every path its own class, and a standard application that might be sped up its own', () => {
    const classes = PATH_ORDER.map((p) => pathMapClass(p))
    expect(new Set(classes).size).toBe(PATH_ORDER.length)
    expect(pathMapClass('StandardApplication', true)).toBe('lp-possible')
    expect(pathMapClass('StandardApplication', false)).toBe('lp-standard')
    // The flag only matters for a standard application.
    expect(pathMapClass('CompactExpedited', true)).toBe('lp-expedited')
  })

  it('is green only for the two paths that are actual licenses', () => {
    const green = PATH_ORDER.filter((p) => pathTone(p) === 'green')
    expect(green).toEqual(['AlreadyLicensed', 'CoveredByMultistate'])
    expect(pathTone('CompactExpedited')).toBe('amber')
    expect(pathTone('CompactPrivilege')).toBe('blue')
  })

  it('draws a distinct mark on every tile so colour is never the only signal', () => {
    expect(new Set(PATH_ORDER.map(pathGlyph)).size).toBe(PATH_ORDER.length)
  })

  it('counts results by path, including zeros', () => {
    const counts = countByPath([{ path: 'AlreadyLicensed' }, { path: 'AlreadyLicensed' }, { path: 'NotAvailable' }])
    expect(counts.AlreadyLicensed).toBe(2)
    expect(counts.NotAvailable).toBe(1)
    expect(counts.CompactExpedited).toBe(0)
  })
})

describe('path wording', () => {
  it('never calls an expedited route licensed', () => {
    const d = describePath({ ...base, path: 'CompactExpedited' })
    expect(d.headline).not.toMatch(/licensed in|covered/i)
    expect(d.detail).toMatch(/separate Texas license/)
    expect(d.detail).toMatch(/not licensed there until/)
  })

  it('calls a privilege a privilege, not a license, and carries its limits', () => {
    const d = describePath({ ...base, compactName: 'PSYPACT', path: 'CompactPrivilege', compactNotes: 'telehealth only' })
    expect(d.headline).toMatch(/privilege/i)
    expect(d.detail).toMatch(/not a Texas license/)
    expect(d.detail).toMatch(/telehealth only/)
  })

  it('says a multistate license covers the state, and only that path says so', () => {
    expect(describePath({ ...base, path: 'CoveredByMultistate' }).detail).toMatch(/valid here/)
    for (const p of PATH_ORDER.filter((x) => x !== 'CoveredByMultistate')) {
      expect(describePath({ ...base, path: p }).detail).not.toMatch(/valid here/)
    }
  })

  it('only mentions "licensed in" for AlreadyLicensed', () => {
    for (const p of PATH_ORDER) {
      const headline = describePath({ ...base, path: p }).headline
      expect(/^Licensed in/.test(headline)).toBe(p === 'AlreadyLicensed')
    }
  })

  it('includes typical days on an expedited route only when the requirement has them', () => {
    const withDays = describePath({
      ...base,
      path: 'CompactExpedited',
      requirement: { typicalProcessingDaysLow: 30, typicalProcessingDaysHigh: 60 } as StateLicensingRequirement,
    })
    expect(withDays.detail).toContain('typically 30–60 days')
    const without = describePath({
      ...base,
      path: 'CompactExpedited',
      requirement: { typicalProcessingDaysLow: null, typicalProcessingDaysHigh: null } as StateLicensingRequirement,
    })
    expect(without.detail).not.toMatch(/typically/)
  })

  it('offers a possible compact on a standard application only as a maybe', () => {
    const d = describePath({ ...base, path: 'StandardApplication', possibleIfHomeStateIsMember: true })
    expect(d.detail).toMatch(/could make this faster if your home state is a member/)
  })

  it('has a legend entry, in plain words, for every path', () => {
    expect(PATH_LEGEND.map((l) => l.path)).toEqual(PATH_ORDER)
    for (const l of PATH_LEGEND) expect(l.text.length).toBeGreaterThan(20)
  })

  it('explains each compact kind differently', () => {
    const texts = (['MultistateLicense', 'ExpeditedLicense', 'PracticePrivilege'] as const).map(compactKindExplainer)
    expect(new Set(texts).size).toBe(3)
  })
})

describe('job page path text', () => {
  const cases: [LicensePath, string | null][] = [
    ['AlreadyLicensed', "You're licensed here"],
    ['CoveredByMultistate', 'Your compact license covers this state'],
    ['StandardApplication', 'Needs a Texas license'],
    ['NotAvailable', null],
  ]
  it.each(cases)('%s', (path, expected) => {
    expect(jobPathText(path, 'Texas')).toBe(expected)
  })

  it('reads null or undefined as nothing to say', () => {
    expect(jobPathText(null, 'Texas')).toBeNull()
    expect(jobPathText(undefined, 'Texas')).toBeNull()
  })

  it('adds the IMLC days only when both numbers exist', () => {
    expect(
      jobPathText('CompactExpedited', 'Texas', {
        compactCode: 'IMLC',
        requirement: { typicalProcessingDaysLow: 30, typicalProcessingDaysHigh: 60 },
      }),
    ).toBe('Eligible through IMLC, typically 30–60 days')
    expect(jobPathText('CompactExpedited', 'Texas', { compactCode: 'IMLC', requirement: null })).toBe(
      'Eligible through IMLC',
    )
  })

  it('reads the path off a job whether or not the generated type has the field', () => {
    expect(licensePathOf({ licensePathForCaller: 'AlreadyLicensed' })).toBe('AlreadyLicensed')
    expect(licensePathOf({})).toBeNull()
    expect(licensePathOf({ licensePathForCaller: null })).toBeNull()
  })
})

describe('numbers and dates', () => {
  it('never shows a zero or missing fee', () => {
    expect(formatFee(null)).toBeNull()
    expect(formatFee(undefined)).toBeNull()
    expect(formatFee(0)).toBeNull()
    expect(formatFee(450)).toBe('$450')
    expect(formatFee(1250.5)).toBe('$1,250.50')
  })

  it('formats typical days, and omits what is not recorded', () => {
    expect(formatTypicalDays(30, 60)).toBe('30–60 days')
    expect(formatTypicalDays(60, 30)).toBe('30–60 days')
    expect(formatTypicalDays(45, 45)).toBe('about 45 days')
    expect(formatTypicalDays(null, 60)).toBe('up to 60 days')
    expect(formatTypicalDays(14, null)).toBe('at least 14 days')
    expect(formatTypicalDays(null, null)).toBeNull()
    expect(formatTypicalDays(0, 0)).toBeNull()
  })

  it('formats an as-of date without a time-zone shift', () => {
    expect(formatAsOf('2026-03-01')).toBe('March 1, 2026')
    expect(formatAsOf('2026-12-31T00:00:00')).toBe('December 31, 2026')
    expect(formatAsOf(null)).toBeNull()
    expect(formatAsOf('soon')).toBeNull()
  })

  it('takes the oldest date, because a page is only as fresh as its oldest row', () => {
    expect(oldestAsOf(['2026-05-01', null, '2026-02-10', undefined])).toBe('2026-02-10')
    expect(oldestAsOf([null])).toBeNull()
  })
})

describe('compact membership', () => {
  it('treats only Issuing as a route', () => {
    expect(isUsableRoute('Issuing')).toBe(true)
    for (const s of ['Enacted', 'Implementing', 'Withdrawn'] as const) expect(isUsableRoute(s)).toBe(false)
    expect(memberStatusLabel('Enacted')).toMatch(/^Coming/)
    expect(memberStatusLabel('Implementing')).toMatch(/^Coming/)
  })

  it('splits members into issuing, coming and withdrawn', () => {
    const member = (stateAbbr: string, status: 'Issuing' | 'Enacted' | 'Implementing' | 'Withdrawn') =>
      ({ stateAbbr, stateName: stateAbbr, status, sourceUrl: '', asOfDate: '2026-01-01' })
    const split = splitMembers({
      members: [member('TX', 'Issuing'), member('NY', 'Enacted'), member('OH', 'Implementing'), member('RI', 'Withdrawn')],
    })
    expect(split.issuing.map((m) => m.stateAbbr)).toEqual(['TX'])
    expect(split.coming.map((m) => m.stateAbbr)).toEqual(['NY', 'OH'])
    expect(split.withdrawn.map((m) => m.stateAbbr)).toEqual(['RI'])
  })
})

describe('JSON-LD', () => {
  const requirement: StateLicensingRequirement = {
    boardName: 'Texas Medical Board',
    boardUrl: 'https://www.tmb.state.tx.us',
    applicationFeeUsd: null,
    typicalProcessingDaysLow: null,
    typicalProcessingDaysHigh: null,
    temporaryLicenseAvailable: false,
    requiresJurisprudenceExam: false,
    requiresFingerprints: false,
    sourceUrl: 'https://example.org',
    asOfDate: '2026-03-01',
  }

  it('omits the offer when no fee is recorded', () => {
    const ld = requirementJsonLd({ url: 'https://x/y', disciplineName: 'Physician', stateName: 'Texas', requirement }) as {
      mainEntity: Record<string, unknown>
      dateModified: string
    }
    expect(ld.mainEntity.offers).toBeUndefined()
    expect(ld.dateModified).toBe('2026-03-01')
  })

  it('includes the fee when there is one', () => {
    const ld = requirementJsonLd({
      url: 'https://x/y',
      disciplineName: 'Physician',
      stateName: 'Texas',
      requirement: { ...requirement, applicationFeeUsd: 900 },
    }) as { mainEntity: { offers: { price: string } } }
    expect(ld.mainEntity.offers.price).toBe('900')
  })
})

describe('tile grid', () => {
  it('places the 50 states and DC on distinct cells', () => {
    const abbrs = 'AL AK AZ AR CA CO CT DE DC FL GA HI ID IL IN IA KS KY LA ME MD MA MI MN MS MO MT NE NV NH NJ NM NY NC ND OH OK OR PA RI SC SD TN TX UT VT VA WA WV WI WY'.split(' ')
    const { tiles, rows } = layoutTiles(abbrs)
    expect(tiles).toHaveLength(51)
    expect(new Set(tiles.map((t) => `${t.col},${t.row}`)).size).toBe(51)
    expect(rows).toBe(8)
  })

  it('wraps locations the grid does not know about underneath, never dropping them', () => {
    const { tiles, rows } = layoutTiles(['TX', 'PR', 'GU', 'AA', 'TX'])
    expect(tiles.map((t) => t.abbr).sort()).toEqual(['AA', 'GU', 'PR', 'TX'])
    expect(rows).toBeGreaterThan(8)
    const pr = tiles.find((t) => t.abbr === 'PR')
    expect(pr?.row).toBeGreaterThan(7)
  })
})
