import { useMemo, useState } from 'react'
import { ChartFrame } from './Charts'
import { SourceNote } from './SourceNote'
import { Notice, Select, SkeletonLines } from './ui'
import { formatPercent, niceTicks, NOT_PUBLISHED } from '../lib/market'
import { projectionHeadline } from '../lib/payContext'
import { useMarketProfessions, useProjection } from '../lib/queries'
import type { Projection, ProjectionPoint } from '../lib/types'

/**
 * V3 — HRSA's supply and demand projection for one profession, 2023 to 2038, as two lines with the gap between
 * them shaded and named at its end ("short 4,200 FTEs (17%) in 2038", or "surplus").
 *
 * Hand-drawn SVG, bound by the rules in `Charts.tsx`: colour from the `--chart-*` custom properties, text in
 * `currentColor`, every value readable without hovering (the end labels carry the last year, a table twin the
 * rest). The gap is also stated in words, so the shading is never the only carrier of "short" or "surplus".
 */
function ProjectionLines({ points }: { points: ProjectionPoint[] }) {
  const drawn = points.filter((p) => p.supply != null && p.demand != null) as (ProjectionPoint & { supply: number; demand: number })[]
  if (drawn.length < 2) return <p className="small muted chart-empty">HRSA publishes too few years to draw a projection.</p>

  // Wide and short: about the height of the trend chart beside the pay range, not a tall block.
  const width = 960
  const height = 215
  const left = 62
  const right = 790
  const top = 12
  const bottom = 168

  const lo = Math.min(...drawn.flatMap((p) => [p.supply, p.demand]))
  const hi = Math.max(...drawn.flatMap((p) => [p.supply, p.demand]))
  // Not from zero: a gap of a few percent would vanish. The axis says where it starts.
  const span = Math.max(hi - lo, hi * 0.02)
  const ticks = niceTicks(Math.max(0, lo - span * 0.15), hi + span * 0.15, 4)
  const yMin = Math.min(ticks[0], lo)
  const yMax = Math.max(ticks[ticks.length - 1], hi)
  const years = drawn.map((p) => p.year)
  const y0 = years[0]
  const y1 = years[years.length - 1]

  const x = (year: number) => left + ((year - y0) / Math.max(1, y1 - y0)) * (right - left)
  const y = (value: number) => bottom - ((value - yMin) / Math.max(1e-9, yMax - yMin)) * (bottom - top)
  const path = (pick: (p: (typeof drawn)[number]) => number) =>
    drawn.map((p, i) => `${i === 0 ? 'M' : 'L'}${x(p.year).toFixed(1)} ${y(pick(p)).toFixed(1)}`).join(' ')

  const last = drawn[drawn.length - 1]
  const compact = (n: number) => Math.round(n).toLocaleString('en-US')
  const xLabels = new Set([y0, Math.round((y0 + y1) / 2), y1])

  // One quad per pair of years, filled by which line is on top across it.
  const quads = drawn.slice(1).map((p, i) => {
    const q = drawn[i]
    const short = q.demand - q.supply + (p.demand - p.supply) > 0
    const d = `M${x(q.year)} ${y(q.demand)}L${x(p.year)} ${y(p.demand)}L${x(p.year)} ${y(p.supply)}L${x(q.year)} ${y(q.supply)}Z`
    return { key: q.year, d, short }
  })

  // The end labels sit at the right edge; nudge them apart when the lines nearly meet.
  let supplyY = y(last.supply)
  let demandY = y(last.demand)
  if (Math.abs(supplyY - demandY) < 16) {
    const mid = (supplyY + demandY) / 2
    const supplyBelow = supplyY >= demandY
    supplyY = mid + (supplyBelow ? 9 : -9)
    demandY = mid + (supplyBelow ? -9 : 9)
  }

  return (
    <div>
      <svg viewBox={`0 0 ${width} ${height}`} className="chart-svg" role="img" style={{ width: '100%', height: 'auto' }}
        aria-label={`Supply and demand, ${y0} to ${y1}`}>
        {ticks.map((tick) => (
          <g key={tick}>
            <line x1={left} x2={right} y1={y(tick)} y2={y(tick)} className="chart-grid" />
            <text x={left - 8} y={y(tick) + 4} textAnchor="end" className="chart-axis">
              {compact(tick)}
            </text>
          </g>
        ))}

        {quads.map((q) => (
          <path key={q.key} d={q.d} fill={q.short ? 'var(--chart-2)' : 'var(--chart-3)'} opacity={0.2} />
        ))}

        <path d={path((p) => p.demand)} fill="none" stroke="var(--chart-2)" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" />
        <path d={path((p) => p.supply)} fill="none" stroke="var(--chart-1)" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" />
        {drawn.map((p) => (
          <g key={p.year}>
            <circle cx={x(p.year)} cy={y(p.demand)} r={3} fill="var(--chart-2)" className="chart-dot">
              <title>{`${p.year} demand: ${compact(p.demand)} FTEs`}</title>
            </circle>
            <circle cx={x(p.year)} cy={y(p.supply)} r={3} fill="var(--chart-1)" className="chart-dot">
              <title>{`${p.year} supply: ${compact(p.supply)} FTEs`}</title>
            </circle>
          </g>
        ))}

        <g>
          <rect x={right + 10} y={demandY - 5} width={9} height={9} rx={2} fill="var(--chart-2)" />
          <text x={right + 24} y={demandY + 4} className="chart-label">
            Demand {compact(last.demand)}
          </text>
          <rect x={right + 10} y={supplyY - 5} width={9} height={9} rx={2} fill="var(--chart-1)" />
          <text x={right + 24} y={supplyY + 4} className="chart-label">
            Supply {compact(last.supply)}
          </text>
        </g>

        {drawn.map((p) =>
          xLabels.has(p.year) ? (
            <text key={`x-${p.year}`} x={x(p.year)} y={bottom + 22} textAnchor={p.year === y0 ? 'start' : p.year === y1 ? 'end' : 'middle'} className="chart-axis">
              {p.year}
            </text>
          ) : null,
        )}
        <text x={left} y={height - 6} className="chart-axis">
          Full-time equivalents (FTEs); the axis starts at {compact(yMin)}
        </text>
      </svg>

      <details className="chart-table">
        <summary className="tiny faint">See the numbers</summary>
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Year</th>
                <th>Supply (FTEs)</th>
                <th>Demand (FTEs)</th>
                <th>Supply as a share of demand</th>
              </tr>
            </thead>
            <tbody>
              {points.map((p) => (
                <tr key={p.year}>
                  <td>{p.year}</td>
                  <td className="num">{p.supply == null ? NOT_PUBLISHED : compact(p.supply)}</td>
                  <td className="num">{p.demand == null ? NOT_PUBLISHED : compact(p.demand)}</td>
                  <td className="num">{formatPercent(p.adequacy)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </div>
  )
}

/** The chart for an already-loaded projection, with its headline, caveat and source. */
export function ProjectionView({ data, title }: { data: Projection; title: string }) {
  const headline = projectionHeadline(data.points)
  return (
    <ChartFrame title={title} note={headline ? `${data.professionLabel}: ${headline.text}` : undefined}>
      <ProjectionLines points={data.points} />
      {headline ? (
        <p className="small" data-testid="projection-headline">
          <strong>{headline.text}.</strong>{' '}
          {headline.kind === 'short'
            ? 'HRSA projects demand outrunning supply by then.'
            : headline.kind === 'surplus'
              ? 'HRSA projects supply exceeding demand by then.'
              : 'HRSA projects the two roughly level by then.'}
        </p>
      ) : null}
      <p className="tiny faint">{data.caveat}</p>
      <SourceNote sources={data.sources} />
    </ChartFrame>
  )
}

/**
 * The projection for one profession in one state, falling back to the national projection (said so) when HRSA
 * publishes no state series for it. `profession` null waits (the specialty has no HRSA profession).
 */
export function ProjectionPanel({ profession, stateSlug, stateName, bare = false }: { profession: string | null; stateSlug?: string; stateName?: string; bare?: boolean }) {
  const stateRead = useProjection(profession && stateSlug ? { profession, state: stateSlug } : null)
  const needNational = !!profession && (!stateSlug || (stateRead.data && !stateRead.data.hasData))
  const nationalRead = useProjection(needNational ? { profession: profession as string } : null)

  if (!profession) return null
  const read = stateSlug && stateRead.data?.hasData ? stateRead : nationalRead
  const error = stateRead.error ?? (needNational ? nationalRead.error : null)
  if (error) return <Notice tone="error">{error}</Notice>
  if (!read.data) {
    return (
      <div className="card card-pad" aria-busy="true">
        <SkeletonLines count={4} />
      </div>
    )
  }

  const national = !read.data.stateSlug
  const where = national ? 'the United States' : (stateName ?? read.data.stateName ?? 'this state')
  return (
    <section className={bare ? undefined : 'card card-pad'} data-testid="projection-panel">
      {stateSlug && national ? (
        <p className="small muted" style={{ marginTop: 0 }}>
          HRSA publishes no supply projection for {read.data.professionLabel.toLowerCase()} in {stateName ?? 'this state'}, so the
          national projection is shown.
        </p>
      ) : null}
      <ProjectionView data={read.data} title={`Projected supply and demand, ${where}, ${read.data.points[0]?.year ?? 2023} to ${read.data.points[read.data.points.length - 1]?.year ?? 2038}`} />
    </section>
  )
}

/** `/market/{state}`: the projection with a profession picker. */
export function ProjectionExplorer({ stateSlug, stateName }: { stateSlug: string; stateName: string }) {
  const professions = useMarketProfessions()
  const [picked, setPicked] = useState<string | null>(null)
  const list = useMemo(() => professions.data ?? [], [professions.data])
  const profession = picked ?? list.find((p) => p.key === 'anesthesiology')?.key ?? list[0]?.key ?? null

  return (
    <div className="card card-pad stack" style={{ gap: 14 }} data-testid="projection-explorer">
      <div className="section-head" style={{ marginBottom: 0 }}>
        <h2 style={{ fontSize: 16 }}>Will there be enough clinicians? Supply and demand in {stateName}</h2>
      </div>
      <p className="small muted" style={{ margin: 0 }}>
        HRSA models how many full-time-equivalent clinicians will be working each year and how many the population will
        need. Where the two lines part, the shaded gap is the projected shortage.
      </p>
      <label className="small" style={{ display: 'grid', gap: 4, maxWidth: 320 }}>
        <span>Profession</span>
        <Select value={profession ?? ''} onChange={(e) => setPicked(e.target.value)} aria-label="Profession" disabled={list.length === 0}>
          {list.map((p) => (
            <option key={p.key} value={p.key}>
              {p.label}
            </option>
          ))}
        </Select>
      </label>
      {professions.error ? <Notice tone="error">{professions.error}</Notice> : null}
      <ProjectionPanel profession={profession} stateSlug={stateSlug} stateName={stateName} bare />
    </div>
  )
}
