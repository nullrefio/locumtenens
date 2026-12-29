import { afterEach, describe, expect, it, vi } from 'vitest'
import {
  EMPTY_FILTERS,
  filtersFromParams,
  filtersToParams,
  hasActiveFilters,
  hasOrigin,
  hasRadiusSearch,
  toApiQuery,
} from './jobSearch'
import type { Filters } from './jobSearch'

const filters = (partial: Partial<Filters>): Filters => ({ ...EMPTY_FILTERS, ...partial })

describe('filtersFromParams', () => {
  it('reads an empty query string as the empty filter set', () => {
    expect(filtersFromParams(new URLSearchParams())).toEqual(EMPTY_FILTERS)
  })

  it('reads multi-valued filters as arrays', () => {
    const f = filtersFromParams(new URLSearchParams('specialty=a&specialty=b&state=ar&type=locum'))
    expect(f.specialtyIds).toEqual(['a', 'b'])
    expect(f.stateIds).toEqual(['ar'])
    expect(f.jobTypeIds).toEqual(['locum'])
  })

  it('drops half a coordinate pair', () => {
    expect(filtersFromParams(new URLSearchParams('lat=40.7'))).toMatchObject({
      latitude: null,
      longitude: null,
    })
    expect(filtersFromParams(new URLSearchParams('lng=-74'))).toMatchObject({
      latitude: null,
      longitude: null,
    })
    expect(filtersFromParams(new URLSearchParams('lat=40.7&lng=-74'))).toMatchObject({
      latitude: 40.7,
      longitude: -74,
    })
  })

  it('falls back to defaults for invalid values', () => {
    const f = filtersFromParams(
      new URLSearchParams('sort=bogus&per=30&page=0&payMin=abc&radius=&telehealth=true'),
    )
    expect(f.sort).toBe('newest')
    expect(f.pageSize).toBe(25)
    expect(f.page).toBe(1)
    expect(f.compMin).toBeNull()
    expect(f.radiusMiles).toBeNull()
    expect(f.telehealthOnly).toBe(false)
    expect(f.shortageOnly).toBe(false)
    expect(filtersFromParams(new URLSearchParams('page=-3')).page).toBe(1)
    expect(filtersFromParams(new URLSearchParams('page=abc')).page).toBe(1)
  })

  it('accepts the allowed page sizes and sort keys', () => {
    const f = filtersFromParams(new URLSearchParams('sort=payHigh&per=100&page=4&telehealth=1&shortage=1'))
    expect(f.sort).toBe('payHigh')
    expect(f.pageSize).toBe(100)
    expect(f.page).toBe(4)
    expect(f.telehealthOnly).toBe(true)
    expect(f.shortageOnly).toBe(true)
  })
})

describe('filtersToParams', () => {
  it('writes nothing for the empty filter set', () => {
    expect(filtersToParams(EMPTY_FILTERS).toString()).toBe('')
  })

  it('leaves default sort, page size and page out of the URL', () => {
    expect(filtersToParams(filters({ sort: 'newest', pageSize: 25, page: 1 })).toString()).toBe('')
  })

  it('trims free text', () => {
    const sp = filtersToParams(filters({ keywords: '  icu  ', city: ' Denver ' }))
    expect(sp.get('q')).toBe('icu')
    expect(sp.get('city')).toBe('Denver')
    expect(filtersToParams(filters({ keywords: '   ' })).has('q')).toBe(false)
  })

  it('never writes a radius without an origin', () => {
    expect(filtersToParams(filters({ radiusMiles: 50 })).has('radius')).toBe(false)
    expect(filtersToParams(filters({ radiusMiles: 50, city: '   ' })).has('radius')).toBe(false)
    expect(filtersToParams(filters({ radiusMiles: 50, city: 'Denver' })).get('radius')).toBe('50')
    expect(
      filtersToParams(filters({ radiusMiles: 100, latitude: 39.7, longitude: -105 })).get('radius'),
    ).toBe('100')
  })

  it('writes coordinates only as a pair', () => {
    const half = filtersToParams(filters({ latitude: 39.7 }))
    expect(half.has('lat')).toBe(false)
    expect(half.has('lng')).toBe(false)
  })
})

