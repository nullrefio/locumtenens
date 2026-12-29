import { useEffect } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from './Icons'
import { LicensePathBadge } from './StatusPills'
import { useLookups } from '../lib/lookups'
import { useLicensingRequirement } from '../lib/queries'
import { GRID_COLUMNS, layoutTiles } from '../lib/tileGrid'
import {
  PATH_LEGEND,
  describePath,
  formatAsOf,
  jobPathText,
  licensePathOf,
  pathGlyph,
  pathLabel,
  pathMapClass,
} from '../lib/licensing'
import { licensingStatePath } from '../lib/seo'
import type { LicenseStateResult } from '../lib/api'

/**
 * Shared pieces of the License Planner pages: the map and its table alternative, the legend, the
 * as-of and sources line, the proof-of-concept footer and the JSON-LD tag.
 */

const TILE = 46
const GAP = 4
const STEP = TILE + GAP

/**
 * The tile-grid map. Colour is never the only signal: each tile also carries a one-letter mark
 * (see `pathGlyph`) and a `<title>`, and every tile is a link to that state's page. The table
 * view beside it (`ResultsTable`) is the full accessible alternative.
 */
export function LicenseTileMap({
  results,
  linkFor,
  label,
}: {
  results: LicenseStateResult[]
  linkFor: (result: LicenseStateResult) => string
  label: string
}) {
  const { tiles, rows } = layoutTiles(results.map((r) => r.stateAbbr))
  const byAbbr = new Map(results.map((r) => [r.stateAbbr.toUpperCase(), r]))
  const width = GRID_COLUMNS * STEP - GAP
  const height = rows * STEP - GAP

  return (
    <svg
      className="lp-map"
      viewBox={`0 0 ${width} ${height}`}
      role="group"
      aria-label={label}
      preserveAspectRatio="xMidYMin meet"
    >
      {tiles.map((tile) => {
        const result = byAbbr.get(tile.abbr)
        if (!result) return null
        const x = tile.col * STEP
        const y = tile.row * STEP
        const cls = pathMapClass(result.path, result.possibleIfHomeStateIsMember)
        return (
          <Link
            key={tile.abbr}
            to={linkFor(result)}
            className={`lp-tile ${cls}`}
            aria-label={`${result.stateName}: ${pathLabel(result.path)}`}
          >
            <title>{`${result.stateName}: ${pathLabel(result.path)}`}</title>
            <rect x={x} y={y} width={TILE} height={TILE} rx={6} />
            <text x={x + TILE / 2} y={y + 21} className="lp-tile-abbr" textAnchor="middle">
              {result.stateAbbr}
            </text>
            <text x={x + TILE / 2} y={y + 37} className="lp-tile-glyph" textAnchor="middle">
              {pathGlyph(result.path)}
            </text>
          </Link>
        )
      })}
    </svg>
  )
}

/** The legend: what each colour and mark means, in plain words. */
export function LicenseLegend() {
  return (
    <dl className="lp-legend">
      {PATH_LEGEND.map((item) => (
        <div key={item.path} className="lp-legend-item">
          <dt>
            <svg className="lp-swatch" viewBox="0 0 28 28" aria-hidden="true">
              <g className={`lp-tile ${pathMapClass(item.path)}`}>
                <rect x={1} y={1} width={26} height={26} rx={5} />
                <text x={14} y={19} className="lp-tile-glyph" textAnchor="middle">
                  {pathGlyph(item.path)}
                </text>
              </g>
            </svg>
            {item.label}
          </dt>
          <dd>{item.text}</dd>
        </div>
      ))}
    </dl>
  )
}

