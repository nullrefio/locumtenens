import { useEffect, useState } from 'react'
import {
  calculatePay,
  checkRate,
  evaluateLicensePlan,
  fetchLicensingCompacts,
  fetchLicensingRequirement,
  fetchMyLicensePlan,
  fetchPerDiem,
  fetchCountyShortage,
  fetchLocationInsight,
  fetchMarketBrief,
  fetchPayContext,
  fetchProjection,
  fetchStateBuyers,
  fetchMarketProfessions,
  fetchMarketSources,
  fetchPostingsIndex,
  fetchShortagePay,
  fetchStateMetric,
  fetchRateBenchmark,
  fetchRateTrend,
  fetchUnderpriced,
} from './api'
import type { RateBenchmarkQuery } from './api'
import type { PayContext, Projection, StateBuyers, CountyShortage, LocationInsight, MarketBrief, MarketMetric, MarketProfession, MarketSource, PayCalculatorInput, PayCalculatorResult, PerDiem, PostingsIndex, RateBenchmark, RateCheck, RateCheckQuery, RateTrend, ShortageDiscipline, ShortagePay, StateMetric, UnderpricedJob } from './types'
import type {
  LicensePlanQuery,
  LicensePlanResult,
  LicensureCompact,
  StateLicensingRequirement,
} from './api'

/**
 * Data hooks. Pages read through these rather than calling `api.ts` from an effect, so a page
 * body carries no fetch plumbing and the loading and error states look the same everywhere.
 *
 * This is a small hand-rolled layer, not TanStack Query (the package is not installed; the
 * Tooling section of AGENTS.md names it as the eventual home). When it arrives, only this file
 * changes: each hook below keeps its signature.
 */

export interface AsyncState<T> {
  data: T | null
  error: string | null
  loading: boolean
}

interface Settled<T> {
  key: string
  data: T | null
  error: string | null
}

/**
 * Runs `load` whenever `key` changes; `null` means "do not fetch yet". The result is stored with
 * the key it answers, so a stale response can never be shown for a newer key and there is no
 * synchronous state reset inside the effect.
 */
