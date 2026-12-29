import { ChartFrame } from './Charts'
import { SourceNote } from './SourceNote'
import { Notice, SkeletonLines } from './ui'
import { bandShare, claimedText, formatDollarsShort, quarterLabel, ruralUrbanSentence } from '../lib/buyers'
import { formatShare, niceTicks, NOT_PUBLISHED } from '../lib/market'
import { useStateBuyers } from '../lib/queries'
import type { CountBand, StateBuyers } from '../lib/types'

/**
 * V5 and V6 on `/market/{state}` — who buys temporary clinical labor in the state, from two federal files:
 * hospitals' contract labor against their salaries (CMS cost reports) and nursing homes' agency share of direct-care
 * hours (CMS Payroll-Based Journal). Counts and shares only: no hospital or nursing home is named on a public page.
 *
 * Charts follow the rules in `Charts.tsx`: colour from the `--chart-*` properties, text in `currentColor`, every
 * value printed on the chart (counts above the columns, percentages at each point) and a table twin under it.
 */

const compact = (n: number) => Math.round(n).toLocaleString('en-US')

/** A histogram: one column per band, its count above it, its label under it. */
function BandColumns({ bands, unit, color = 'var(--chart-1)' }: { bands: CountBand[]; unit: string; color?: string }) {
  if (bands.length === 0) return null
  const width = 640
  const height = 190
  const left = 12
  const right = 628
  const top = 22
  const bottom = 148
  const slot = (right - left) / bands.length
  const barWidth = slot * 0.62
  const max = Math.max(1, ...bands.map((b) => b.count))

  return (
    <div>
      <svg
        viewBox={`0 0 ${width} ${height}`}
        className="chart-svg"
        role="img"
        aria-label={`Number of ${unit} in each band`}
        style={{ width: '100%', height: 'auto' }}
      >
        <line x1={left} x2={right} y1={bottom} y2={bottom} className="chart-axis" />
        {bands.map((b, i) => {
          const h = (b.count / max) * (bottom - top)
          const x = left + i * slot + (slot - barWidth) / 2
          return (
            <g key={b.label}>
              <title>{`${b.label}: ${compact(b.count)} ${unit}`}</title>
              <rect x={x} y={bottom - h} width={barWidth} height={Math.max(b.count > 0 ? 2 : 0, h)} rx={3} fill={color} />
              <text x={x + barWidth / 2} y={bottom - h - 6} textAnchor="middle" className="chart-value">
                {compact(b.count)}
              </text>
              <text x={x + barWidth / 2} y={bottom + 18} textAnchor="middle" className="chart-label">
                {b.label}
              </text>
            </g>
          )
        })}
      </svg>
      <details className="chart-table">
        <summary className="tiny faint">See the numbers</summary>
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Band</th>
                <th>{unit.charAt(0).toUpperCase() + unit.slice(1)}</th>
                <th>Share of {unit}</th>
              </tr>
            </thead>
            <tbody>
              {bands.map((b) => (
                <tr key={b.label}>
                  <td>{b.label}</td>
                  <td className="num">{compact(b.count)}</td>
                  <td className="num">{bandShare(b, bands)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </div>
  )
}

/** Agency share by quarter: the state against the nation, two lines, every point printed, a table twin. */
export function AgencyTrend({ trend, stateName }: { trend: StateBuyers['nursingHomes']['trend']; stateName: string }) {
  const points = trend.filter((p) => p.stateShare != null || p.nationalShare != null)
  if (points.length < 2) return <p className="small muted chart-empty">Too few quarters are published to draw a trend.</p>

  const width = 640
  const height = 215
  const left = 52
  const right = 540
  const inset = 34
  const top = 26
  const bottom = 168
  const values = points.flatMap((p) => [p.stateShare, p.nationalShare]).filter((v): v is number => v != null)
  const ticks = niceTicks(0, Math.max(...values) * 1.25, 4)
  const yMax = ticks[ticks.length - 1]
  // Points are inset from both ends so a value label never lands on the axis labels or the line names.
  const x = (i: number) => left + inset + (i / (points.length - 1)) * (right - left - 2 * inset)
  const y = (v: number) => bottom - (v / yMax) * (bottom - top)
  const line = (pick: (p: (typeof points)[number]) => number | null | undefined) =>
    points
      .map((p, i) => ({ i, v: pick(p) }))
      .filter((p): p is { i: number; v: number } => p.v != null)
      .map((p, k) => `${k === 0 ? 'M' : 'L'}${x(p.i).toFixed(1)} ${y(p.v).toFixed(1)}`)
      .join(' ')

  const last = points[points.length - 1]
  return (
    <div>
      <svg
        viewBox={`0 0 ${width} ${height}`}
        className="chart-svg"
        role="img"
        aria-label={`Share of nursing-home direct-care hours bought from agencies, ${stateName} against the nation, by quarter`}
        style={{ width: '100%', height: 'auto' }}
      >
        {ticks.map((t) => (
          <g key={t}>
            <line x1={left} x2={right} y1={y(t)} y2={y(t)} stroke="currentColor" strokeOpacity={0.12} />
            <text x={left - 6} y={y(t) + 4} textAnchor="end" className="chart-label">
              {formatShare(t)}
            </text>
          </g>
        ))}
        <path d={line((p) => p.nationalShare)} fill="none" stroke="var(--chart-2)" strokeWidth={2} strokeDasharray="6 4" />
        <path d={line((p) => p.stateShare)} fill="none" stroke="var(--chart-1)" strokeWidth={2.5} />
        {points.map((p, i) => {
          const stateAbove = (p.stateShare ?? 0) >= (p.nationalShare ?? 0)
          return (
            <g key={p.quarter}>
              {p.stateShare != null ? (
                <>
                  <circle cx={x(i)} cy={y(p.stateShare)} r={3.5} fill="var(--chart-1)" />
                  <text x={x(i)} y={y(p.stateShare) + (stateAbove ? -9 : 17)} textAnchor="middle" className="chart-value">
                    {formatShare(p.stateShare)}
                  </text>
                </>
              ) : null}
              {p.nationalShare != null ? (
                <>
                  <circle cx={x(i)} cy={y(p.nationalShare)} r={3} fill="var(--chart-2)" />
                  <text x={x(i)} y={y(p.nationalShare) + (stateAbove ? 17 : -9)} textAnchor="middle" className="chart-value chart-muted">
                    {formatShare(p.nationalShare)}
                  </text>
                </>
              ) : null}
              <text x={x(i)} y={bottom + 22} textAnchor="middle" className="chart-label">
                {quarterLabel(p.quarter)}
              </text>
            </g>
          )
        })}
        {last.stateShare != null ? (
          <text x={right - inset + 30} y={y(last.stateShare) + 4} className="chart-label" style={{ fill: 'currentColor' }}>
            {stateName}
          </text>
        ) : null}
        {last.nationalShare != null ? (
          <text x={right - inset + 30} y={y(last.nationalShare) + 4} className="chart-label chart-muted">
            U.S.
          </text>
        ) : null}
      </svg>
      <details className="chart-table">
        <summary className="tiny faint">See the numbers</summary>
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Quarter</th>
                <th>{stateName}</th>
                <th>United States</th>
              </tr>
            </thead>
            <tbody>
              {points.map((p) => (
                <tr key={p.quarter}>
                  <td>{quarterLabel(p.quarter)}</td>
                  <td className="num">{formatShare(p.stateShare)}</td>
                  <td className="num">{formatShare(p.nationalShare)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </div>
  )
}

function Fact({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <div>
      <dt className="tiny faint">{label}</dt>
      <dd style={{ margin: 0, fontSize: 20, fontWeight: 650 }}>{value}</dd>
      {hint ? <p className="tiny faint" style={{ margin: '2px 0 0' }}>{hint}</p> : null}
    </div>
  )
}

/** V5, the hospital card. */
export function HospitalContractLaborCard({ data }: { data: StateBuyers }) {
  const h = data.hospitals
  const rural = h.settings.find((s) => s.setting === 'Rural')
  const urban = h.settings.find((s) => s.setting === 'Urban')
  const sentence = ruralUrbanSentence(rural?.share, urban?.share)
  const sources = data.sources.filter((s) => s.key === 'cms-cost-report')

  return (
    <section className="card card-pad stack" style={{ gap: 14 }} data-testid="buyers-hospitals">
      <h2 style={{ fontSize: 16 }}>What {data.stateName} hospitals spend on contract labor</h2>
      <p className="small muted" style={{ margin: 0 }}>
        Contract labor is clinical work bought from staffing firms and agencies instead of employed on payroll. Each
        hospital reports what it paid for direct patient care; set against what it pays its own staff, it shows how much
        of the hospital's labor is rented.
      </p>
      {h.withSalariesCount === 0 ? (
        <Notice tone="info">No hospital filing with a salary figure is published for {data.stateName}.</Notice>
      ) : (
        <>
          <dl className="grid" style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(190px, 1fr))', gap: 16, margin: 0 }}>
            <Fact label="Contract labor, direct patient care" value={formatDollarsShort(h.totalContractLabor)} hint={`${h.withSalariesCount} hospitals`} />
            <Fact
              label="As a share of salaries"
              value={h.contractLaborShare == null ? NOT_PUBLISHED : formatShare(h.contractLaborShare)}
              hint={h.nationalShare == null ? undefined : `United States: ${formatShare(h.nationalShare)}`}
            />
            <Fact label="Hospitals claiming any" value={compact(h.claimedContractLaborCount)} hint={`of ${compact(h.withSalariesCount)} with a salary figure`} />
          </dl>
          <p className="tiny faint" style={{ margin: 0 }}>{claimedText(h.claimedContractLaborCount, h.withSalariesCount)}</p>

          <ChartFrame title="Hospitals by contract labor as a share of salaries" note="Number of hospitals in each band.">
            {h.bands.length > 0 ? (
              <BandColumns bands={h.bands} unit="hospitals" />
            ) : (
              <p className="small muted chart-empty">Too few hospitals reported to publish a distribution (fewer than five).</p>
            )}
          </ChartFrame>

          <div>
            <h3 style={{ fontSize: 14, margin: '0 0 6px' }}>Rural and urban</h3>
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Setting</th>
                    <th>Hospitals</th>
                    <th>Contract labor</th>
                    <th>Share of salaries</th>
                  </tr>
                </thead>
                <tbody>
                  {h.settings.map((s) => (
                    <tr key={s.setting}>
                      <td>{s.setting}</td>
                      <td className="num">{compact(s.hospitals)}</td>
                      <td className="num">{formatDollarsShort(s.contractLabor)}</td>
                      <td className="num">{formatShare(s.share)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {sentence ? <p className="small muted" style={{ margin: '8px 0 0' }}>{sentence}</p> : null}
            <p className="tiny faint" style={{ margin: '6px 0 0' }}>Rural means the hospital sits outside every metro area (from the Medicare CBSA on its report), not that Medicare pays it as rural: many metro hospitals reclassify for payment. A dash means fewer than five hospitals reported, too few to publish.</p>
          </div>
        </>
      )}
      <SourceNote sources={sources}>{data.caveat.split('. Nursing-home')[0]}.</SourceNote>
    </section>
  )
}

/** V6, the nursing-home card. */
export function NursingHomeAgencyCard({ data }: { data: StateBuyers }) {
  const n = data.nursingHomes
  const sources = data.sources.filter((s) => s.key === 'cms-pbj')
  return (
    <section className="card card-pad stack" style={{ gap: 14 }} data-testid="buyers-nursing-homes">
      <h2 style={{ fontSize: 16 }}>How much nursing-home care in {data.stateName} is bought from agencies</h2>
      <p className="small muted" style={{ margin: 0 }}>
        Nursing homes report every hour worked by registered nurses, licensed practical nurses and nursing assistants, and
        whether the worker was an employee or came through a contract or agency. The agency share is the contract hours
        divided by all of them.
      </p>
      <ChartFrame title={`Agency share of direct-care hours by quarter`} note={`${data.stateName} (solid line) against the United States (dashed line).`}>
        <AgencyTrend trend={n.trend} stateName={data.stateName} />
      </ChartFrame>
      <ChartFrame
        title={`Homes by agency share${n.latestQuarter ? `, ${quarterLabel(n.latestQuarter)}` : ''}`}
        note="Number of nursing homes in each band."
      >
        {n.bands.length > 0 ? (
          <BandColumns bands={n.bands} unit="nursing homes" color="var(--chart-3)" />
        ) : (
          <p className="small muted chart-empty">Too few nursing homes reported to publish a distribution (fewer than five).</p>
        )}
      </ChartFrame>
      <SourceNote sources={sources}>Direct-care hours of RNs, LPNs and nursing assistants; employee and contract hours.</SourceNote>
    </section>
  )
}

/** Both cards with one fetch. Nothing on error: this is context on a page about shortage areas. */
export function StateBuyersSection({ stateSlug }: { stateSlug: string }) {
  const buyers = useStateBuyers(stateSlug)
  if (buyers.error) return null
  if (!buyers.data) {
    return (
      <div className="card card-pad" aria-busy="true" data-testid="buyers-loading">
        <SkeletonLines count={5} />
      </div>
    )
  }
  return (
    <>
      <HospitalContractLaborCard data={buyers.data} />
      <NursingHomeAgencyCard data={buyers.data} />
    </>
  )
}
