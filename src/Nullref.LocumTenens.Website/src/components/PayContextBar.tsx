import { ChartFrame } from './Charts'
import { MarketDemoNote, SourceNote } from './SourceNote'
import { Notice, SkeletonLines } from './ui'
import { NOT_PUBLISHED } from '../lib/market'
import { CONVERSION_RULE, demoPayFactorText, formatHourly, hasStaffBand, hourlyAxis, worthHereText } from '../lib/payContext'
import { showsDemoNote } from '../lib/pay'
import { usePayContext } from '../lib/queries'
import type { PayContext } from '../lib/types'

/**
 * V4 — what clinicians on staff earn (BLS, real) beside what this board advertises for the same specialty and
 * state (demo), on one hourly axis. A posting's own pay can be marked on it (the job page).
 *
 * Both bands are the 25th to 75th percentile with the median as a tick. The two rows differ by more than colour:
 * the BLS band is solid, the advertised band dashed and labelled demo. A cell BLS does not publish (suppressed
 * or top-coded) is the words "not published" in place of a band, never a zero; the national band is then shown
 * as the reference. The conversion to an hourly figure is printed under the chart.
 */

export interface OwnPay {
  /** Hourly figures (already converted); `high` is null for a single figure. */
  low: number
  high: number | null
  label: string
}

interface Row {
  key: string
  label: string
  tag: string
  p25: number | null
  median: number | null
  p75: number | null
  color: string
  dashed: boolean
  missing?: string
}

const WIDTH = 720
const LEFT = 24
const RIGHT = 696
const ROW = 64

function bandText(row: Row): string {
  if (row.missing) return row.missing
  if (row.p25 == null || row.p75 == null) return NOT_PUBLISHED
  const median = row.median == null ? '' : `, median ${formatHourly(row.median)}`
  return `${formatHourly(row.p25)} to ${formatHourly(row.p75)}${median}`
}

