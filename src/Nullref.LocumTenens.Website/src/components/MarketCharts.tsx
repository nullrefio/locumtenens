import { dotRadius, formatPercent, formatWage, formatWageShort, niceTicks, NOT_PUBLISHED, placeLabels, scatterDomain } from '../lib/market'
import type { ScatterDot } from '../lib/market'

/**
 * The two charts the market page needs that `Charts.tsx` does not have: several lines on one axis, and a
 * scatter. Hand-drawn inline SVG like the rest, and bound by the same three rules from that file's header:
 * colour only from CSS custom properties (`--chart-1…5`, declared for both themes), text always
 * `currentColor`, and every value readable without hovering (a table twin under each chart).
 */

export interface LineSeries {
  key: string
  label: string
  color: string
  points: { date: string; value: number }[]
}

const compact = (value: number) => value.toLocaleString('en-US')

function yearOf(date: string): number {
  return Number(date.slice(0, 4))
}

/** "Nov 6, 2026", by hand so a day never slips across a time zone. */
function shortDate(date: string): string {
  const [y, m, d] = date.split('-').map(Number)
  const names = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
  return `${names[m - 1]} ${d}, ${y}`
}

/**
 * Several series on one index axis, with a dashed line at the baseline (100) and each line named at its
 * right-hand end rather than in a legend, so no colour has to be matched by eye. End labels that would
 * collide are nudged apart.
 */
