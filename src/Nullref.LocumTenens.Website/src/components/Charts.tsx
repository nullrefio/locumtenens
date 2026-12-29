import type { ReactNode } from 'react'

/**
 * The chart primitives, as inline SVG.
 *
 * No chart library, for the same reason there is no component library: one more
 * dependency that has to be themed, restyled and argued with is worse than four
 * small shapes drawn by hand. These four are all the analytics page needs.
 *
 * Three rules hold across every one of them.
 *
 * **Color comes from CSS custom properties, never from a literal.** The series
 * tokens (`--chart-1…5`) and the ordinal ramp (`--chart-ord-1…5`) are declared per
 * theme at the end of `index.css`; a hard-coded hex here would be a color that
 * stops working the moment somebody flips the theme, and the dark steps are a
 * *selected* set rather than a lightened flip of the light ones.
 *
 * **Text is never the data color.** Labels, values and axis ticks are
 * `currentColor` — the card's own ink — so they follow the theme with everything
 * else, and identity comes from the colored mark beside the text. A light series
 * hue as text is illegible on a light surface.
 *
 * **Every value is readable without hovering.** Bars carry their number at the
 * tip; the trend charts carry a table underneath. A tooltip may add detail, but
 * nothing here is only reachable through one.
 */

/** A rect with its data-end rounded and its baseline square. */
function barPath(x: number, y: number, width: number, height: number, radius = 4): string {
  const r = Math.max(0, Math.min(radius, width, height / 2))
  if (r === 0) return `M${x} ${y}h${width}v${height}h${-width}z`
  return `M${x} ${y}h${width - r}a${r} ${r} 0 0 1 ${r} ${r}v${height - r * 2}a${r} ${r} 0 0 1 ${-r} ${r}h${-(width - r)}z`
}

/** SVG cannot measure text, so long labels are cut deterministically and kept in full in the title. */
function clamp(text: string, max: number): string {
  return text.length <= max ? text : `${text.slice(0, max - 1).trimEnd()}…`
}

const compact = (value: number) => value.toLocaleString('en-US')

export function ChartFrame({
  title,
  note,
  children,
  footer,
}: {
  title: string
  note?: string
  children: ReactNode
  footer?: ReactNode
}) {
  return (
    <figure className="chart">
      <figcaption>
        <span className="chart-title">{title}</span>
        {note ? <span className="chart-note">{note}</span> : null}
      </figcaption>
      {children}
      {footer}
    </figure>
  )
}

export interface BarDatum {
  key: string
  label: string
  value: number
  /** Shown after the value, e.g. "3 hires". Never replaces it. */
  detail?: string
}

/**
 * Horizontal bars, one hue.
 *
 * One color for every bar on purpose: these categories — states, specialties,
 * postings — have no natural order, and shading each bar by its own length would
 * spend the only free channel restating the length.
 */
export function BarList({
  data,
  color = 'var(--chart-1)',
  emptyText = 'Nothing in this window.',
}: {
  data: BarDatum[]
  color?: string
  emptyText?: string
}) {
  if (data.length === 0) return <p className="small muted chart-empty">{emptyText}</p>

  const rowHeight = 30
  const barHeight = 16
  const labelRight = 190
  const trackLeft = 202
  const trackRight = 556
  const width = 640
  const height = data.length * rowHeight + 6
  const max = Math.max(...data.map((x) => x.value), 1)

  return (
    <svg viewBox={`0 0 ${width} ${height}`} className="chart-svg" role="img" style={{ width: '100%', height: 'auto' }}>
      {data.map((row, index) => {
        const y = index * rowHeight + 4
        const barWidth = Math.max(2, ((trackRight - trackLeft) * row.value) / max)
        return (
          <g key={row.key}>
            <title>{`${row.label}: ${compact(row.value)}${row.detail ? ` (${row.detail})` : ''}`}</title>
            <text x={labelRight} y={y + barHeight - 3} textAnchor="end" className="chart-label">
              {clamp(row.label, 26)}
            </text>
            <rect x={trackLeft} y={y} width={trackRight - trackLeft} height={barHeight} rx={4} className="chart-track" />
            <path d={barPath(trackLeft, y, barWidth, barHeight)} fill={color} />
            <text x={trackRight + 12} y={y + barHeight - 3} className="chart-value">
              {compact(row.value)}
              {row.detail ? <tspan className="chart-muted"> · {row.detail}</tspan> : null}
            </text>
          </g>
        )
      })}
    </svg>
  )
}