export function PayContextBars({ ctx, own }: { ctx: PayContext; own?: OwnPay | null }) {
  const demoLabel = showsDemoNote() ? 'demo' : 'this board'
  const where = ctx.stateName ?? 'United States'

  const staffPublished = hasStaffBand(ctx)
  const rows: Row[] = [
    {
      key: 'bls',
      label: `Staff wage, ${where}`,
      tag: 'BLS, real',
      p25: staffPublished ? ctx.staffHourlyP25 ?? null : null,
      median: staffPublished ? ctx.staffHourlyMedian ?? null : null,
      p75: staffPublished ? ctx.staffHourlyP75 ?? null : null,
      color: 'var(--chart-1)',
      dashed: false,
      missing: !ctx.hasOccupation
        ? 'no matching BLS occupation'
        : staffPublished
          ? undefined
          : `not published${ctx.staffNote ? ` (${ctx.staffNote})` : ''}`,
    },
  ]
  // A state with no published staff wage keeps the national band as a reference, drawn on its own row.
  if (ctx.hasOccupation && !staffPublished && ctx.stateSlug && ctx.nationalStaffHourlyMedian != null) {
    rows.push({
      key: 'bls-us',
      label: 'Staff wage, United States',
      tag: 'BLS, real',
      p25: ctx.nationalStaffHourlyP25 ?? null,
      median: ctx.nationalStaffHourlyMedian ?? null,
      p75: ctx.nationalStaffHourlyP75 ?? null,
      color: 'var(--chart-1)',
      dashed: false,
    })
  }
  rows.push({
    key: 'adv',
    label: ctx.advertisedMarket ? `Advertised: ${ctx.advertisedMarket}` : `Advertised here, ${where}`,
    tag: demoLabel,
    p25: ctx.hasAdvertised ? ctx.advertisedHourlyP25 ?? null : null,
    median: ctx.hasAdvertised ? ctx.advertisedHourlyMedian ?? null : null,
    p75: ctx.hasAdvertised ? ctx.advertisedHourlyP75 ?? null : null,
    color: 'var(--chart-2)',
    dashed: true,
    missing: ctx.hasAdvertised ? undefined : 'not enough postings to say',
  })

  const axis = hourlyAxis([...rows.flatMap((r) => [r.p25, r.median, r.p75]), own?.low, own?.high])
  const x = (v: number) => LEFT + ((v - axis.min) / Math.max(1e-9, axis.max - axis.min)) * (RIGHT - LEFT)
  const height = rows.length * ROW + (own ? ROW : 0) + 40
  const axisY = rows.length * ROW + (own ? ROW : 0) + 6

  return (
    <div>
      <svg viewBox={`0 0 ${WIDTH} ${height}`} className="chart-svg" role="img" style={{ width: '100%', height: 'auto' }}
        aria-label="Staff wage and advertised pay on one hourly axis">
        {axis.ticks.map((tick) => (
          <g key={tick}>
            <line x1={x(tick)} x2={x(tick)} y1={0} y2={axisY} className="chart-grid" />
            <text x={x(tick)} y={axisY + 18} textAnchor="middle" className="chart-axis">
              {`$${tick}`}
            </text>
          </g>
        ))}
        <text x={LEFT} y={axisY + 34} className="chart-axis">
          dollars per hour
        </text>

        {rows.map((row, i) => {
          const top = i * ROW
          return (
            <g key={row.key} data-testid={`pay-band-${row.key}`}>
              <text x={LEFT} y={top + 16} className="chart-label">
                {row.label} <tspan className="chart-muted">({row.tag})</tspan>
              </text>
              <text x={RIGHT} y={top + 16} textAnchor="end" className="chart-value">
                {bandText(row)}
              </text>
              {row.p25 != null && row.p75 != null ? (
                <g>
                  <title>{`${row.label}: ${bandText(row)} (${row.tag})`}</title>
                  <rect
                    x={x(row.p25)}
                    y={top + 28}
                    width={Math.max(3, x(row.p75) - x(row.p25))}
                    height={16}
                    rx={4}
                    fill={row.color}
                    fillOpacity={row.dashed ? 0.18 : 0.5}
                    stroke={row.color}
                    strokeWidth={row.dashed ? 1.5 : 1}
                    strokeDasharray={row.dashed ? '4 3' : undefined}
                  />
                  {row.median != null ? (
                    <rect x={x(row.median) - 1.5} y={top + 24} width={3} height={24} rx={1.5} fill={row.color} />
                  ) : null}
                </g>
              ) : null}
            </g>
          )
        })}

        {own ? (
          <g data-testid="pay-band-own">
            <text x={LEFT} y={rows.length * ROW + 16} className="chart-label">
              This posting <tspan className="chart-muted">({demoLabel})</tspan>
            </text>
            <text x={RIGHT} y={rows.length * ROW + 16} textAnchor="end" className="chart-value">
              {own.label}
            </text>
            <g>
              <title>{`This posting: ${own.label}`}</title>
              {own.high != null ? (
                <rect x={x(own.low)} y={rows.length * ROW + 28} width={Math.max(3, x(own.high) - x(own.low))} height={16} rx={4}
                  fill="var(--chart-3)" fillOpacity={0.35} stroke="var(--chart-3)" strokeWidth={1.5} />
              ) : null}
              <path
                d={`M${x(own.low)} ${rows.length * ROW + 24}l7 12l-7 12l-7 -12z`}
                fill="var(--chart-3)"
              />
            </g>
          </g>
        ) : null}
      </svg>
    </div>
  )
}

/** Fetches the context for a market and draws the panel; the job page uses this. */
export function PayContextBar({
  specialtySlug,
  disciplineSlug,
  stateSlug,
  own,
  title,
}: {
  specialtySlug?: string
  disciplineSlug?: string
  stateSlug?: string
  own?: OwnPay | null
  title?: string
}) {
  const read = usePayContext(specialtySlug || disciplineSlug ? { specialtySlug, disciplineSlug, stateSlug } : null)
  if (read.error) return <Notice tone="error">{read.error}</Notice>
  if (!read.data) {
    return (
      <div className="card card-pad" aria-busy="true">
        <SkeletonLines count={4} />
      </div>
    )
  }
  return <PayContextPanel ctx={read.data} own={own} title={title} />
}