export function IndexLines({ series, baseline = 100 }: { series: LineSeries[]; baseline?: number }) {
  const drawn = series.filter((s) => s.points.length >= 2)
  if (drawn.length === 0) {
    return <p className="small muted chart-empty">Select at least one sector to draw.</p>
  }

  const width = 720
  const height = 300
  const left = 44
  const right = 560
  const top = 14
  const bottom = 262

  const times = (d: string) => Date.parse(`${d}T00:00:00Z`)
  const allPoints = drawn.flatMap((s) => s.points)
  const t0 = Math.min(...allPoints.map((p) => times(p.date)))
  const t1 = Math.max(...allPoints.map((p) => times(p.date)))
  const lo = Math.min(baseline, ...allPoints.map((p) => p.value))
  const hi = Math.max(baseline, ...allPoints.map((p) => p.value))
  const ticks = niceTicks(Math.floor(lo / 10) * 10, Math.ceil(hi / 10) * 10, 4)
  const yMin = Math.min(ticks[0], lo)
  const yMax = Math.max(ticks[ticks.length - 1], hi)

  const x = (date: string) => left + ((times(date) - t0) / Math.max(1, t1 - t0)) * (right - left)
  const y = (value: number) => bottom - ((value - yMin) / Math.max(1e-9, yMax - yMin)) * (bottom - top)

  const firstYear = yearOf(allPoints.reduce((a, p) => (p.date < a ? p.date : a), allPoints[0].date))
  const lastYear = yearOf(allPoints.reduce((a, p) => (p.date > a ? p.date : a), allPoints[0].date))
  const yearTicks: number[] = []
  for (let yr = firstYear + 1; yr <= lastYear; yr++) yearTicks.push(yr)

  // End labels, sorted by where the line ends, pushed apart by at least 15px.
  const ends = drawn
    .map((s) => ({ s, last: s.points[s.points.length - 1] }))
    .sort((a, b) => a.last.value - b.last.value)
    .reverse()
  const labelY: number[] = []
  ends.forEach((e, i) => {
    const wanted = y(e.last.value)
    labelY.push(i === 0 ? wanted : Math.max(wanted, labelY[i - 1] + 15))
  })

  const dates = Array.from(new Set(allPoints.map((p) => p.date))).sort()
  const lookup = drawn.map((s) => new Map(s.points.map((p) => [p.date, p.value])))

  return (
    <div>
      <svg viewBox={`0 0 ${width} ${height}`} className="chart-svg mk-lines" role="img" style={{ width: '100%', height: 'auto' }}
        aria-label={`Postings index for ${drawn.map((s) => s.label).join(', ')}; table below.`}>
        {ticks.map((tick) => (
          <g key={tick}>
            <line x1={left} x2={right} y1={y(tick)} y2={y(tick)} className="chart-grid" />
            <text x={left - 8} y={y(tick) + 4} textAnchor="end" className="chart-axis">
              {compact(tick)}
            </text>
          </g>
        ))}
        <line x1={left} x2={right} y1={y(baseline)} y2={y(baseline)} className="mk-ref-line" />

        {yearTicks.map((yr) => (
          <text key={yr} x={x(`${yr}-01-01`)} y={bottom + 20} textAnchor="middle" className="chart-axis">
            {yr}
          </text>
        ))}

        {drawn.map((s) => (
          <path
            key={s.key}
            d={s.points.map((p, i) => `${i === 0 ? 'M' : 'L'}${x(p.date).toFixed(1)} ${y(p.value).toFixed(1)}`).join(' ')}
            fill="none"
            stroke={s.color}
            strokeWidth={2}
            strokeLinejoin="round"
            strokeLinecap="round"
          >
            <title>{s.label}</title>
          </path>
        ))}

        {ends.map((e, i) => (
          <g key={e.s.key}>
            <circle cx={x(e.last.date)} cy={y(e.last.value)} r={3.5} fill={e.s.color} />
            <line x1={x(e.last.date) + 6} x2={right + 10} y1={y(e.last.value)} y2={labelY[i]} stroke={e.s.color} strokeWidth={1} />
            <rect x={right + 12} y={labelY[i] - 5} width={9} height={9} rx={2} fill={e.s.color} />
            <text x={right + 26} y={labelY[i] + 4} className="mk-line-end">
              {e.s.label} {compact(Math.round(e.last.value))}
            </text>
          </g>
        ))}
      </svg>

      <details className="chart-table">
        <summary className="tiny faint">See the numbers</summary>
        <div className="table-wrap mk-table-scroll">
          <table className="table mk-table">
            <caption className="sr-only">Indeed postings index by week; the first week of February 2020 is 100.</caption>
            <thead>
              <tr>
                <th scope="col">Week of</th>
                {drawn.map((s) => (
                  <th scope="col" key={s.key} className="num">
                    {s.label}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {[...dates].reverse().map((d) => (
                <tr key={d}>
                  <th scope="row">{shortDate(d)}</th>
                  {lookup.map((m, i) => (
                    <td key={drawn[i].key} className="num">
                      {m.has(d) ? (m.get(d) as number).toFixed(1) : NOT_PUBLISHED}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </div>
  )
}

/**
 * States as dots: projected adequacy (left to right) against the median wage (bottom to top), the dot's area
 * the number of demo postings, every dot labelled with its state.
 *
 * The horizontal axis is clipped to the 5th-95th percentile of the states shown (`scatterDomain`), because a few
 * outliers would otherwise squash the rest. A state beyond the edge is drawn as a triangle on the edge and
 * labelled with its true value; the caption says the axis is clipped. A state with either figure missing is not
 * plotted; it is named under the chart and in the table with a dash, never placed at zero.
 */
export function StateScatter({ dots, missing }: { dots: ScatterDot[]; missing: { abbr: string; name: string }[] }) {
  if (dots.length === 0) {
    return <p className="small muted chart-empty">No state has both a projection and a wage for this profession.</p>
  }
  const width = 720
  const height = 380
  const left = 64
  const right = 700
  const top = 16
  const bottom = 328

  const domain = scatterDomain(dots.map((d) => d.adequacy))
  const xMin = domain.min
  const xMax = domain.max
  const xTicks = niceTicks(xMin, xMax, 4)
  const ys = dots.map((d) => d.wage)
  const yTicks = niceTicks(Math.floor(Math.min(...ys) / 10000) * 10000, Math.ceil(Math.max(...ys) / 10000) * 10000, 4)
  const yMin = Math.min(yTicks[0], ...ys)
  const yMax = Math.max(yTicks[yTicks.length - 1], ...ys)
  const x = (v: number) => left + ((Math.min(Math.max(v, xMin), xMax) - xMin) / (xMax - xMin)) * (right - left)
  const y = (v: number) => bottom - ((v - yMin) / Math.max(1, yMax - yMin)) * (bottom - top)
  const maxPostings = Math.max(...dots.map((d) => d.postings), 0)

  const clipped = dots.filter((d) => d.adequacy < xMin || d.adequacy > xMax)
  const items = dots.map((d) => {
    const edge = d.adequacy < xMin ? 'left' : d.adequacy > xMax ? 'right' : null
    return {
      id: d.abbr,
      x: x(d.adequacy),
      y: y(d.wage),
      r: edge ? 5 : dotRadius(d.postings, maxPostings),
      text: edge ? `${d.abbr} ${formatPercent(d.adequacy)}` : d.abbr,
      inward: edge === 'left' ? ('right' as const) : edge === 'right' ? ('left' as const) : undefined,
    }
  })
  const labels = placeLabels(items, { left, right, top, bottom })

  // Biggest first, so a small dot is never hidden under a large one.
  const ordered = [...dots].sort((a, b) => b.postings - a.postings)
  const sample = [Math.max(1, Math.round(maxPostings / 4)), maxPostings].filter((v, i, a) => v > 0 && a.indexOf(v) === i)

  return (
    <div>
      <svg viewBox={`0 0 ${width} ${height}`} className="chart-svg" role="img" style={{ width: '100%', height: 'auto' }}
        aria-label="Each state: projected workforce adequacy against median annual wage; table below.">
        {yTicks.map((t) => (
          <g key={t}>
            <line x1={left} x2={right} y1={y(t)} y2={y(t)} className="chart-grid" />
            <text x={left - 8} y={y(t) + 4} textAnchor="end" className="chart-axis">
              {formatWageShort(t)}
            </text>
          </g>
        ))}
        {xTicks.map((t) => (
          <text key={t} x={x(t)} y={bottom + 18} textAnchor="middle" className="chart-axis">
            {formatPercent(t)}
          </text>
        ))}
        {xMin < 1 && xMax > 1 ? <line x1={x(1)} x2={x(1)} y1={top} y2={bottom} className="mk-ref-line" /> : null}
        <text x={(left + right) / 2} y={height - 14} textAnchor="middle" className="mk-axis-title">
          Projected supply as a share of demand (100% = balanced){clipped.length > 0 ? ', axis clipped' : ''}
        </text>
        <text x={14} y={(top + bottom) / 2} textAnchor="middle" className="mk-axis-title" transform={`rotate(-90 14 ${(top + bottom) / 2})`}>
          Median annual wage
        </text>

        {ordered.map((d) => {
          const edge = d.adequacy < xMin ? 'left' : d.adequacy > xMax ? 'right' : null
          const cx = x(d.adequacy)
          const cy = y(d.wage)
          const title = `${d.name}: supply ${formatPercent(d.adequacy)} of demand, median wage ${formatWage(d.wage)}, ${d.postings} demo postings`
          return edge ? (
            <path
              key={d.abbr}
              d={edge === 'right' ? `M${cx - 6} ${cy - 6}L${cx + 4} ${cy}L${cx - 6} ${cy + 6}Z` : `M${cx + 6} ${cy - 6}L${cx - 4} ${cy}L${cx + 6} ${cy + 6}Z`}
              fill="var(--chart-1)"
              className="mk-dot"
            >
              <title>{title}</title>
            </path>
          ) : (
            <circle key={d.abbr} cx={cx} cy={cy} r={dotRadius(d.postings, maxPostings)} fill="var(--chart-1)" className="mk-dot">
              <title>{title}</title>
            </circle>
          )
        })}
        {items.map((it) => {
          const p = labels.get(it.id)
          if (!p) return null
          return (
            <text key={it.id} x={p.x} y={p.y} textAnchor={p.anchor} className="mk-dot-label">
              {it.text}
            </text>
          )
        })}
      </svg>

      <div className="mk-size-key" aria-label="Dot size key">
        <span>Dot area: demo postings</span>
        {sample.map((n) => {
          const r = dotRadius(n, maxPostings)
          return (
            <span key={n} style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
              <svg width={r * 2 + 2} height={r * 2 + 2} aria-hidden="true">
                <circle cx={r + 1} cy={r + 1} r={r} />
              </svg>
              {compact(n)}
            </span>
          )
        })}
      </div>
      {clipped.length > 0 ? (
        <p className="tiny faint" style={{ margin: '8px 0 0' }}>
          The horizontal axis is clipped to {formatPercent(xMin)}&ndash;{formatPercent(xMax)} so the other states stay readable.{' '}
          {clipped.length === 1 ? 'One state is' : `${clipped.length} states are`} beyond it, drawn as a triangle on the edge and labelled
          with the true value: {clipped.map((d) => `${d.name} ${formatPercent(d.adequacy)}`).join(', ')}. The table has every value.
        </p>
      ) : null}
      {missing.length > 0 ? (
        <p className="tiny faint" style={{ margin: '8px 0 0' }}>
          Not plotted, no published figure for one axis: {missing.map((m) => m.name).join(', ')}.
        </p>
      ) : null}
    </div>
  )
}