/**
 * The application funnel: ordered stages down one ordinal ramp.
 *
 * These categories *do* have an order — an application cannot reach Offer without
 * passing Reviewed — so the ramp is carrying real information rather than
 * decorating the lengths. Each bar states its count and its share of everything
 * that came in, because the share is the number that says whether a stage is a
 * bottleneck.
 */
export function FunnelBars({ data }: { data: { key: string; label: string; value: number; share: number }[] }) {
  if (data.length === 0) return <p className="small muted chart-empty">No applications in this window.</p>

  const rowHeight = 34
  const barHeight = 18
  const labelRight = 128
  const trackLeft = 140
  const trackRight = 520
  const width = 640
  const height = data.length * rowHeight + 6
  const max = Math.max(...data.map((x) => x.value), 1)

  return (
    <svg viewBox={`0 0 ${width} ${height}`} className="chart-svg" role="img" style={{ width: '100%', height: 'auto' }}>
      {data.map((row, index) => {
        const y = index * rowHeight + 5
        const barWidth = Math.max(2, ((trackRight - trackLeft) * row.value) / max)
        return (
          <g key={row.key}>
            <title>{`${row.label}: ${compact(row.value)} (${Math.round(row.share * 100)}% of applications)`}</title>
            <text x={labelRight} y={y + barHeight - 4} textAnchor="end" className="chart-label">
              {clamp(row.label, 18)}
            </text>
            <rect x={trackLeft} y={y} width={trackRight - trackLeft} height={barHeight} rx={4} className="chart-track" />
            <path
              d={barPath(trackLeft, y, barWidth, barHeight)}
              fill={`var(--chart-ord-${Math.min(index + 1, 5)})`}
            />
            <text x={trackRight + 12} y={y + barHeight - 4} className="chart-value">
              {compact(row.value)}
              <tspan className="chart-muted"> · {Math.round(row.share * 100)}%</tspan>
            </text>
          </g>
        )
      })}
    </svg>
  )
}

export interface ShareDatum {
  key: string
  label: string
  value: number
  share: number
}

/**
 * Part-to-whole in one bar, with a legend.
 *
 * A 2px gap in the surface color separates the segments rather than a stroke
 * around each — a border adds ink that is not data, and the gap does the same job.
 * Segments are never labeled inside: there is no way to know from here whether
 * the text would fit, and a clipped label is worse than none. The legend carries
 * every value instead.
 */
export function ShareBar({ data }: { data: ShareDatum[] }) {
  const total = data.reduce((sum, row) => sum + row.value, 0)
  if (total === 0) return <p className="small muted chart-empty">No applications in this window.</p>

  const width = 640
  const barHeight = 22
  const gap = 2
  // Each segment starts where the ones before it end. Worked out up front rather
  // than by mutating a running cursor inside the JSX map.
  const offsets: number[] = []
  let cursor = 0
  for (const row of data) {
    offsets.push(cursor)
    cursor += (width * row.value) / total
  }

  return (
    <div>
      <svg
        viewBox={`0 0 ${width} ${barHeight}`}
        className="chart-svg"
        role="img"
        style={{ width: '100%', height: 'auto' }}
      >
        {data.map((row, index) => {
          const raw = (width * row.value) / total
          const segmentWidth = Math.max(0, raw - (index === data.length - 1 ? 0 : gap))
          const x = offsets[index]
          if (segmentWidth <= 0) return null
          return (
            <g key={row.key}>
              <title>{`${row.label}: ${compact(row.value)} (${Math.round(row.share * 100)}%)`}</title>
              <rect
                x={x}
                y={0}
                width={segmentWidth}
                height={barHeight}
                rx={index === 0 || index === data.length - 1 ? 4 : 0}
                fill={`var(--chart-${Math.min(index + 1, 5)})`}
              />
            </g>
          )
        })}
      </svg>
      <ul className="chart-legend">
        {data.map((row, index) => (
          <li key={row.key}>
            <span className="chart-swatch" style={{ background: `var(--chart-${Math.min(index + 1, 5)})` }} />
            <span>{row.label}</span>
            <span className="num tiny faint">
              {compact(row.value)} · {Math.round(row.share * 100)}%
            </span>
          </li>
        ))}
      </ul>
    </div>
  )
}

export interface TrendPoint {
  label: string
  value: number
}

/**
 * One series over time, as a line on a wash of its own hue.
 *
 * Deliberately one series per chart. Applications and hires belong on the same
 * page and not on the same axis — hires are an order of magnitude smaller, so on
 * a shared scale they flatline along the baseline, and a second y-axis would
 * invent a relationship the data does not have. Two small multiples, same width,
 * same x, each honest about its own range.
 */
