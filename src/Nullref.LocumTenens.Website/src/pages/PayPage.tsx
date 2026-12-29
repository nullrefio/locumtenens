import { useEffect, useMemo } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { Icon } from '../components/Icons'
import { BenchmarkCard, PayCalculator, PayDemoNote, PayLimits, TrendBand } from '../components/PayParts'
import { Field, Notice, Select, SkeletonLines } from '../components/ui'
import { NotFoundPage } from './NotFoundPage'
import { useLookups } from '../lib/lookups'
import { formatPay } from '../lib/format'
import { PAY_UNITS, payUnitNoun } from '../lib/pay'
import { MarketBriefCard } from '../components/MarketBriefCard'
import { PayContextPanel } from '../components/PayContextBar'
import { ProjectionPanel } from '../components/ProjectionChart'
import { usePayBenchmark, usePayContext, usePayTrend, useStateBenchmarks } from '../lib/queries'
import type { RateBenchmarkQuery } from '../lib/api'
import {
  applyJsonLd,
  applyMeta,
  disciplinePath,
  disciplineStatePath,
  payCalculatorMeta,
  payCalculatorPath,
  payJsonLd,
  payMeta,
  payPath,
  payStatePath,
  payTopicPath,
  specialtyPath,
  specialtyStatePath,
} from '../lib/seo'
import type { CompUnit } from '../lib/types'

/**
 * Rate Benchmarks — what these roles pay, from the postings on this board.
 *
 *   /pay                          the picker, with the whole board's typical range
 *   /pay/{specialty|credential}   one specialty's or credential's range
 *   /pay/{specialty|credential}/{state}   the same in a state
 *   /pay/calculator               the weekly pay calculator
 *
 * The numbers come from the API's daily snapshots (`pay/benchmark`, `pay/trend`), not from a
 * sample of jobs fetched into the browser. Two rules carried over from the page this replaces:
 * pay is grouped by unit before anything is summarised (the unit is in the query string, so a
 * view is a link), and a banded posting counts at the midpoint of its band (done server side).
 * A market with too few postings says "not enough data"; on a failed request the page shows
 * the error, never a number.
 *
 * `segment` can be a specialty or a credential. Specialty wins if a slug is both, which the
 * taxonomy does not produce today.
 */

function isUnit(value: string | null): value is CompUnit {
  return !!value && (PAY_UNITS as readonly string[]).includes(value)
}