describe('query string round-trip', () => {
  it('reads back exactly what it wrote', () => {
    const full: Filters = {
      keywords: 'emergency',
      city: 'Denver, CO',
      radiusMiles: 100,
      latitude: 39.7392,
      longitude: -104.9903,
      specialtyIds: ['s1', 's2'],
      disciplineIds: ['d1'],
      stateIds: ['co', 'wy'],
      regionIds: ['west'],
      jobTypeIds: ['locum', 'perm'],
      compUnit: 'Hour',
      compMin: 200,
      compMax: 400,
      durationMin: 4,
      durationMax: 26,
      postedWithin: '30',
      telehealthOnly: true,
      shortageOnly: true,
      sort: 'startSoon',
      pageSize: 50,
      page: 3,
    }
    expect(filtersFromParams(filtersToParams(full))).toEqual(full)
  })

  it('round-trips the empty filter set', () => {
    expect(filtersFromParams(filtersToParams(EMPTY_FILTERS))).toEqual(EMPTY_FILTERS)
  })

  it('round-trips every sort key', () => {
    for (const sort of ['newest', 'oldest', 'payHigh', 'payLow', 'startSoon', 'title'] as const) {
      expect(filtersFromParams(filtersToParams(filters({ sort }))).sort).toBe(sort)
    }
  })
})

describe('toApiQuery', () => {
  afterEach(() => {
    vi.useRealTimers()
  })

  it('sends only paging and the default order for the empty filter set', () => {
    expect(toApiQuery(EMPTY_FILTERS)).toEqual({
      pageNumber: 1,
      pageSize: 25,
      order: 'postedDate,desc',
    })
  })

  it('maps each sort key to the API order', () => {
    expect(toApiQuery(filters({ sort: 'oldest' })).order).toBe('postedDate,asc')
    expect(toApiQuery(filters({ sort: 'payHigh' })).order).toBe('compValue,desc')
    expect(toApiQuery(filters({ sort: 'payLow' })).order).toBe('compValue,asc')
    expect(toApiQuery(filters({ sort: 'startSoon' })).order).toBe('startDate,asc')
    expect(toApiQuery(filters({ sort: 'title' })).order).toBe('title,asc')
  })

  it('maps the filter arrays and free text', () => {
    const q = toApiQuery(
      filters({
        keywords: ' icu ',
        city: ' 80202 ',
        specialtyIds: ['s1'],
        disciplineIds: ['d1'],
        stateIds: ['co'],
        regionIds: ['west'],
        jobTypeIds: ['locum'],
        telehealthOnly: true,
        shortageOnly: true,
        durationMin: 4,
        durationMax: 12,
        page: 2,
        pageSize: 50,
      }),
    )
    expect(q).toMatchObject({
      search: 'icu',
      city: '80202',
      specialtyFilter: ['s1'],
      disciplineFilter: ['d1'],
      stateFilter: ['co'],
      regionFilter: ['west'],
      jobTypeFilter: ['locum'],
      isTelehealth: true,
      shortageArea: true,
      durationWeeksMin: 4,
      durationWeeksMax: 12,
      pageNumber: 2,
      pageSize: 50,
    })
  })

  it('sends the pay range only once a unit is chosen', () => {
    const noUnit = toApiQuery(filters({ compMin: 100, compMax: 200 }))
    expect(noUnit.compUnitFilter).toBeUndefined()
    expect(noUnit.compValueMin).toBeUndefined()
    expect(noUnit.compValueMax).toBeUndefined()

    expect(toApiQuery(filters({ compUnit: 'Hour', compMin: 100, compMax: 200 }))).toMatchObject({
      compUnitFilter: 'Hour',
      compValueMin: 100,
      compValueMax: 200,
    })
  })

  it('sends a radius only with an origin, and coordinates only as a pair', () => {
    expect(toApiQuery(filters({ radiusMiles: 50 })).radiusMiles).toBeUndefined()
    expect(toApiQuery(filters({ radiusMiles: 50, city: 'Denver' })).radiusMiles).toBe(50)

    const half = toApiQuery(filters({ latitude: 39.7, radiusMiles: 50 }))
    expect(half.latitude).toBeUndefined()
    expect(half.radiusMiles).toBeUndefined()

    expect(toApiQuery(filters({ latitude: 39.7, longitude: -105, radiusMiles: 25 }))).toMatchObject(
      { latitude: 39.7, longitude: -105, radiusMiles: 25 },
    )
  })

  it('turns a posted-within window into a from-date', () => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date('2026-09-24T12:00:00Z'))
    expect(toApiQuery(filters({ postedWithin: '7' })).postedDateFrom).toBe('2026-09-17')
    expect(toApiQuery(filters({ postedWithin: '30' })).postedDateFrom).toBe('2026-08-25')
    expect(toApiQuery(filters({ postedWithin: '' })).postedDateFrom).toBeUndefined()
    expect(toApiQuery(filters({ postedWithin: '12' })).postedDateFrom).toBeUndefined()
  })

  describe('locked', () => {
    it("adds the landing page's filter to the query", () => {
      expect(toApiQuery(EMPTY_FILTERS, { specialtyFilter: ['allergy'] })).toEqual({
        pageNumber: 1,
        pageSize: 25,
        order: 'postedDate,desc',
        specialtyFilter: ['allergy'],
      })
    })

    it("wins over the visitor's own filter for the same field", () => {
      const q = toApiQuery(filters({ specialtyIds: ['cardiology'], stateIds: ['co'] }), {
        specialtyFilter: ['allergy'],
      })
      expect(q.specialtyFilter).toEqual(['allergy'])
      expect(q.stateFilter).toEqual(['co'])
    })

    it('never reaches the URL', () => {
      const f = filters({ keywords: 'icu' })
      toApiQuery(f, { stateFilter: ['ar'] })
      expect(filtersToParams(f).toString()).toBe('q=icu')
    })
  })
})