export function TrendChart({
  points,
  color = 'var(--chart-1)',
  valueLabel,
}: {
  points: TrendPoint[]
  color?: string
  /** Names the series for the table twin, e.g. "Applications". */
  valueLabel: string
}) {
  if (points.length < 2) {
    return <p className="small muted chart-empty">Not enough weeks in this window to draw a trend.</p>
  }

  const width = 640
  const height = 170
  const left = 44
  const right = 628
  const top = 12
  const bottom = 132
  const max = Math.max(...points.map((p) => p.value), 1)
  const step = (right - left) / (points.length - 1)

  const x = (index: number) => left + index * step
  const y = (value: number) => bottom - (value / max) * (bottom - top)

  const line = points.map((point, index) => `${index === 0 ? 'M' : 'L'}${x(index).toFixed(1)} ${y(point.value).toFixed(1)}`).join(' ')
  const area = `${line} L${right} ${bottom} L${left} ${bottom} Z`

  const last = points[points.length - 1]
  // Two gridlines and the axis: enough to read a value off, not enough to compete
  // with the line.
  const ticks = [0, max / 2, max]
  // Never every week — at six or more they collide. Ends and middle carry it.
  const labeled = new Set([0, Math.floor((points.length - 1) / 2), points.length - 1])

  return (
    <div>
      <svg viewBox={`0 0 ${width} ${height}`} className="chart-svg" role="img" style={{ width: '100%', height: 'auto' }}>
        {ticks.map((tick) => (
          <g key={tick}>
            <line x1={left} x2={right} y1={y(tick)} y2={y(tick)} className="chart-grid" />
            <text x={left - 8} y={y(tick) + 4} textAnchor="end" className="chart-axis">
              {compact(Math.round(tick))}
            </text>
          </g>
        ))}

        <path d={area} fill={color} opacity={0.1} />
        <path d={line} fill="none" stroke={color} strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" />

        {points.map((point, index) => (
          <circle key={point.label} cx={x(index)} cy={y(point.value)} r={4} fill={color} className="chart-dot">
            <title>{`${point.label}: ${compact(point.value)} ${valueLabel.toLowerCase()}`}</title>
          </circle>
        ))}

        <text x={right} y={y(last.value) - 12} textAnchor="end" className="chart-value">
          {compact(last.value)}
        </text>

        {points.map((point, index) =>
          labeled.has(index) ? (
            <text
              key={`tick-${point.label}`}
              x={x(index)}
              y={bottom + 22}
              textAnchor={index === 0 ? 'start' : index === points.length - 1 ? 'end' : 'middle'}
              className="chart-axis"
            >
              {point.label}
            </text>
          ) : null,
        )}
      </svg>

      {/* The table twin. Every point is in the tooltip, but a tooltip is not a way
          to read a chart with a keyboard or a screen reader. */}
      <details className="chart-table">
        <summary className="tiny faint">See the numbers</summary>
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Week of</th>
                <th>{valueLabel}</th>
              </tr>
            </thead>
            <tbody>
              {points.map((point) => (
                <tr key={point.label}>
                  <td>{point.label}</td>
                  <td className="num">{compact(point.value)}</td>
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
 * A single ratio against its limit.
 *
 * A rate is one number and does not want a chart: a one-bar bar chart with an
 * axis says less than the number plus a track showing how much of the whole it
 * is. The track is a lighter step of the fill's own ramp so the state reads
 * across the whole bar rather than only across the filled part.
 */
export function RateMeter({
  label,
  rate,
  detail,
  color = 'var(--chart-1)',
}: {
  label: string
  /** 0–1. */
  rate: number
  detail?: string
  color?: string
}) {
  const percent = Math.max(0, Math.min(100, Math.round(rate * 100)))
  return (
    <div className="rate-meter">
      <div className="row" style={{ justifyContent: 'space-between', alignItems: 'baseline' }}>
        <span className="small">{label}</span>
        <b className="num">{percent}%</b>
      </div>
      <div
        className="rate-meter-track"
        role="progressbar"
        aria-label={label}
        aria-valuenow={percent}
        aria-valuemin={0}
        aria-valuemax={100}
      >
        <span style={{ width: `${percent}%`, background: color }} />
      </div>
      {detail ? <span className="tiny faint">{detail}</span> : null}
    </div>
  )
}
