import { useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { Checkbox, Chip, EmptyState, Field, Notice, Select, SkeletonLines, TextInput } from './ui'
import { useLookups } from '../lib/lookups'
import { formatNumber, formatPay } from '../lib/format'
import {
  BLANK_CALCULATOR,
  bandLabel,
  bandTone,
  buildCalculatorInput,
  calculatorIssue,
  calculatorKey,
  fallbackNote,
  formatAsOf,
  formatDollars,
  formatDollarsAndCents,
  formatMedian,
  formatTypicalRange,
  isNonConus,
  payUnitNoun,
  showsDemoNote,
  weekLabel,
} from '../lib/pay'
import type { CalculatorForm } from '../lib/pay'
import { useDebounced, useLocationInsight, usePayCalculation, usePayContext, usePerDiem, useRateCheck } from '../lib/queries'
import { rentVsStipendText } from '../lib/payContext'
import type { AsyncState } from '../lib/queries'
import { payCalculatorPath } from '../lib/seo'
import type { CompUnit, RateBenchmark, RateCheck, RateCheckQuery, RateTrend, UnderpricedJob } from '../lib/types'

/**
 * The shared pieces of Rate Benchmarks: the range card, the trend, the calculator, the facility
 * rate check and the underpriced list. Pages compose them; none of them fetches the range
 * itself, so the same card reads the same on the public page and in the job editor.
 *
 * Every figure here is advertised pay from this board's open postings. The wording says so.
 */

/* ------------------------------------------------------------------ the notes */

/** Shown wherever seeded data drives the numbers. */
export function PayDemoNote({ withPublicData = false }: { withPublicData?: boolean }) {
  if (!showsDemoNote()) return null
  // A market page also carries real public figures; say which is which instead of calling the whole page sample data.
  if (withPublicData) {
    return (
      <div className="demo-note" data-testid="pay-demo-note">
        <strong>What is demo data here.</strong> The advertised pay, its weekly trend and the posting counts come from seeded
        sample postings and generated sample history; they do not describe a real market. The staff wages (BLS), price
        parity (BEA) and workforce projections (HRSA) are public data, sourced under each panel.
      </div>
    )
  }
  return (
    <div className="demo-note" data-testid="pay-demo-note">
      <strong>Demo data.</strong> Every figure on this page comes from seeded sample postings, and the weekly trend
      is generated sample history. None of it describes a real market.
    </div>
  )
}

/** The limits of the data, on every page that shows a pay figure. */
export function PayLimits() {
  return (
    <section className="card card-pad" aria-labelledby="pay-limits-title" data-testid="pay-limits">
      <h2 id="pay-limits-title" style={{ fontSize: 14, marginBottom: 8 }}>
        What these numbers are, and are not
      </h2>
      <ul className="small muted" style={{ paddingLeft: 18, display: 'grid', gap: 6 }}>
        <li>
          <strong>Advertised pay.</strong> Figures come from the pay quoted on this board's open postings. They are not
          offers accepted or pay received.
        </li>
        <li>
          <strong>Typical range.</strong> The 25th to 75th percentile of the postings, so a single outlier does not set
          it. A posting quoting a band counts at the midpoint of its band.
        </li>
        <li>
          <strong>Enough postings, or no number.</strong> A market with too few postings shows &ldquo;not enough
          data&rdquo; instead of a figure, and where we widen to a bigger market we say so.
        </li>
        <li>
          <strong>One unit at a time.</strong> In the typical-range card, hourly, daily, weekly and annual pay are never
          averaged together or converted. Only the staff-wage comparison converts to an hourly figure, by the rule
          printed under it.
        </li>
        <li>
          <strong>Gross, not net.</strong> The calculator shows gross amounts and does not estimate tax. Stipends are
          typically non-taxable only if you qualify, which depends on your tax home; ask a tax professional.
        </li>
        <li>
          <strong>The federal per diem is a reference.</strong> It is shown beside a package for comparison and is
          never added to pay. Alaska, Hawaii and the territories are not covered by it.
        </li>
      </ul>
    </section>
  )
}

/* ------------------------------------------------------------- range and card */

function RangeBar({ b }: { b: RateBenchmark }) {
  if (b.p25 == null || b.p75 == null || b.median == null) return null
  const span = b.p75 - b.p25
  // The median's place inside the typical range, kept off the very ends so the marker is visible.
  const at = span > 0 ? Math.min(96, Math.max(4, ((b.median - b.p25) / span) * 100)) : 50
  return (
    <div
      aria-hidden="true"
      style={{ position: 'relative', height: 10, borderRadius: 5, background: 'var(--chart-track)', margin: '14px 0 6px' }}
    >
      <div style={{ position: 'absolute', inset: 0, borderRadius: 5, background: 'var(--chart-1)', opacity: 0.35 }} />
      <div
        style={{
          position: 'absolute',
          left: `${at}%`,
          top: -3,
          width: 3,
          height: 16,
          borderRadius: 2,
          background: 'var(--chart-1)',
        }}
      />
    </div>
  )
}

/** The typical range for one market, or the honest "not enough data". */
export function BenchmarkCard({
  state,
  requested,
  title,
}: {
  state: AsyncState<RateBenchmark>
  requested: { specialty?: string | null; discipline?: string | null; state?: string | null }
  title?: string
}) {
  const b = state.data
  if (state.loading) {
    return (
      <div className="card card-pad" data-testid="pay-benchmark-loading">
        <SkeletonLines count={4} />
      </div>
    )
  }
  if (state.error) return <Notice tone="error">{state.error}</Notice>
  if (!b) return null

  if (!b.hasData) {
    return (
      <div className="card" data-testid="pay-benchmark-nodata">
        <EmptyState icon="dollar" title="Not enough data for a pay range here">
          Fewer than {b.minimumPostings} open postings match, in this market or the wider ones we fall back to. We would
          rather show nothing than a number that rests on one or two jobs. Try another specialty or state.
        </EmptyState>
      </div>
    )
  }

  const note = fallbackNote(b.level, requested, b)
  const asOf = formatAsOf(b.asOfDate)
  return (
    <div className="card card-pad" data-testid="pay-benchmark">
      <div className="row" style={{ justifyContent: 'space-between', marginBottom: 6 }}>
        <h2 style={{ fontSize: 14 }}>{title ?? 'Typical advertised pay'}</h2>
        <Chip tone="neutral">{payUnitNoun(b.compUnit)} pay</Chip>
      </div>
      <div className="apply-pay num" style={{ fontSize: 28 }} data-testid="pay-typical-range">
        {formatTypicalRange(b)}
        <small>Typical range (25th–75th percentile)</small>
      </div>
      <RangeBar b={b} />
      <ul className="side-list" style={{ marginTop: 10 }}>
        <li>
          <span className="k">Median</span>
          <span className="v num" data-testid="pay-median">
            {formatMedian(b)}
          </span>
        </li>
        <li>
          <span className="k">Open postings counted</span>
          <span className="v num">{formatNumber(b.postingCount)}</span>
        </li>
        {asOf ? (
          <li>
            <span className="k">As of</span>
            <span className="v">{asOf}</span>
          </li>
        ) : null}
      </ul>
      {note ? (
        <p className="small" style={{ marginTop: 12 }} data-testid="pay-fallback-note">
          <strong>Wider market shown.</strong> {note}
        </p>
      ) : null}
    </div>
  )
}

/* --------------------------------------------------------------------- trend */

/** The weekly median with the 25th–75th band behind it. */
export function TrendBand({ state }: { state: AsyncState<RateTrend> }) {
  const trend = state.data
  if (state.loading) return <SkeletonLines count={3} />
  if (state.error) return <Notice tone="error">{state.error}</Notice>
  if (!trend || !trend.hasData || trend.points.length < 2) {
    return (
      <p className="small muted chart-empty" data-testid="pay-trend-empty">
        Not enough weeks of data to draw a trend for this market.
      </p>
    )
  }

  const pts = trend.points
  const width = 640
  const height = 190
  const left = 56
  const right = 628
  const top = 12
  const bottom = 150
  const lo = Math.min(...pts.map((p) => p.p25))
  const hi = Math.max(...pts.map((p) => p.p75))
  // A flat market still needs a drawable axis.
  const pad = Math.max((hi - lo) * 0.1, hi * 0.02, 1)
  const min = Math.max(0, lo - pad)
  const max = hi + pad
  const step = (right - left) / (pts.length - 1)
  const x = (i: number) => left + i * step
  const y = (v: number) => bottom - ((v - min) / (max - min)) * (bottom - top)

  const upper = pts.map((p, i) => `${x(i).toFixed(1)} ${y(p.p75).toFixed(1)}`)
  const lower = pts.map((p, i) => `${x(i).toFixed(1)} ${y(p.p25).toFixed(1)}`).reverse()
  const band = `M${upper.join(' L')} L${lower.join(' L')} Z`
  const line = pts.map((p, i) => `${i === 0 ? 'M' : 'L'}${x(i).toFixed(1)} ${y(p.median).toFixed(1)}`).join(' ')
  const ticks = [min, (min + max) / 2, max]
  const labeled = new Set([0, Math.floor((pts.length - 1) / 2), pts.length - 1])
  const unit = trend.compUnit

  return (
    <div data-testid="pay-trend">
      <svg
        viewBox={`0 0 ${width} ${height}`}
        className="chart-svg"
        role="img"
        aria-label={`Median advertised ${payUnitNoun(unit)} pay by week, with the typical range shaded`}
        style={{ width: '100%', height: 'auto' }}
      >
        {ticks.map((t) => (
          <g key={t}>
            <line x1={left} x2={right} y1={y(t)} y2={y(t)} className="chart-grid" />
            <text x={left - 8} y={y(t) + 4} textAnchor="end" className="chart-axis">
              {formatDollars(t)}
            </text>
          </g>
        ))}
        <path d={band} fill="var(--chart-1)" opacity={0.14} />
        <path d={line} fill="none" stroke="var(--chart-1)" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" />
        {pts.map((p, i) => (
          <circle key={p.weekStart} cx={x(i)} cy={y(p.median)} r={3.5} fill="var(--chart-1)">
            <title>{`Week of ${weekLabel(p.weekStart)}: median ${formatPay(p.median, unit)} (${formatPay(p.p25, unit, p.p75)}), ${p.postingCount} postings`}</title>
          </circle>
        ))}
        {pts.map((p, i) =>
          labeled.has(i) ? (
            <text
              key={`t-${p.weekStart}`}
              x={x(i)}
              y={bottom + 22}
              textAnchor={i === 0 ? 'start' : i === pts.length - 1 ? 'end' : 'middle'}
              className="chart-axis"
            >
              {weekLabel(p.weekStart)}
            </text>
          ) : null,
        )}
      </svg>
      <p className="tiny faint">Line: weekly median. Shaded band: the typical range (25th–75th percentile).</p>
      <details className="chart-table">
        <summary className="tiny faint">See the numbers</summary>
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Week of</th>
                <th>25th</th>
                <th>Median</th>
                <th>75th</th>
                <th>Postings</th>
              </tr>
            </thead>
            <tbody>
              {pts.map((p) => (
                <tr key={p.weekStart}>
                  <td>{weekLabel(p.weekStart)}</td>
                  <td className="num">{formatPay(p.p25, unit)}</td>
                  <td className="num">{formatPay(p.median, unit)}</td>
                  <td className="num">{formatPay(p.p75, unit)}</td>
                  <td className="num">{formatNumber(p.postingCount)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </div>
  )
}

/* ---------------------------------------------------------------- calculator */

/** The housing stipend as typed, or null when it is blank or not a number. */
function stipendWeekly(text: string): number | null {
  const n = Number(text.replace(/[$,\s]/g, ''))
  return text.trim() !== '' && Number.isFinite(n) ? n : null
}

/**
 * The weekly pay calculator. Gross amounts only; nothing is stored. The federal per diem is
 * fetched on its own and shown beside the answer, so a place with no federal rate (or a failed
 * lookup) never blocks the calculation.
 */
export function PayCalculator({
  initial = BLANK_CALCULATOR,
  heading = 'Pay calculator',
  compact = false,
  referenceId,
}: {
  initial?: CalculatorForm
  heading?: string
  /** Embedded on a job page: no link to the full page, tighter spacing. */
  compact?: boolean
  /** The posting the form was pre-filled from: its county's median rent is shown beside the housing stipend. */
  referenceId?: string
}) {
  const lookups = useLookups()
  const [form, setForm] = useState<CalculatorForm>(initial)
  const [showPerDiem, setShowPerDiem] = useState(false)

  const issue = calculatorIssue(form)
  // Typing a rate fires nothing until the visitor pauses.
  const settled = useDebounced(form, 450)
  const input = useMemo(() => buildCalculatorInput(settled), [settled])
  const key = calculatorKey(input)
  const calc = usePayCalculation(input, key)

  const state = form.stateSlug ? lookups.stateBySlug(form.stateSlug) : undefined
  const noFederalRate = !!state && isNonConus(state.abbr)
  const perDiem = usePerDiem(showPerDiem && form.stateSlug && !noFederalRate ? form.stateSlug : null, form.city.trim())

  function set<K extends keyof CalculatorForm>(name: K, value: CalculatorForm[K]) {
    setForm((f) => ({ ...f, [name]: value }))
  }

  // What the state's prices and (for a posting) the county's rent say about the housing stipend. Context, never a block.
  const priceContext = usePayContext(form.stateSlug ? { stateSlug: form.stateSlug } : null)
  const county = useLocationInsight(referenceId ?? null)
  const parity = priceContext.data?.statePriceParity ?? null
  const rentText = rentVsStipendText(county.data?.countyFips == null ? null : county.data.medianGrossRent, stipendWeekly(form.housing))

  const jobStates = lookups.states.filter((x) => x.isJobLocation)
  const result = calc.data
  const rateLabel = form.mode === 'hourly' ? 'Hourly rate ($)' : 'Weekly taxable pay ($)'

  return (
    <div className={compact ? undefined : "card card-pad"} data-testid="pay-calculator">
      <div className="row" style={{ justifyContent: 'space-between', marginBottom: 12 }}>
        <h2 style={{ fontSize: compact ? 14 : 16 }}>{heading}</h2>
        {compact ? (
          <Link to={payCalculatorPath()} className="small">
            Open full calculator
          </Link>
        ) : null}
      </div>

      <div className="form-grid">
        <Field label="Enter">
          <Select
            value={form.mode}
            onChange={(e) => set('mode', e.target.value as CalculatorForm['mode'])}
            aria-label="Rate type"
          >
            <option value="hourly">An hourly rate</option>
            <option value="weekly">A weekly taxable figure</option>
          </Select>
        </Field>
        <Field label={rateLabel}>
          <TextInput
            inputMode="decimal"
            value={form.rate}
            onChange={(e) => set('rate', e.target.value)}
            placeholder={form.mode === 'hourly' ? '55' : '1980'}
            aria-label={rateLabel}
          />
        </Field>
        <Field label="Hours per week">
          <TextInput inputMode="decimal" value={form.hoursPerWeek} onChange={(e) => set('hoursPerWeek', e.target.value)} />
        </Field>
        <Field label="Weeks">
          <TextInput inputMode="numeric" value={form.weeks} onChange={(e) => set('weeks', e.target.value)} />
        </Field>
        <Field label="Housing stipend per week ($)" hint="From the posting or your recruiter. Leave blank for none.">
          <TextInput inputMode="decimal" value={form.housing} onChange={(e) => set('housing', e.target.value)} />
        </Field>
        <Field label="Meals stipend per week ($)" hint="Same: leave blank for none.">
          <TextInput inputMode="decimal" value={form.meals} onChange={(e) => set('meals', e.target.value)} />
        </Field>
      </div>

      {parity != null || rentText ? (
        <div className="small muted stack" style={{ gap: 4, marginTop: 10 }} data-testid="pay-calculator-context">
          {parity != null ? (
            <p style={{ margin: 0 }} data-testid="pay-calculator-parity">
              Prices in {priceContext.data?.stateName ?? 'this state'} run at {parity.toFixed(1)} where the US average is 100 (BEA regional price
              parities), so a dollar goes {parity > 100 ? 'not as far' : parity < 100 ? 'further' : 'exactly as far'}{parity === 100 ? '' : ' here than the national average'}.
            </p>
          ) : null}
          {rentText ? (
            <p style={{ margin: 0 }} data-testid="pay-calculator-rent">
              {rentText}
            </p>
          ) : null}
        </div>
      ) : null}

      {issue ? (
        <p className="small" role="alert" style={{ color: 'var(--danger, #b42318)', marginTop: 10 }}>
          {issue}
        </p>
      ) : null}

      <div style={{ marginTop: 16 }} aria-live="polite">
        {!issue && !input ? (
          <p className="small muted">Enter a rate to see the weekly and contract totals.</p>
        ) : calc.error ? (
          <Notice tone="error">{calc.error}</Notice>
        ) : calc.loading || !result ? (
          !issue ? <SkeletonLines count={3} /> : null
        ) : (
          <div data-testid="pay-calculator-result">
            <div className="apply-pay num" style={{ fontSize: 26 }} data-testid="pay-weekly-gross">
              {formatDollars(result.weeklyGross)}
              <small>Weekly gross</small>
            </div>
            <ul className="side-list" style={{ marginTop: 12 }}>
              <li>
                <span className="k">Taxable pay per week</span>
                <span className="v num" data-testid="pay-weekly-taxable">
                  {formatDollars(result.weeklyTaxable)}
                </span>
              </li>
              <li>
                <span className="k">Stipends per week</span>
                <span className="v num" data-testid="pay-weekly-stipends">
                  {formatDollars(result.weeklyStipends)}
                </span>
              </li>
              <li>
                <span className="k">Contract total ({form.weeks} weeks)</span>
                <span className="v num" data-testid="pay-contract-total">
                  {formatDollars(result.contractTotal)}
                </span>
              </li>
              <li>
                <span className="k">Blended hourly rate</span>
                <span className="v num" data-testid="pay-blended">
                  {formatDollarsAndCents(result.blendedHourly)}/hr
                </span>
              </li>
            </ul>
            <p className="tiny faint" style={{ marginTop: 10 }}>
              The blended rate is weekly gross divided by hours worked. Recruiters quote it because it puts a package
              with stipends beside a plain hourly rate. Stipends are typically non-taxable if you qualify, which depends
              on your tax home; this is gross pay with no tax estimate, and nothing you enter is stored.
            </p>
          </div>
        )}
      </div>

      <div style={{ marginTop: 16, paddingTop: 14, borderTop: '1px solid var(--line)' }}>
        <Checkbox label="Show the federal per diem for a place, to compare a stipend" checked={showPerDiem} onChange={setShowPerDiem} />
        {showPerDiem ? (
          <div style={{ marginTop: 12 }}>
            <div className="form-grid">
              <Field label="State">
                <Select value={form.stateSlug} onChange={(e) => set('stateSlug', e.target.value)} aria-label="State">
                  <option value="">Choose a state…</option>
                  {jobStates.map((s) => (
                    <option key={s.id} value={s.slug}>
                      {s.name}
                    </option>
                  ))}
                </Select>
              </Field>
              <Field label="City (optional)" hint="Some cities have their own rate.">
                <TextInput value={form.city} onChange={(e) => set('city', e.target.value)} />
              </Field>
            </div>
            <div style={{ marginTop: 10 }} data-testid="pay-per-diem">
              {!form.stateSlug ? (
                <p className="small muted">Choose a state to look up its federal rate.</p>
              ) : noFederalRate ? (
                <p className="small" data-testid="pay-per-diem-none">
                  The federal rates we load cover the contiguous states only. There is no reference for {state?.name}.
                </p>
              ) : perDiem.loading ? (
                <SkeletonLines count={2} />
              ) : perDiem.notAvailable ? (
                <p className="small" data-testid="pay-per-diem-none">
                  No federal rate is loaded for that place.
                </p>
              ) : perDiem.error ? (
                <Notice tone="error">{perDiem.error}</Notice>
              ) : perDiem.data ? (
                <>
                  <ul className="side-list">
                    <li>
                      <span className="k">Lodging, per week</span>
                      <span className="v num">{formatDollars(perDiem.data.lodgingWeekly)}</span>
                    </li>
                    <li>
                      <span className="k">Meals, per week</span>
                      <span className="v num">{formatDollars(perDiem.data.mealsWeekly)}</span>
                    </li>
                  </ul>
                  <p className="tiny faint" style={{ marginTop: 8 }}>
                    GSA FY{perDiem.data.fiscalYear} rate for {perDiem.data.place}
                    {perDiem.data.isStandardRate ? ' (the standard rate)' : ''}, as of {formatAsOf(perDiem.data.asOfDate)}. A
                    reference only: it is not added to the pay above and is not a promise of what a package should
                    include.
                  </p>
                </>
              ) : null}
            </div>
          </div>
        ) : null}
      </div>
    </div>
  )
}

/* ------------------------------------------------------------ facility pieces */

/** Where a proposed pay rate falls, with the market it was compared with. */
export function RateCheckResult({ state }: { state: AsyncState<RateCheck> }) {
  if (state.loading) return <SkeletonLines count={2} />
  if (state.error) return <Notice tone="error">{state.error}</Notice>
  const check = state.data
  if (!check) return null
  const b = check.benchmark
  const range = formatTypicalRange(b)
  return (
    <div data-testid="rate-check-result">
      <div className="row" style={{ gap: 8, alignItems: 'center' }}>
        <Chip tone={bandTone(check.band)}>{bandLabel(check.band)}</Chip>
        {range ? <span className="small num">Typical: {range}</span> : null}
      </div>
      {b.hasData ? (
        <p className="tiny faint" style={{ marginTop: 6 }}>
          Compared with {formatNumber(b.postingCount)} open{' '}
          {b.specialtyName && b.level !== 'DisciplineInState' ? `${b.specialtyName.toLowerCase()} ` : ''}postings
          {b.stateName ? ` in ${b.stateName}` : ' nationwide'}, on {payUnitNoun(b.compUnit)} pay. This compares{' '}
          <em>pay</em> to advertised pay, not a bill rate. Your rate of {formatPay(check.comparedRate, b.compUnit)} was
          compared.
        </p>
      ) : (
        <p className="tiny faint" style={{ marginTop: 6 }}>
          Fewer than {b.minimumPostings} comparable postings, so there is no range to compare against.
        </p>
      )}
    </div>
  )
}

/**
 * The facility job editor's live check: as the rate is typed, where does it fall for this
 * specialty, state and unit. Waits until the specialty, state and a positive rate are all
 * present, and until typing pauses; says nothing before then rather than showing a stale answer.
 */
export function JobRateCheck({
  token,
  specialtySlug,
  stateSlug,
  disciplineSlug,
  compUnit,
  rate,
  rateMax,
}: {
  token: string | null | undefined
  specialtySlug?: string
  stateSlug?: string
  disciplineSlug?: string
  compUnit: CompUnit
  rate: number
  rateMax: number | null
}) {
  const wanted = useMemo<RateCheckQuery | null>(
    () =>
      specialtySlug && stateSlug && rate > 0
        ? {
            specialtySlug,
            stateSlug,
            disciplineSlug: disciplineSlug ?? null,
            compUnit,
            proposedRate: rate,
            proposedRateMax: rateMax && rateMax > rate ? rateMax : null,
          }
        : null,
    [specialtySlug, stateSlug, disciplineSlug, compUnit, rate, rateMax],
  )
  const query = useDebounced(wanted, 500)
  const check = useRateCheck(token, query)

  if (!wanted) {
    return (
      <p className="tiny faint" data-testid="rate-check-waiting">
        Choose a specialty and state and enter a rate to see where it falls against comparable open postings.
      </p>
    )
  }
  return <RateCheckResult state={check} />
}

/** Open postings priced below the typical range, beside how many people applied. */
export function UnderpricedList({
  state,
  jobHref,
}: {
  state: AsyncState<UnderpricedJob[]>
  jobHref: (job: UnderpricedJob) => string
}) {
  const jobs = state.data
  return (
    <section className="card card-pad" data-testid="underpriced-jobs">
      <h2 style={{ fontSize: 14, marginBottom: 6 }}>Postings priced below typical</h2>
      <p className="tiny faint" style={{ marginBottom: 10 }}>
        Your open jobs whose pay is under the 25th percentile of comparable advertised pay on this board, next to
        their application counts. Pay compared with pay: not a bill-rate check.
      </p>
      {state.loading ? (
        <SkeletonLines count={3} />
      ) : state.error ? (
        <Notice tone="error">{state.error}</Notice>
      ) : !jobs || jobs.length === 0 ? (
        <p className="small muted" data-testid="underpriced-empty">
          None of your open postings is priced below the typical range, or there are too few comparable postings to say.
        </p>
      ) : (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Job</th>
                <th>Posted</th>
                <th>Typical low–median</th>
                <th>Applications</th>
              </tr>
            </thead>
            <tbody>
              {jobs.map((j) => (
                <tr key={j.jobId}>
                  <td>
                    <Link to={jobHref(j)}>{j.title}</Link>
                  </td>
                  <td className="num">{formatPay(j.postedRate, j.compUnit)}</td>
                  <td className="num">
                    {formatPay(j.typicalLow, j.compUnit)} – {formatPay(j.typicalMedian, j.compUnit)}
                  </td>
                  <td className="num">{formatNumber(j.applicationCount)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}