describe('origin and active-filter helpers', () => {
  it('hasOrigin needs a non-blank city or both coordinates', () => {
    expect(hasOrigin({ city: '', latitude: null, longitude: null })).toBe(false)
    expect(hasOrigin({ city: '  ', latitude: null, longitude: null })).toBe(false)
    expect(hasOrigin({ city: 'Denver', latitude: null, longitude: null })).toBe(true)
    expect(hasOrigin({ city: '', latitude: 39.7, longitude: null })).toBe(false)
    expect(hasOrigin({ city: '', latitude: 39.7, longitude: -105 })).toBe(true)
  })

  it('hasRadiusSearch needs both a radius and an origin', () => {
    expect(hasRadiusSearch(filters({ radiusMiles: 50 }))).toBe(false)
    expect(hasRadiusSearch(filters({ city: 'Denver' }))).toBe(false)
    expect(hasRadiusSearch(filters({ radiusMiles: 50, city: 'Denver' }))).toBe(true)
  })

  it('hasActiveFilters ignores sorting and paging', () => {
    expect(hasActiveFilters(EMPTY_FILTERS)).toBe(false)
    expect(hasActiveFilters(filters({ sort: 'payHigh', page: 3, pageSize: 100 }))).toBe(false)
  })

  it('hasActiveFilters sees each real filter', () => {
    const cases: Partial<Filters>[] = [
      { keywords: 'icu' },
      { city: 'Denver' },
      { latitude: 1, longitude: 2 },
      { specialtyIds: ['s'] },
      { disciplineIds: ['d'] },
      { stateIds: ['co'] },
      { regionIds: ['west'] },
      { jobTypeIds: ['locum'] },
      { compUnit: 'Hour' },
      { durationMin: 0 },
      { durationMax: 12 },
      { postedWithin: '7' },
      { telehealthOnly: true },
      { shortageOnly: true },
    ]
    for (const partial of cases) {
      expect(hasActiveFilters(filters(partial)), JSON.stringify(partial)).toBe(true)
    }
    expect(hasActiveFilters(filters({ latitude: 1 }))).toBe(false)
  })
})