/**
 * The whole panel: the bars, the conversion rule, the "worth here" line, the table twin, the demo note and the
 * sources. `own` marks a posting's pay on the axis (the job page); `showFactor` (the `/pay` state pages) says how
 * seeded demo pay is scaled for the state.
 */
export function PayContextPanel({
  ctx,
  own,
  title = 'What staff earn and what is advertised',
  showFactor = false,
}: {
  ctx: PayContext
  own?: OwnPay | null
  title?: string
  showFactor?: boolean
}) {
  const stateSlug = ctx.stateSlug

  const worth = worthHereText(ctx)
  const factorText = showFactor && showsDemoNote() ? demoPayFactorText(ctx) : null
  const scaledNote = showFactor && showsDemoNote() && stateSlug && ctx.demoPayFactor == null && !ctx.hasOccupation
  const unitNote =
    ctx.hasAdvertised && ctx.advertisedUnit && ctx.advertisedUnit !== 'Hour'
      ? ` The advertised figures are quoted ${ctx.advertisedUnit === 'Year' ? 'per year' : ctx.advertisedUnit === 'Week' ? 'per week' : 'per day'} and converted.`
      : ''

  return (
    <section className="card card-pad" data-testid="pay-context">
      <ChartFrame title={title} note={ctx.occupationTitle ? `BLS occupation: ${ctx.occupationTitle} (${ctx.socCode})` : undefined}>
        <PayContextBars ctx={ctx} own={own} />
        <p className="tiny faint" data-testid="pay-conversion-rule">
          {ctx.conversionRule || CONVERSION_RULE}
          {unitNote}
        </p>
        {worth ? (
          <p className="small" data-testid="pay-worth-here">
            {worth}
          </p>
        ) : null}
        {factorText ? (
          <p className="small" data-testid="pay-demo-factor">
            {factorText}
          </p>
        ) : null}
        {scaledNote ? (
          <p className="small muted" data-testid="pay-demo-factor">
            Demo pay for this credential is not scaled by state: BLS publishes no matching occupation wage.
          </p>
        ) : null}

        <details className="chart-table">
          <summary className="tiny faint">See the numbers</summary>
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Hourly</th>
                  <th>25th percentile</th>
                  <th>Median</th>
                  <th>75th percentile</th>
                </tr>
              </thead>
              <tbody>
                <tr>
                  <td>BLS staff wage, {ctx.stateName ?? 'United States'} (real)</td>
                  <td className="num">{formatHourly(ctx.staffHourlyP25)}</td>
                  <td className="num">{formatHourly(ctx.staffHourlyMedian)}</td>
                  <td className="num">{formatHourly(ctx.staffHourlyP75)}</td>
                </tr>
                {ctx.stateSlug ? (
                  <tr>
                    <td>BLS staff wage, United States (real)</td>
                    <td className="num">{formatHourly(ctx.nationalStaffHourlyP25)}</td>
                    <td className="num">{formatHourly(ctx.nationalStaffHourlyMedian)}</td>
                    <td className="num">{formatHourly(ctx.nationalStaffHourlyP75)}</td>
                  </tr>
                ) : null}
                <tr>
                  <td>{ctx.advertisedMarket ? `Advertised: ${ctx.advertisedMarket}` : 'Advertised here'} ({showsDemoNote() ? 'demo' : 'this board'})</td>
                  <td className="num">{formatHourly(ctx.advertisedHourlyP25)}</td>
                  <td className="num">{formatHourly(ctx.advertisedHourlyMedian)}</td>
                  <td className="num">{formatHourly(ctx.advertisedHourlyP75)}</td>
                </tr>
              </tbody>
            </table>
          </div>
        </details>
      </ChartFrame>
      <MarketDemoNote>The advertised range is worked out from seeded sample listings on this demo board, not from real jobs. Staff wages are BLS survey figures.</MarketDemoNote>
      <SourceNote sources={ctx.sources} />
    </section>
  )
}
