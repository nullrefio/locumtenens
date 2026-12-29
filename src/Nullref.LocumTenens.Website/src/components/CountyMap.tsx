import { useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { MarketDemoNote, SourceNote } from './SourceNote'
import { Notice, SkeletonLines } from './ui'
import { useCountyShortage } from '../lib/queries'
import {
  countyGeometryUrl,
  countyKind,
  coverageLabel,
  NOT_PUBLISHED,
  ruralLabel,
  SHORTAGE_BINS,
  SHORTAGE_DISCIPLINES,
  shortageBin,
} from '../lib/market'
import { formatNumber } from '../lib/format'
import { shortageJobsPath } from '../lib/seo'
import type { CountyShortagePoint, ShortageDiscipline } from '../lib/types'

/**
 * V2 — a county map of HRSA shortage-area designations for one state, with a tab each for primary care,
 * mental health and dental health.
 *
 * The county shapes are a static asset (`/market/counties/TX.json`, built by `tools/market-data/build.py` from
 * the Census cartographic boundary file), fetched only when a map is shown, so the 51 files never weigh on
 * a page that has no map. The map itself is hand-drawn inline SVG with no map library, and follows the rules
 * in `Charts.tsx`: colour only from the `--map-seq-*` tokens (both themes), text in `currentColor`, every value
 * readable without hovering (the table twin lists the counties with the highest scores), and a county HRSA
 * lists nothing for is drawn as an empty, dashed shape, never as a shade.
 */

interface Geometry {
  viewBox: [number, number]
  counties: Record<string, string>
}

const TOP_COUNTIES = 15

function useGeometry(stateAbbr: string): { data: Geometry | null; error: string | null } {
  const [state, setState] = useState<{ abbr: string; data: Geometry | null; error: string | null }>({
    abbr: '',
    data: null,
    error: null,
  })

  useEffect(() => {
    let cancelled = false
    fetch(countyGeometryUrl(stateAbbr, import.meta.env?.BASE_URL ?? '/'))
      .then((r) => (r.ok ? (r.json() as Promise<Geometry>) : Promise.reject(new Error(`HTTP ${r.status}`))))
      .then((data) => !cancelled && setState({ abbr: stateAbbr, data, error: null }))
      .catch(() => !cancelled && setState({ abbr: stateAbbr, data: null, error: 'The county map could not be loaded.' }))
    return () => {
      cancelled = true
    }
  }, [stateAbbr])

  return state.abbr === stateAbbr ? state : { data: null, error: null }
}

function readingOf(county: CountyShortagePoint, noun: string): string {
  if (county.isGeographic) {
    const score = county.geographicScore == null ? 'score not published' : `HRSA score ${county.geographicScore}`
    return `${county.name}: geographic ${noun} shortage area, ${score}, ${coverageLabel(county.coverage).toLowerCase()}`
  }
  if (county.isDesignated) {
    return `${county.name}: only a population-group or facility designation${county.otherScore == null ? '' : ` (score ${county.otherScore})`}`
  }
  return `${county.name}: no live ${noun} shortage designation`
}

export function CountyMap({
  stateSlug,
  stateAbbr,
  stateName,
  linkToJobs = false,
}: {
  stateSlug: string
  stateAbbr: string
  stateName: string
  /** Offers the state's shortage-area postings under the map (the `/market/{state}` page). */
  linkToJobs?: boolean
}) {
  const [discipline, setDiscipline] = useState<ShortageDiscipline>('Primary')
  const shortage = useCountyShortage({ state: stateSlug, discipline })
  const geometry = useGeometry(stateAbbr)
  const tab = SHORTAGE_DISCIPLINES.find((d) => d.key === discipline) ?? SHORTAGE_DISCIPLINES[0]

  const data = shortage.data
  const byFips = useMemo(() => new Map((data?.counties ?? []).map((c) => [c.countyFips, c])), [data])
  const top = useMemo(
    () =>
      (data?.counties ?? [])
        .filter((c) => c.isGeographic)
        .sort((a, b) => (b.geographicScore ?? -1) - (a.geographicScore ?? -1) || (b.population ?? 0) - (a.population ?? 0))
        .slice(0, TOP_COUNTIES),
    [data],
  )
  const anyPostings = (data?.counties ?? []).some((c) => c.demoPostings > 0)

  return (
    <section className="card card-pad" aria-labelledby="county-map-title" data-testid="county-map">
      <div className="mk-panel-head">
        <h2 id="county-map-title">
          {tab.label} shortage areas by county, {stateName}
        </h2>
        <span className="tiny faint">HRSA designations in force</span>
      </div>

      <div className="mk-tabs" role="group" aria-label="Kind of shortage area">
        {SHORTAGE_DISCIPLINES.map((d) => (
          <button
            key={d.key}
            type="button"
            className={`btn btn-sm ${d.key === discipline ? 'btn-primary' : 'btn-outline'}`}
            aria-pressed={d.key === discipline}
            onClick={() => setDiscipline(d.key)}
          >
            {d.label}
          </button>
        ))}
      </div>

      {shortage.error || geometry.error ? (
        <Notice tone="error">{shortage.error ?? geometry.error}</Notice>
      ) : !data || !geometry.data ? (
        <div aria-busy="true" style={{ marginTop: 'var(--sp-3)' }}>
          <SkeletonLines count={6} />
        </div>
      ) : (
        <>
          <p className="small muted" style={{ margin: 'var(--sp-3) 0 0' }} data-testid="county-map-summary">
            {formatNumber(data.geographicCount)} of {formatNumber(data.countyCount)} counties have a geographic {tab.noun}{' '}
            shortage area ({formatNumber(data.geographicWholeCount)} covering the whole county,{' '}
            {formatNumber(data.geographicCount - data.geographicWholeCount)} in parts). {formatNumber(data.otherOnlyCount)} more
            have only a population-group or facility designation. A higher score means a greater shortage.
          </p>

          <svg
            className="mk-county-map"
            viewBox={`0 0 ${geometry.data.viewBox[0]} ${geometry.data.viewBox[1]}`}
            role="group"
            aria-label={`${tab.label} shortage areas by county in ${stateName}`}
            preserveAspectRatio="xMidYMid meet"
          >
            <defs>
              <pattern id="mk-hatch" width="5" height="5" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
                <rect width="5" height="5" className="mk-hatch-bg" />
                <line x1="0" y1="0" x2="0" y2="5" className="mk-hatch-line" />
              </pattern>
            </defs>
            {Object.entries(geometry.data.counties).map(([fips, d]) => {
              const county = byFips.get(fips)
              const kind = county ? countyKind(county) : 'none'
              const bin = county ? shortageBin(county.geographicScore, county.isGeographic) : null
              const reading = county ? readingOf(county, tab.noun) : `County ${fips}`
              return (
                <path
                  key={fips}
                  d={d}
                  className={`mk-county ${kind === 'other' ? 'mk-county-other' : bin == null ? 'mk-county-none' : `mk-county-seq-${bin}`}`}
                  role="img"
                  aria-label={reading}
                >
                  <title>{reading}</title>
                </path>
              )
            })}
          </svg>

          <ul className="mk-legend" aria-label="Map key">
            {SHORTAGE_BINS.map((bin) => (
              <li key={bin.index}>
                <span className={`mk-swatch mk-swatch-seq-${bin.index}`} aria-hidden="true" />
                {bin.label}
              </li>
            ))}
            <li>
              <span className="mk-swatch mk-swatch-other" aria-hidden="true" />
              population-group or facility designation only
            </li>
            <li>
              <span className="mk-swatch mk-swatch-none" aria-hidden="true" />
              no live designation
            </li>
          </ul>
          <p className="tiny faint mk-national">
            Shading is the highest geographic score in the county. Hatched counties have only a population-group or facility
            designation (a health center, a clinic, a prison, a group): they say a site or group is underserved, not the county.
          </p>

          <details className="chart-table" open>
            <summary className="tiny faint">See the highest-scoring counties</summary>
            <div className="table-wrap mk-table-scroll">
              <table className="table mk-table">
                <caption className="sr-only">
                  {stateName} counties with the highest {tab.noun} shortage scores
                </caption>
                <thead>
                  <tr>
                    <th scope="col">County</th>
                    <th scope="col" className="num">Geographic score</th>
                    <th scope="col">Covers</th>
                    <th scope="col">Setting</th>
                    <th scope="col" className="num">Other designation</th>
                    <th scope="col" className="num">Population</th>
                    {anyPostings ? <th scope="col" className="num">Demo postings</th> : null}
                  </tr>
                </thead>
                <tbody>
                  {top.length === 0 ? (
                    <tr>
                      <td colSpan={anyPostings ? 7 : 6} className="small muted">
                        No county in {stateName} has a geographic {tab.noun} shortage area in this data.
                      </td>
                    </tr>
                  ) : (
                    top.map((c) => (
                      <tr key={c.countyFips}>
                        <th scope="row">{c.name}</th>
                        <td className="num">{c.geographicScore ?? NOT_PUBLISHED}</td>
                        <td>{coverageLabel(c.coverage)}</td>
                        <td>{ruralLabel(c.ruralStatus)}</td>
                        <td className="num">{c.otherScore ?? NOT_PUBLISHED}</td>
                        <td className="num">{c.population == null ? NOT_PUBLISHED : formatNumber(c.population)}</td>
                        {anyPostings ? <td className="num">{c.demoPostings}</td> : null}
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
          </details>

          <p className="tiny faint" style={{ margin: 'var(--sp-3) 0 0' }}>
            {data.caveat}
          </p>
          {anyPostings ? (
            <MarketDemoNote>The posting counts are seeded sample listings on this demo board, not real jobs.</MarketDemoNote>
          ) : null}
          {linkToJobs ? (
            <p style={{ margin: 'var(--sp-3) 0 0' }}>
              <Link to={shortageJobsPath({ slug: stateSlug })} className="btn btn-outline btn-sm">
                See postings in {stateName} shortage areas
              </Link>
            </p>
          ) : null}
          <SourceNote sources={data.sources} />
        </>
      )}
    </section>
  )
}