export function useAsync<T>(key: string | null, load: () => Promise<T>): AsyncState<T> {
  const [settled, setSettled] = useState<Settled<T> | null>(null)

  useEffect(() => {
    if (key === null) return
    let cancelled = false
    load()
      .then((data) => {
        if (!cancelled) setSettled({ key, data, error: null })
      })
      .catch((err: Error) => {
        if (!cancelled) setSettled({ key, data: null, error: err.message })
      })
    return () => {
      cancelled = true
    }
    // `load` is rebuilt every render; `key` is what identifies the request.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key])

  const current = key !== null && settled?.key === key ? settled : null
  return {
    data: current?.data ?? null,
    error: current?.error ?? null,
    loading: key !== null && current === null,
  }
}

/** Every compact, or the ones covering one credential. */
export function useLicensingCompacts(disciplineSlug?: string): AsyncState<LicensureCompact[]> {
  return useAsync(`compacts:${disciplineSlug ?? '*'}`, () =>
    fetchLicensingCompacts(disciplineSlug).then((r) => r.items),
  )
}

/** Board, fee, timing, flags and compact routes for one credential in one state. */
export function useLicensingRequirement(
  disciplineSlug: string | null,
  stateSlug: string | null,
): AsyncState<StateLicensingRequirement> {
  const key = disciplineSlug && stateSlug ? `req:${disciplineSlug}:${stateSlug}` : null
  return useAsync(key, () => fetchLicensingRequirement(disciplineSlug ?? '', stateSlug ?? ''))
}

/** The anonymous planner. Re-evaluates whenever the credential, held states or home state change. */
export function useLicensePlan(query: LicensePlanQuery | null): AsyncState<LicensePlanResult> {
  const key = query
    ? `plan:${query.disciplineSlug}:${[...query.heldStateAbbrs].sort().join(',')}:${query.homeStateAbbr ?? ''}`
    : null
  return useAsync(key, () => evaluateLicensePlan(query as LicensePlanQuery))
}

/** The signed-in clinician's own plan, built from their license rows. */
export function useMyLicensePlan(
  token: string | null | undefined,
  disciplineSlug: string | null,
  /** Change it to force a reload, e.g. after the clinician adds or removes a license. */
  reloadKey: string | number = 0,
): AsyncState<LicensePlanResult> {
  const key = token && disciplineSlug ? `mine:${disciplineSlug}:${reloadKey}` : null
  return useAsync(key, () => fetchMyLicensePlan(token as string, disciplineSlug as string))
}

/* ------------------------------------------------------------ rate benchmarks */

const marketKey = (q: RateBenchmarkQuery) =>
  `${q.disciplineSlug ?? '*'}:${q.specialtySlug ?? '*'}:${q.stateSlug ?? '*'}:${q.compUnit ?? '*'}`

/** The typical range for a market. `null` waits (e.g. for the taxonomy to load). */
export function usePayBenchmark(query: RateBenchmarkQuery | null): AsyncState<RateBenchmark> {
  return useAsync(query ? `bench:${marketKey(query)}` : null, () => fetchRateBenchmark(query as RateBenchmarkQuery))
}

/** Weekly points for a market. */
/** The registry supply brief for a specialty (and state). Null query = nothing to load. */
export function useMarketBrief(query: { specialtySlug: string; state?: string } | null): AsyncState<MarketBrief> {
  return useAsync(query ? `market-brief:${query.specialtySlug}:${query.state ?? ''}` : null, () =>
    fetchMarketBrief(query as { specialtySlug: string; state?: string }),
  )
}

export function usePayTrend(query: RateBenchmarkQuery | null, weeks = 12): AsyncState<RateTrend> {
  return useAsync(query ? `trend:${marketKey(query)}:${weeks}` : null, () =>
    fetchRateTrend({ ...(query as RateBenchmarkQuery), weeks }),
  )
}

/** The calculator. `null` input waits; the key is the whole request, so results never cross inputs. */
export function usePayCalculation(input: PayCalculatorInput | null, key: string | null): AsyncState<PayCalculatorResult> {
  return useAsync(key ? `calc:${key}` : null, () => calculatePay(input as PayCalculatorInput))
}

/**
 * The federal per diem for a place. A state with no rate comes back as `notAvailable: true`
 * rather than as an error — that is a normal answer, not a failure.
 */
export function usePerDiem(
  stateSlug: string | null,
  city?: string,
): AsyncState<PerDiem> & { notAvailable: boolean } {
  const state = useAsync(stateSlug ? `perdiem:${stateSlug}:${city ?? ''}` : null, () =>
    fetchPerDiem(stateSlug as string, city || undefined)
      .then((r) => ({ found: true as const, r }))
      .catch((err: Error & { status?: number }) => {
        if (err.status === 404) return { found: false as const }
        throw err
      }),
  )
  return {
    data: state.data && state.data.found ? state.data.r : null,
    error: state.error,
    loading: state.loading,
    notAvailable: !!state.data && !state.data.found,
  }
}

/**
 * The same market in other states (the caller picks which), one unit, for the "nearby states"
 * table. A state with too little data comes back with `hasData: false` and the table skips it.
 */
export function useStateBenchmarks(
  base: RateBenchmarkQuery | null,
  stateSlugs: string[],
): AsyncState<{ stateSlug: string; benchmark: RateBenchmark }[]> {
  const key = base && stateSlugs.length ? `nearby:${marketKey(base)}:${stateSlugs.join(',')}` : null
  return useAsync(key, () =>
    Promise.all(
      stateSlugs.map((stateSlug) =>
        fetchRateBenchmark({ ...(base as RateBenchmarkQuery), stateSlug }).then((benchmark) => ({ stateSlug, benchmark })),
      ),
    ),
  )
}

/** Facility rate check. `null` query waits. */
export function useRateCheck(token: string | null | undefined, query: RateCheckQuery | null): AsyncState<RateCheck> {
  const key = token && query ? `check:${JSON.stringify(query)}` : null
  return useAsync(key, () => checkRate(token as string, query as RateCheckQuery))
}

/** The facility's open postings priced below the typical range. */
export function useUnderpricedJobs(token: string | null | undefined): AsyncState<UnderpricedJob[]> {
  return useAsync(token ? 'underpriced' : null, () => fetchUnderpriced(token as string).then((r) => r.items))
}

/** Holds a fast-changing value back until it has been still for `ms` — for typed rates. */
export function useDebounced<T>(value: T, ms = 400): T {
  const [held, setHeld] = useState(value)
  useEffect(() => {
    const id = setTimeout(() => setHeld(value), ms)
    return () => clearTimeout(id)
  }, [value, ms])
  return held
}

// ------------------------------------------------------------------ market data

/** Every public source, for the page's "About the data" list. */
export function useMarketSources(): AsyncState<MarketSource[]> {
  return useAsync('market:sources', () => fetchMarketSources().then((r) => r.items))
}

/** The professions the market pages offer. */
export function useMarketProfessions(): AsyncState<MarketProfession[]> {
  return useAsync('market:professions', () => fetchMarketProfessions().then((r) => r.items))
}

/** One measure for every state. `profession` and `year` only matter for `ProjectedAdequacy`; `null` waits. */
export function useStateMetric(
  query: { metric: MarketMetric; profession?: string; year?: number } | null,
): AsyncState<StateMetric> {
  const key = query ? `market:state:${query.metric}:${query.profession ?? ''}:${query.year ?? ''}` : null
  return useAsync(key, () => fetchStateMetric(query as NonNullable<typeof query>))
}

/** The Indeed Hiring Lab index since 2020 (weekly). */
export function usePostingsIndex(): AsyncState<PostingsIndex> {
  return useAsync('market:postings-index', () => fetchPostingsIndex())
}

/** The scatter's data for one profession. `null` waits. */
export function useShortagePay(query: { profession: string; year?: number } | null): AsyncState<ShortagePay> {
  const key = query ? `market:shortage-pay:${query.profession}:${query.year ?? ''}` : null
  return useAsync(key, () => fetchShortagePay(query as NonNullable<typeof query>))
}

/** Every county of a state with its designation for one discipline. `null` waits. */
export function useCountyShortage(query: { state: string; discipline?: ShortageDiscipline } | null): AsyncState<CountyShortage> {
  const key = query ? `market:county-shortage:${query.state}:${query.discipline ?? 'Primary'}` : null
  return useAsync(key, () => fetchCountyShortage(query as NonNullable<typeof query>))
}

/** The location card for one posting. `null` waits. */
export function useLocationInsight(referenceId: string | null): AsyncState<LocationInsight> {
  return useAsync(referenceId ? `market:location:${referenceId}` : null, () => fetchLocationInsight(referenceId as string))
}

/** The workforce projection for one profession. `null` waits. */
export function useProjection(query: { profession: string; state?: string } | null): AsyncState<Projection> {
  const key = query ? `market:projection:${query.profession}:${query.state ?? ''}` : null
  return useAsync(key, () => fetchProjection(query as NonNullable<typeof query>))
}

/** Contract labor and agency-hour figures for one state. `null` waits. */
export function useStateBuyers(state: string | null): AsyncState<StateBuyers> {
  return useAsync(state ? `market:buyers:${state}` : null, () => fetchStateBuyers(state as string))
}

/** The pay context for one market. `null` waits. */
export function usePayContext(
  query: { specialtySlug?: string; disciplineSlug?: string; stateSlug?: string } | null,
): AsyncState<PayContext> {
  const key = query ? `pay:context:${query.specialtySlug ?? ''}:${query.disciplineSlug ?? ''}:${query.stateSlug ?? ''}` : null
  return useAsync(key, () => fetchPayContext(query as NonNullable<typeof query>))
}