export function PayPage() {
  const { segment, stateSlug } = useParams()
  const navigate = useNavigate()
  const [searchParams, setSearchParams] = useSearchParams()
  const lookups = useLookups()

  const unitParam = searchParams.get('unit')
  const compUnit = isUnit(unitParam) ? unitParam : undefined

  const specialty = segment ? lookups.specialtyBySlug(segment) : undefined
  const discipline = segment && !specialty ? lookups.disciplineBySlug(segment) : undefined
  const state = stateSlug ? lookups.stateBySlug(stateSlug) : undefined
  const topic = specialty ?? discipline
  const topicName = specialty ? specialty.name : discipline ? discipline.longName : undefined

  const unresolved = (!!segment && !topic) || (!!stateSlug && !state)

  // Wait for the taxonomy before deciding a slug is unknown; ask the API only once it is known.
  const query = useMemo<RateBenchmarkQuery | null>(() => {
    if (lookups.loading || unresolved) return null
    return {
      specialtySlug: specialty?.slug,
      disciplineSlug: discipline?.slug,
      stateSlug: state?.slug,
      compUnit,
    }
  }, [lookups.loading, unresolved, specialty, discipline, state, compUnit])

  const benchmark = usePayBenchmark(query)
  // Staff wage beside the board's advertised pay, and which HRSA profession the projection chart is for.
  const payContext = usePayContext(topic && !unresolved ? { specialtySlug: specialty?.slug, disciplineSlug: discipline?.slug, stateSlug: state?.slug } : null)
  // The trend follows the unit the benchmark settled on, so the two never describe different units.
  const settledUnit = benchmark.data?.hasData ? benchmark.data.compUnit : undefined
  const trendQuery = useMemo<RateBenchmarkQuery | null>(
    () => (query && settledUnit ? { ...query, compUnit: settledUnit } : null),
    [query, settledUnit],
  )
  const trend = usePayTrend(trendQuery, 12)

  // Other states in the same region, same market and unit, for the comparison table.
  const nearbySlugs = useMemo(
    () =>
      state
        ? lookups.states
            .filter((s) => s.isJobLocation && s.regionId === state.regionId && s.id !== state.id)
            .slice(0, 6)
            .map((s) => s.slug)
        : [],
    [state, lookups.states],
  )
  const nearby = useStateBenchmarks(
    settledUnit && topic ? { specialtySlug: specialty?.slug, disciplineSlug: discipline?.slug, compUnit: settledUnit } : null,
    nearbySlugs,
  )

  useEffect(() => {
    applyMeta(payMeta(topicName ? { name: topicName } : undefined, state))
  }, [topicName, state])

  useEffect(() => {
    const data = benchmark.data
    applyJsonLd(topicName && data ? payJsonLd(data, topicName, state) : null)
    return () => applyJsonLd(null)
  }, [benchmark.data, topicName, state])

  const topicOptions = useMemo(
    () => ({
      specialties: [...lookups.specialties].sort((a, b) => a.name.localeCompare(b.name)),
      disciplines: [...lookups.disciplines].sort((a, b) => a.longName.localeCompare(b.longName)),
    }),
    [lookups.specialties, lookups.disciplines],
  )

  if (lookups.loading) {
    return (
      <main className="container" style={{ padding: '48px 24px' }}>
        <div className="sk sk-title" style={{ width: 240, height: 26 }} />
      </main>
    )
  }
  if (unresolved) return <NotFoundPage />

  /** The pickers move between canonical URLs; the unit rides along as `?unit=`. */
  function go(next: { topic?: string; state?: string }) {
    const topicValue = 'topic' in next ? next.topic : segment
    const stateValue = 'state' in next ? next.state : stateSlug
    const unit = searchParams.get('unit')
    const qs = unit ? `?unit=${unit}` : ''
    if (!topicValue) navigate(`${payPath()}${qs}`)
    else if (stateValue) navigate(`${payStatePath({ slug: topicValue }, { slug: stateValue })}${qs}`)
    else navigate(`${payTopicPath({ slug: topicValue })}${qs}`)
  }

  function setUnit(value: string) {
    const sp = new URLSearchParams(searchParams)
    if (value) sp.set('unit', value)
    else sp.delete('unit')
    setSearchParams(sp)
  }

  const where = state ? ` in ${state.name}` : ''
  const heading = topicName ? `${topicName} pay${where}` : 'What these roles pay'
  const jobsHref = specialty
    ? state
      ? specialtyStatePath(specialty, state)
      : specialtyPath(specialty)
    : discipline
      ? state
        ? disciplineStatePath(discipline, state)
        : disciplinePath(discipline)
      : '/jobs'

  const crumbs = [
    { label: 'Home', to: '/' },
    { label: 'Pay data', to: topic ? payPath() : undefined },
    ...(topic ? [{ label: topicName ?? '', to: state ? payTopicPath(topic) : undefined }] : []),
    ...(state ? [{ label: state.name }] : []),
  ]

  const unitInUse = benchmark.data?.compUnit
  const nearbyRows = (nearby.data ?? []).filter((r) => r.benchmark.hasData && r.benchmark.level === 'Requested')

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={crumbs} />
          <h1>{heading}</h1>
          <p className="lede">
            The typical range of <strong>advertised</strong> pay on this board&rsquo;s open postings, worked out daily
            from the postings themselves. Not a survey, not behind a form, and not pay received.
          </p>
        </div>
      </div>

      <section className="section">
        <div className="container stack" style={{ gap: 20 }}>
          <div className="card card-pad">
            <div className="form-grid">
              <Field label="Specialty or credential">
                <Select value={segment ?? ''} onChange={(e) => go({ topic: e.target.value })} aria-label="Specialty or credential">
                  <option value="">The whole board</option>
                  <optgroup label="Specialties">
                    {topicOptions.specialties.map((s) => (
                      <option key={s.id} value={s.slug}>
                        {s.name}
                      </option>
                    ))}
                  </optgroup>
                  <optgroup label="Credentials">
                    {topicOptions.disciplines.map((d) => (
                      <option key={d.id} value={d.slug}>
                        {d.longName}
                      </option>
                    ))}
                  </optgroup>
                </Select>
              </Field>
              <Field label="State (optional)">
                <Select
                  value={stateSlug ?? ''}
                  onChange={(e) => go({ state: e.target.value })}
                  disabled={!segment}
                  aria-label="State"
                >
                  <option value="">Nationwide</option>
                  {lookups.states
                    .filter((s) => s.isJobLocation)
                    .map((s) => (
                      <option key={s.id} value={s.slug}>
                        {s.name}
                      </option>
                    ))}
                </Select>
              </Field>
              <Field label="Pay quoted per" hint="The typical-range card never converts between units. The staff-wage comparison below converts to hourly by the printed rule.">
                <Select value={compUnit ?? ''} onChange={(e) => setUnit(e.target.value)} aria-label="Pay unit">
                  <option value="">Most common for this market</option>
                  {PAY_UNITS.map((u) => (
                    <option key={u} value={u}>
                      {u === 'Year' ? 'Year (annual salary)' : u}
                    </option>
                  ))}
                </Select>
              </Field>
            </div>
          </div>

          <div className="grid grid-2" style={{ alignItems: 'start' }}>
            <BenchmarkCard
              state={benchmark}
              requested={{ specialty: specialty?.name, discipline: discipline?.longName, state: state?.name }}
              title={topicName ? `Typical advertised pay — ${topicName}${where}` : 'Typical advertised pay — all postings'}
            />
            <div className="card card-pad">
              <div className="section-head" style={{ marginBottom: 8 }}>
                <h2 style={{ fontSize: 14 }}>
                  How the median has moved{unitInUse ? ` (${payUnitNoun(unitInUse)} pay)` : ''}
                </h2>
              </div>
              {benchmark.loading ? (
                <SkeletonLines count={3} />
              ) : benchmark.data && !benchmark.data.hasData ? (
                <p className="small muted">No trend without enough postings to measure.</p>
              ) : (
                <TrendBand state={trend} />
              )}
            </div>
          </div>

          {benchmark.data?.hasData ? (
            <div className="row" style={{ gap: 8 }}>
              <Link to={jobsHref} className="btn btn-outline btn-sm">
                See the matching jobs <Icon name="arrowRight" size={14} />
              </Link>
              <Link to={payCalculatorPath()} className="btn btn-outline btn-sm">
                Work out a weekly package
              </Link>
            </div>
          ) : null}

          {topic && payContext.error ? <Notice tone="error">{payContext.error}</Notice> : null}
          {topic && payContext.data ? <PayContextPanel ctx={payContext.data} showFactor={!!state} /> : null}
          {topic && payContext.data?.professionKey ? (
            <ProjectionPanel profession={payContext.data.professionKey} stateSlug={state?.slug} stateName={state?.name} />
          ) : null}

          {specialty ? <MarketBriefCard specialtySlug={specialty.slug} state={state?.abbr} /> : null}

          {state && topic ? (
            <section className="card card-pad" data-testid="pay-nearby">
              <h2 style={{ fontSize: 14, marginBottom: 8 }}>
                {topicName} in other {state.region} states
              </h2>
              {nearby.loading ? (
                <SkeletonLines count={3} />
              ) : nearby.error ? (
                <Notice tone="error">{nearby.error}</Notice>
              ) : nearbyRows.length === 0 ? (
                <p className="small muted">
                  No neighbouring state has enough postings for a figure of its own, so none is shown.
                </p>
              ) : (
                <div className="table-wrap">
                  <table className="table">
                    <thead>
                      <tr>
                        <th>State</th>
                        <th>Typical range</th>
                        <th>Median</th>
                        <th>Postings</th>
                      </tr>
                    </thead>
                    <tbody>
                      {nearbyRows.map(({ stateSlug: slug, benchmark: b }) => (
                        <tr key={slug}>
                          <td>
                            <Link to={payStatePath(topic, { slug })}>{b.stateName ?? slug}</Link>
                          </td>
                          <td className="num">{formatPay(b.p25 ?? 0, b.compUnit, b.p75)}</td>
                          <td className="num">{formatPay(b.median ?? 0, b.compUnit)}</td>
                          <td className="num">{b.postingCount}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
          ) : null}

          <PayLimits />
          <PayDemoNote withPublicData={!!topic} />
        </div>
      </section>
    </main>
  )
}

/** `/pay/calculator` — the weekly pay calculator on a page of its own. */
export function PayCalculatorPage() {
  useEffect(() => {
    applyMeta(payCalculatorMeta())
  }, [])

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb
            items={[{ label: 'Home', to: '/' }, { label: 'Pay data', to: payPath() }, { label: 'Pay calculator' }]}
          />
          <h1>Weekly pay calculator</h1>
          <p className="lede">
            See what a locum or travel package comes to per week and over the contract, and what it is worth as a
            plain hourly rate. Gross amounts only; nothing you enter is stored.
          </p>
        </div>
      </div>
      <section className="section">
        <div className="container container-narrow stack" style={{ gap: 20 }}>
          <PayCalculator heading="Your package" />
          <PayLimits />
        </div>
      </section>
    </main>
  )
}