/** The table view: same data as the map, readable by keyboard and screen reader. */
export function LicenseResultsTable({
  results,
  linkFor,
}: {
  results: LicenseStateResult[]
  linkFor: (result: LicenseStateResult) => string
}) {
  return (
    <div className="table-wrap">
      <table className="table lp-table">
        <caption className="sr-only">Licensing path for each state</caption>
        <thead>
          <tr>
            <th scope="col">State</th>
            <th scope="col">Path</th>
            <th scope="col">What it means</th>
            <th scope="col">As of</th>
          </tr>
        </thead>
        <tbody>
          {results.map((r) => {
            const d = describePath(r)
            const asOf = formatAsOf(r.asOfDate)
            return (
              <tr key={r.stateAbbr}>
                <th scope="row">
                  <Link to={linkFor(r)}>{r.stateName}</Link>
                </th>
                <td>
                  <LicensePathBadge path={r.path} />
                </td>
                <td>
                  <span>{d.detail}</span>
                  {r.reasons.length > 0 ? <span className="tiny faint lp-reasons"> {r.reasons.join(' ')}</span> : null}
                </td>
                <td className="tiny faint">{asOf ?? 'Not recorded'}</td>
              </tr>
            )
          })}
        </tbody>
      </table>
    </div>
  )
}

/** "As of March 3, 2026" plus the sources it came from, each a link. */
export function AsOfSources({
  asOf,
  sources,
}: {
  asOf: string | null
  sources: { label: string; url: string | null | undefined }[]
}) {
  const shown = sources.filter((s) => s.url)
  const date = formatAsOf(asOf)
  return (
    <p className="tiny faint lp-asof">
      {date ? `As of ${date}.` : 'Date checked not recorded.'}
      {shown.length > 0 ? ' Sources: ' : ''}
      {shown.map((s, i) => (
        <span key={`${s.label}-${s.url}`}>
          {i > 0 ? ', ' : ''}
          <a href={s.url as string} target="_blank" rel="noopener noreferrer">
            {s.label}
            <Icon name="externalLink" size={11} />
          </a>
        </span>
      ))}
      {shown.length > 0 ? '.' : ''}
    </p>
  )
}

/** The footer every licensing page ends with. */
export function LicensingDisclaimer() {
  return (
    <p className="small faint lp-disclaimer" role="note">
      This is a proof of concept, not legal advice. Compact membership, fees and processing times change, and the
      figures here are typical published values, not quotes. Always confirm with the state board or the compact
      itself before you rely on a route.
    </p>
  )
}

/** Injects one JSON-LD block into the document head while the page is mounted. */
export function JsonLd({ data }: { data: object | null }) {
  const json = data ? JSON.stringify(data) : null
  useEffect(() => {
    if (!json) return
    const tag = document.createElement('script')
    tag.type = 'application/ld+json'
    tag.dataset.licensing = 'true'
    tag.text = json
    document.head.appendChild(tag)
    return () => {
      tag.remove()
    }
  }, [json])
  return null
}

/**
 * The signed-in clinician's path to one job's state, on the job page. Renders nothing when the API
 * sent none (signed out, not a clinician, no data). For an expedited route it reads the state's
 * requirement row for the compact name and the typical days, and leaves the numbers out when the
 * row has none.
 */
export function JobLicensePath({
  job,
}: {
  job: object & { disciplineSlug: string; stateSlug: string; state: string }
}) {
  const lookups = useLookups()
  const path = licensePathOf(job)
  const discipline = lookups.disciplineBySlug(job.disciplineSlug)
  const state = lookups.stateBySlug(job.stateSlug)
  const requirement = useLicensingRequirement(
    path === 'CompactExpedited' || path === 'CompactPrivilege' ? (discipline?.slug ?? null) : null,
    state?.slug ?? null,
  )

  if (!path) return null
  const wanted = path === 'CompactPrivilege' ? 'PracticePrivilege' : 'ExpeditedLicense'
  const route = requirement.data?.compactRoutes?.find((c) => c.kind === wanted)
  const text = jobPathText(path, job.state, { compactCode: route?.code, requirement: requirement.data })
  if (!text) return null

  return (
    <div className="lp-job-path" data-testid="job-license-path">
      <LicensePathBadge path={path} />
      <div>
        <span>{text}</span>
        {discipline && state ? (
          <>
            {' '}
            <Link to={licensingStatePath(discipline, state)} className="small">
              Licensing in {job.state}
            </Link>
          </>
        ) : null}
      </div>
    </div>
  )
}
