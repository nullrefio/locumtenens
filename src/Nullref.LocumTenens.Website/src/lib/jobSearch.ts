import { useCallback, useEffect, useMemo, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { searchJobs } from './api'
import type { JobQuery } from './api'
import type { JobListItem, Paged } from './types'

export type SortKey = 'newest' | 'oldest' | 'payHigh' | 'payLow' | 'startSoon' | 'title'

export const SORT_OPTIONS: { value: SortKey; label: string }[] = [
  { value: 'newest', label: 'Date: newest first' },
  { value: 'oldest', label: 'Date: oldest first' },
  { value: 'payHigh', label: 'Pay: high to low' },
  { value: 'payLow', label: 'Pay: low to high' },
  { value: 'startSoon', label: 'Start date: soonest' },
  { value: 'title', label: 'Title: A to Z' },
]

export const PAGE_SIZES = [25, 50, 100]

/**
 * The sort keys the API's `[Sortable]` attributes expose, in `field,direction`
 * form. Kept here rather than in the URL so the query string stays readable and
 * the API's field names are free to change without breaking saved links.
 */
const ORDER_BY: Record<SortKey, string> = {
  newest: 'postedDate,desc',
  oldest: 'postedDate,asc',
  payHigh: 'compValue,desc',
  payLow: 'compValue,asc',
  startSoon: 'startDate,asc',
  title: 'title,asc',
}

/**
 * Compensation ranges are only meaningful within one unit — a $50 hourly rate and
 * a $50,000 salary are not comparable on a single scale — so the UI requires a unit
 * before the pay inputs do anything, and the API rejects a range without one.
 */
export const COMP_UNITS: { value: string; label: string; max: number; step: number }[] = [
  { value: 'Hour', label: 'Per hour', max: 600, step: 5 },
  { value: 'Day', label: 'Per day', max: 5000, step: 50 },
  { value: 'Week', label: 'Per week', max: 20000, step: 100 },
  { value: 'Year', label: 'Per year', max: 900000, step: 5000 },
]

/**
 * The radius choices, in miles.
 *
 * Four of them, not a slider: a clinician thinks in "same city", "same metro",
 * "worth the drive", "worth relocating", and the API's own default for a bare
 * city search is 50, so that is the one preselected. The API caps a radius at 500
 * miles, which nothing here offers — a 500-mile radius is a state filter with
 * extra steps.
 */
export const RADIUS_OPTIONS = [25, 50, 100, 250]

/** What the API assumes when a city is given with no radius. Matches `JobListQueryModel.DefaultCityRadiusMiles`. */
export const DEFAULT_RADIUS_MILES = 50

export const POSTED_WINDOWS: { value: string; label: string; days: number | null }[] = [
  { value: '', label: 'Any time', days: null },
  { value: '7', label: 'Last 7 days', days: 7 },
  { value: '30', label: 'Last 30 days', days: 30 },
  { value: '90', label: 'Last 90 days', days: 90 },
]

export interface Filters {
  keywords: string
  /** A city, a "city, state" pair or a ZIP — whatever the visitor typed. The API geocodes it. */
  city: string
  /** Miles around `city` (or around the coordinates below, when the URL carries them). */
  radiusMiles: number | null
  /**
   * An origin the URL already carries, from a link built against a known place.
   * When both are set the API measures from them and never geocodes `city`, so the
   * same address always returns the same results — and it is the only case in which
   * this client can work out how far a posting is, because the API does not send
   * the origin back.
   */
  latitude: number | null
  longitude: number | null
  specialtyIds: string[]
  disciplineIds: string[]
  stateIds: string[]
  regionIds: string[]
  jobTypeIds: string[]
  compUnit: string
  compMin: number | null
  compMax: number | null
  durationMin: number | null
  durationMax: number | null
  postedWithin: string
  telehealthOnly: boolean
  /** Only postings in a county HRSA designates a primary care shortage area. */
  shortageOnly: boolean
  sort: SortKey
  pageSize: number
  page: number
}

export const EMPTY_FILTERS: Filters = {
  keywords: '',
  city: '',
  radiusMiles: null,
  latitude: null,
  longitude: null,
  specialtyIds: [],
  disciplineIds: [],
  stateIds: [],
  regionIds: [],
  jobTypeIds: [],
  compUnit: '',
  compMin: null,
  compMax: null,
  durationMin: null,
  durationMax: null,
  postedWithin: '',
  telehealthOnly: false,
  shortageOnly: false,
  sort: 'newest',
  pageSize: 25,
  page: 1,
}

function num(sp: URLSearchParams, key: string): number | null {
  const raw = sp.get(key)
  if (!raw) return null
  const value = Number(raw)
  return Number.isFinite(value) ? value : null
}

export function filtersFromParams(sp: URLSearchParams): Filters {
  const sort = sp.get('sort') as SortKey | null
  const pageSize = Number(sp.get('per'))
  const latitude = num(sp, 'lat')
  const longitude = num(sp, 'lng')
  return {
    keywords: sp.get('q') ?? '',
    city: sp.get('city') ?? '',
    radiusMiles: num(sp, 'radius'),
    // Read as a pair: the API rejects one without the other, and half a coordinate
    // is not a location this page could do anything useful with either.
    latitude: latitude !== null && longitude !== null ? latitude : null,
    longitude: latitude !== null && longitude !== null ? longitude : null,
    specialtyIds: sp.getAll('specialty'),
    disciplineIds: sp.getAll('discipline'),
    stateIds: sp.getAll('state'),
    regionIds: sp.getAll('region'),
    jobTypeIds: sp.getAll('type'),
    compUnit: sp.get('unit') ?? '',
    compMin: num(sp, 'payMin'),
    compMax: num(sp, 'payMax'),
    durationMin: num(sp, 'durMin'),
    durationMax: num(sp, 'durMax'),
    postedWithin: sp.get('posted') ?? '',
    telehealthOnly: sp.get('telehealth') === '1',
    shortageOnly: sp.get('shortage') === '1',
    sort: sort && sort in ORDER_BY ? sort : 'newest',
    pageSize: PAGE_SIZES.includes(pageSize) ? pageSize : 25,
    page: Math.max(1, num(sp, 'page') ?? 1),
  }
}

/** Only non-default values land in the URL, so a plain search has a clean address. */
export function filtersToParams(filters: Filters): URLSearchParams {
  const sp = new URLSearchParams()
  if (filters.keywords.trim()) sp.set('q', filters.keywords.trim())
  if (filters.city.trim()) sp.set('city', filters.city.trim())
  // A radius with nothing to measure from is not a filter, so it never reaches the
  // URL on its own — the API would reject it, and a stray `?radius=50` on an
  // otherwise unfiltered link would be silently meaningless.
  if (filters.radiusMiles !== null && hasOrigin(filters)) sp.set('radius', String(filters.radiusMiles))
  if (filters.latitude !== null && filters.longitude !== null) {
    sp.set('lat', String(filters.latitude))
    sp.set('lng', String(filters.longitude))
  }
  filters.specialtyIds.forEach((id) => sp.append('specialty', id))
  filters.disciplineIds.forEach((id) => sp.append('discipline', id))
  filters.stateIds.forEach((id) => sp.append('state', id))
  filters.regionIds.forEach((id) => sp.append('region', id))
  filters.jobTypeIds.forEach((id) => sp.append('type', id))
  if (filters.compUnit) sp.set('unit', filters.compUnit)
  if (filters.compMin !== null) sp.set('payMin', String(filters.compMin))
  if (filters.compMax !== null) sp.set('payMax', String(filters.compMax))
  if (filters.durationMin !== null) sp.set('durMin', String(filters.durationMin))
  if (filters.durationMax !== null) sp.set('durMax', String(filters.durationMax))
  if (filters.postedWithin) sp.set('posted', filters.postedWithin)
  if (filters.telehealthOnly) sp.set('telehealth', '1')
  if (filters.shortageOnly) sp.set('shortage', '1')
  if (filters.sort !== 'newest') sp.set('sort', filters.sort)
  if (filters.pageSize !== 25) sp.set('per', String(filters.pageSize))
  if (filters.page > 1) sp.set('page', String(filters.page))
  return sp
}

/**
 * Turns the UI's filter state into the API's query model.
 *
 * `locked` carries the filter a landing page has already applied — the specialty on
 * `/allergy-jobs`, the state on `/allergy-jobs/arkansas`. It is merged in here
 * rather than being written into the URL, which is what keeps the page's own
 * address clean and stops a visitor accidentally clearing the very thing the page
 * is about.
 */
export function toApiQuery(filters: Filters, locked?: Partial<JobQuery>): JobQuery {
  const query: JobQuery = {
    search: filters.keywords.trim() || undefined,
    city: filters.city.trim() || undefined,
    specialtyFilter: filters.specialtyIds.length ? filters.specialtyIds : undefined,
    disciplineFilter: filters.disciplineIds.length ? filters.disciplineIds : undefined,
    stateFilter: filters.stateIds.length ? filters.stateIds : undefined,
    regionFilter: filters.regionIds.length ? filters.regionIds : undefined,
    jobTypeFilter: filters.jobTypeIds.length ? filters.jobTypeIds : undefined,
    isTelehealth: filters.telehealthOnly ? true : undefined,
    shortageArea: filters.shortageOnly ? true : undefined,
    pageNumber: filters.page,
    pageSize: filters.pageSize,
    order: ORDER_BY[filters.sort],
  }

  // Coordinates travel as a pair, and the radius only goes with an origin — the
  // API validates all three of those rules and answers 422, which is the correct
  // behavior and not a message a visitor should ever have to read.
  if (filters.latitude !== null && filters.longitude !== null) {
    query.latitude = filters.latitude
    query.longitude = filters.longitude
  }
  if (filters.radiusMiles !== null && hasOrigin(filters)) query.radiusMiles = filters.radiusMiles

  // The pay range only goes over the wire once a unit is chosen; without one the
  // API rejects the request, which is the correct behavior and not a message the
  // user should ever have to see.
  if (filters.compUnit) {
    query.compUnitFilter = filters.compUnit
    if (filters.compMin !== null) query.compValueMin = filters.compMin
    if (filters.compMax !== null) query.compValueMax = filters.compMax
  }

  if (filters.durationMin !== null) query.durationWeeksMin = filters.durationMin
  if (filters.durationMax !== null) query.durationWeeksMax = filters.durationMax

  const window = POSTED_WINDOWS.find((w) => w.value === filters.postedWithin)
  if (window?.days) {
    const from = new Date()
    from.setDate(from.getDate() - window.days)
    query.postedDateFrom = from.toISOString().slice(0, 10)
  }

  return { ...query, ...locked }
}

export interface JobSearchState {
  filters: Filters
  setFilters: (next: Filters) => void
  patch: (partial: Partial<Filters>) => void
  reset: () => void
  setPage: (page: number) => void
  results: Paged<JobListItem> | null
  loading: boolean
  error: string | null
}

/**
 * The whole search, driven by the URL.
 *
 * Filter state lives in the query string rather than in component state, so a
 * result list is a shareable, bookmarkable, back-button-able address. That is worth
 * the extra plumbing on a job board specifically: "here is the search I ran" is a
 * link people send to each other.
 */
export function useJobSearch(locked?: Partial<JobQuery>): JobSearchState {
  const [searchParams, setSearchParams] = useSearchParams()
  const filters = useMemo(() => filtersFromParams(searchParams), [searchParams])

  const [results, setResults] = useState<Paged<JobListItem> | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  const lockedKey = JSON.stringify(locked ?? {})

  useEffect(() => {
    let cancelled = false
    setLoading(true)
    setError(null)

    searchJobs(toApiQuery(filters, locked))
      .then((page) => {
        if (cancelled) return
        setResults(page)
        setLoading(false)
      })
      .catch((err: Error) => {
        if (cancelled) return
        setError(err.message)
        setLoading(false)
      })

    return () => {
      cancelled = true
    }
    // `locked` is an object literal at most call sites, so it is compared by value.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [searchParams, lockedKey])

  const setFilters = useCallback(
    (next: Filters) => {
      setSearchParams(filtersToParams(next), { replace: false })
      if (typeof window !== 'undefined') window.scrollTo({ top: 0, behavior: 'smooth' })
    },
    [setSearchParams],
  )

  // Changing any filter returns to page 1. Staying on page 7 of a result set that
  // just shrank to two pages is the classic "no results" that is not really no
  // results.
  const patch = useCallback(
    (partial: Partial<Filters>) => {
      setFilters({ ...filters, ...partial, page: partial.page ?? 1 })
    },
    [filters, setFilters],
  )

  const reset = useCallback(() => setFilters(EMPTY_FILTERS), [setFilters])
  const setPage = useCallback((page: number) => setFilters({ ...filters, page }), [filters, setFilters])

  return { filters, setFilters, patch, reset, setPage, results, loading, error }
}

/** Something to measure a radius from: a place to geocode, or coordinates already in hand. */
export function hasOrigin(filters: Pick<Filters, 'city' | 'latitude' | 'longitude'>): boolean {
  return Boolean(filters.city.trim()) || (filters.latitude !== null && filters.longitude !== null)
}

/**
 * Whether a radius is actually being applied — a radius box with no place in it
 * filters nothing, and the results list must not claim a distance it cannot
 * measure.
 */
export function hasRadiusSearch(filters: Filters): boolean {
  return filters.radiusMiles !== null && hasOrigin(filters)
}

/** Whether anything beyond paging and sorting is applied — drives the "Clear all" affordance. */
export function hasActiveFilters(filters: Filters): boolean {
  return Boolean(
    filters.keywords ||
      filters.city ||
      (filters.latitude !== null && filters.longitude !== null) ||
      filters.specialtyIds.length ||
      filters.disciplineIds.length ||
      filters.stateIds.length ||
      filters.regionIds.length ||
      filters.jobTypeIds.length ||
      filters.compUnit ||
      filters.durationMin !== null ||
      filters.durationMax !== null ||
      filters.postedWithin ||
      filters.telehealthOnly ||
      filters.shortageOnly,
  )
}
