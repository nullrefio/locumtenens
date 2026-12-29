import { useEffect, useMemo, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { IndexLines, StateScatter } from '../components/MarketCharts'
import { MarketSources } from '../components/MarketSources'
import type { LineSeries } from '../components/MarketCharts'
import { MarketDemoNote, SourceNote } from '../components/SourceNote'
import { MapLegend, StateTileMap, StateValueTable } from '../components/StateTileMap'
import { Checkbox, Field, Notice, Select, SkeletonLines } from '../components/ui'
import {
  binOf,
  binsFor,
  DEFAULT_MAP_PROFESSION,
  DEFAULT_PROJECTION_YEAR,
  DEFAULT_SCATTER_PROFESSION,
  formatMetricValue,
  formatPercent,
  formatWage,
  metricHeading,
  nationalLine,
  NOT_PUBLISHED,
  parseYear,
  PROJECTION_YEARS,
} from '../lib/market'
import type { ScatterDot } from '../lib/market'
import { useMarketProfessions, usePostingsIndex, useShortagePay, useStateMetric } from '../lib/queries'
import { useLookups } from '../lib/lookups'
import { applyMeta, marketMeta, marketPath, marketStatePath } from '../lib/seo'
import type { MarketMetric, MarketProfession, StateMetric } from '../lib/types'

/**
 * Market data — real public figures about the clinical workforce, state by state.
 *
 *   /market?profession=anesthesiology&year=2038
 *
 * Phase 1 of the market-data work: four state maps (V1), the Indeed Hiring Lab postings trend (V7) and the
 * shortage-against-pay scatter (V9). Everything here is public data and carries its source, publisher, as-of
 * date and licence; the one exception is the dot size on the scatter, which counts the board's own seeded
 * postings and is always labelled "demo postings". A figure that is not published is a dash, never a zero.
 * The view (profession, year) is in the query string, so a view is a link.
 */

const MAX_SECTORS = 5
const DEFAULT_SECTORS = ['Physicians & Surgeons', 'Nursing', 'Therapy']
const SERIES_COLORS = ['var(--chart-1)', 'var(--chart-2)', 'var(--chart-3)', 'var(--chart-4)', 'var(--chart-5)']

export function MarketPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const professions = useMarketProfessions()

  const year = parseYear(searchParams.get('year'))
  // Two independent profession choices, each in the URL: `profession` drives the shortage map, `scatter` the
  // shortage-and-pay chart (whose default has wages published in most states; BLS top-codes the physicians').
  const pick = (param: string | null, fallback: string) => {
    const list = professions.data ?? []
    return list.find((p) => p.key === param)?.key ?? list.find((p) => p.key === fallback)?.key ?? list[0]?.key
  }
  const profession = pick(searchParams.get('profession'), DEFAULT_MAP_PROFESSION)
  const scatterProfession = pick(searchParams.get('scatter'), DEFAULT_SCATTER_PROFESSION)

  useEffect(() => {
    applyMeta(marketMeta())
  }, [])

  function change(next: { profession?: string; year?: number; scatter?: string }) {
    const target = marketPath({
      profession: next.profession ?? profession,
      year: next.year ?? year,
      scatter: next.scatter ?? scatterProfession,
    })
    setSearchParams(new URL(target, 'http://x').searchParams)
  }

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'Market data' }]} />
          <h1>Healthcare workforce market data</h1>
          <p className="lede">
            Where clinicians are projected to be short, what hospitals and nursing homes spend on agency and contract
            labor, what staff earn and what a dollar buys, state by state. The figures are published by federal
            agencies and Indeed Hiring Lab; each panel names its source, date and licence. The job listings on this
            site are demo data, and the places they are counted are labelled as such.
          </p>
        </div>
      </div>

      <section className="section">
        <div className="container stack" style={{ gap: 20 }}>
          <div className="card card-pad">
            <div className="mk-controls">
              <Field label="Profession for the shortage map" hint="The shortage-and-pay chart below has its own choice.">
                <Select
                  value={profession ?? ''}
                  onChange={(e) => change({ profession: e.target.value })}
                  aria-label="Profession"
                  disabled={!professions.data}
                >
                  {groupOptions(professions.data ?? [])}
                </Select>
              </Field>
              <Field label="Projection year" hint="HRSA projects every year to 2038.">
                <Select value={String(year)} onChange={(e) => change({ year: Number(e.target.value) })} aria-label="Projection year">
                  {PROJECTION_YEARS.map((y) => (
                    <option key={y} value={y}>
                      {y}
                    </option>
                  ))}
                </Select>
              </Field>
            </div>
            {professions.error ? <Notice tone="error">{professions.error}</Notice> : null}
          </div>

          <div className="mk-grid-2">
            <MetricPanel
              id="adequacy"
              metric="ProjectedAdequacy"
              profession={profession}
              year={year}
              waiting={!profession}
            />
            <MetricPanel id="price-parity" metric="PriceParity" />
            <MetricPanel id="nursing-home-agency" metric="NursingHomeAgencyShare" />
            <MetricPanel id="hospital-contract-labor" metric="HospitalContractLaborShare" />
          </div>

          <PostingsTrend />

          <ShortagePayPanel
            profession={scatterProfession}
            year={year}
            professions={professions.data ?? []}
            onProfession={(key) => change({ scatter: key })}
          />

          <MarketLimits />

          <MarketSources />
        </div>
      </section>
    </main>
  )
}

function groupOptions(list: MarketProfession[]) {
  const groups = new Map<string, MarketProfession[]>()
  for (const p of list) groups.set(p.group, [...(groups.get(p.group) ?? []), p])
  return Array.from(groups.entries()).map(([group, items]) => (
    <optgroup key={group} label={group}>
      {items.map((p) => (
        <option key={p.key} value={p.key}>
          {p.label}
        </option>
      ))}
    </optgroup>
  ))
}

/* ------------------------------------------------------------------ V1: one state map */

function MetricPanel({
  id,
  metric,
  profession,
  year,
  waiting,
}: {
  id: string
  metric: MarketMetric
  profession?: string
  year?: number
  waiting?: boolean
}) {
  const query = waiting ? null : { metric, profession, year }
  const state = useStateMetric(query)

  return (
    <section className="card card-pad" aria-labelledby={`${id}-title`} data-testid={`market-${id}`}>
      {state.error ? (
        <Notice tone="error">{state.error}</Notice>
      ) : !state.data ? (
        <div aria-busy="true">
          <SkeletonLines count={6} />
        </div>
      ) : (
        <MetricMap id={id} data={state.data} />
      )}
    </section>
  )
}

function MetricMap({ id, data }: { id: string; data: StateMetric }) {
  const { kind, bins } = binsFor(data.metric)
  const { states } = useLookups()
  const slugOf = new Map(states.map((s) => [s.abbr, s.slug]))
  const cells = data.states.map((s) => {
    const text = formatMetricValue(data, s.value)
    return {
      abbr: s.stateAbbr,
      name: s.stateName,
      bin: binOf(bins, s.value),
      text,
      reading: s.value == null ? `${s.stateName}: not published` : `${s.stateName}: ${text}`,
      href: slugOf.has(s.stateAbbr) ? marketStatePath({ slug: slugOf.get(s.stateAbbr) as string }) : undefined,
    }
  })
  const hasMissing = cells.some((c) => c.bin == null)
  const rows = data.states.map((s) => ({
    key: s.stateAbbr,
    name: s.stateName,
    text: formatMetricValue(data, s.value),
    note: s.value == null ? (s.note ?? 'Not published') : s.note,
  }))

  return (
    <>
      <div className="mk-panel-head">
        <h2 id={`${id}-title`}>{metricHeading(data)}</h2>
        <span className="tiny faint">{data.period}</span>
      </div>
      <StateTileMap cells={cells} kind={kind} label={metricHeading(data)} />
      <MapLegend bins={bins} kind={kind} hasMissing={hasMissing} />
      <p className="small muted mk-national">{nationalLine(data)}</p>
      <p className="tiny faint mk-national">Select a state for its county shortage map.</p>
      <StateValueTable rows={rows} valueLabel={data.title} caption={`${metricHeading(data)}, by state`} />
      <p className="tiny faint" style={{ margin: 'var(--sp-3) 0 0' }}>
        {data.caveat}
      </p>
      <SourceNote sources={data.sources} />
    </>
  )
}

/* ------------------------------------------------------------------ V7: postings trend */

function PostingsTrend() {
  const index = usePostingsIndex()
  const [selected, setSelected] = useState<string[]>(DEFAULT_SECTORS)

  const sectors = index.data?.series.map((s) => s.sector) ?? []
  const chosen = selected.filter((s) => sectors.includes(s))
  const series: LineSeries[] = (index.data?.series ?? [])
    .filter((s) => chosen.includes(s.sector))
    .map((s, i) => ({ key: s.sector, label: s.sector, color: SERIES_COLORS[i % SERIES_COLORS.length], points: s.points }))

  function toggle(sector: string, on: boolean) {
    setSelected((cur) => (on ? [...cur, sector].slice(-MAX_SECTORS) : cur.filter((s) => s !== sector)))
  }

  return (
    <section className="card card-pad" aria-labelledby="postings-title" data-testid="market-postings-trend">
      <div className="mk-panel-head">
        <h2 id="postings-title">Healthcare job postings across the country, since 2020</h2>
        <span className="tiny faint">Weekly, seasonally adjusted</span>
      </div>
      {index.error ? (
        <Notice tone="error">{index.error}</Notice>
      ) : !index.data ? (
        <div aria-busy="true">
          <SkeletonLines count={6} />
        </div>
      ) : (
        <>
          <p className="small muted" style={{ marginTop: 0 }}>
            Postings on Indeed in each healthcare sector, indexed so the first week of February 2020 is 100.
            A line above the dashed 100 line means more postings than before the pandemic. This is Indeed&rsquo;s national
            count, not this board&rsquo;s.
          </p>
          <fieldset className="mk-sector-picker" style={{ border: 0, padding: 0, margin: '0 0 var(--sp-3)' }}>
            <legend className="tiny faint">Sectors shown (up to {MAX_SECTORS})</legend>
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: '4px 16px' }}>
              {sectors.map((sector) => (
                <Checkbox key={sector} label={sector} checked={chosen.includes(sector)} onChange={(on) => toggle(sector, on)} />
              ))}
            </div>
          </fieldset>
          <IndexLines series={series} />
          <p className="tiny faint" style={{ margin: 'var(--sp-3) 0 0' }}>
            {index.data.caveat}
          </p>
          <SourceNote sources={index.data.sources} />
        </>
      )}
    </section>
  )
}

/* ------------------------------------------------------------------ V9: shortage and pay */

function ShortagePayPanel({
  profession,
  year,
  professions,
  onProfession,
}: {
  profession?: string
  year: number
  professions: MarketProfession[]
  onProfession: (key: string) => void
}) {
  const data = useShortagePay(profession ? { profession, year } : null)

  const { dots, missing, rows } = useMemo(() => {
    const dots: ScatterDot[] = []
    const missing: { abbr: string; name: string }[] = []
    const rows = (data.data?.states ?? []).map((s) => {
      if (s.adequacy != null && s.medianAnnualWage != null) {
        dots.push({ abbr: s.stateAbbr, name: s.stateName, adequacy: s.adequacy, wage: s.medianAnnualWage, postings: s.demoPostings })
      } else {
        missing.push({ abbr: s.stateAbbr, name: s.stateName })
      }
      return s
    })
    return { dots, missing, rows }
  }, [data.data])

  return (
    <section className="card card-pad" aria-labelledby="shortage-pay-title" data-testid="market-shortage-pay">
      <div className="mk-panel-head">
        <h2 id="shortage-pay-title">
          {data.data ? `${data.data.professionLabel}: shortage and pay` : 'Shortage and pay'}
        </h2>
        {data.data ? <span className="tiny faint">Projection {data.data.year}, wages {data.data.wageYear}</span> : null}
      </div>
      <Field label="Profession for this chart">
        <Select value={profession ?? ''} onChange={(e) => onProfession(e.target.value)} aria-label="Profession for the shortage and pay chart" disabled={professions.length === 0}>
          {groupOptions(professions)}
        </Select>
      </Field>
      {data.error ? (
        <Notice tone="error">{data.error}</Notice>
      ) : !data.data ? (
        <div aria-busy="true">
          <SkeletonLines count={6} />
        </div>
      ) : (
        <>
          <p className="small muted" style={{ marginTop: 'var(--sp-3)' }}>
            Each dot is a state. Further left, supply covers less of the projected demand; higher up, the median
            annual wage ({data.data.wageOccupation}) is higher. Dot area counts the postings for this profession on
            this board&rsquo;s demo listings (demo postings).
          </p>
          <MarketDemoNote />
          <StateScatter dots={dots} missing={missing} />
          <details className="chart-table">
            <summary className="tiny faint">See the numbers</summary>
            <div className="table-wrap mk-table-scroll">
              <table className="table mk-table">
                <caption className="sr-only">Projected adequacy, median wage and demo postings, by state</caption>
                <thead>
                  <tr>
                    <th scope="col">State</th>
                    <th scope="col" className="num">Projected supply vs demand</th>
                    <th scope="col" className="num">Median annual wage</th>
                    <th scope="col" className="num">Demo postings</th>
                    <th scope="col">Note</th>
                  </tr>
                </thead>
                <tbody>
                  {rows.map((s) => (
                    <tr key={s.stateAbbr}>
                      <th scope="row">{s.stateName}</th>
                      <td className="num">{s.adequacy == null ? NOT_PUBLISHED : formatPercent(s.adequacy)}</td>
                      <td className="num">{s.medianAnnualWage == null ? NOT_PUBLISHED : formatWage(s.medianAnnualWage)}</td>
                      <td className="num">{s.demoPostings}</td>
                      <td className="tiny faint">{s.wageNote ?? ''}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </details>
          <p className="tiny faint" style={{ margin: 'var(--sp-3) 0 0' }}>
            {data.data.caveat}
          </p>
          <SourceNote sources={data.data.sources}>
            Dot sizes are demo postings from this site, not a public source.
          </SourceNote>
        </>
      )}
    </section>
  )
}

/* ------------------------------------------------------------------ limits */

function MarketLimits() {
  return (
    <section className="card card-pad" aria-labelledby="market-limits-title" data-testid="market-limits">
      <h2 id="market-limits-title" style={{ fontSize: 14, marginBottom: 8 }}>
        What these numbers are, and are not
      </h2>
      <ul className="small muted mk-limits">
        <li>
          <strong>Public data, state level.</strong> Every map and chart except the dot sizes comes from a published
          federal or Indeed Hiring Lab dataset, summarised by state. Nothing here names a hospital or a nursing home.
        </li>
        <li>
          <strong>Projections are projections.</strong> HRSA&rsquo;s adequacy is supply divided by demand under its
          model&rsquo;s assumptions, not a count of vacancies. Below 100% means projected supply falls short.
        </li>
        <li>
          <strong>A dash is not zero.</strong> Where a source does not publish a value, or withholds it, the figure is
          shown as {NOT_PUBLISHED} and the table says why. Top-coded wages are marked as such.
        </li>
        <li>
          <strong>Demo postings.</strong> The posting counts that size the dots come from this site&rsquo;s seeded sample
          listings. They show where the demo board has jobs, not where real jobs are.
        </li>
        <li>
          <strong>Default year.</strong> The shortage map opens on {DEFAULT_PROJECTION_YEAR}, HRSA&rsquo;s furthest
          projection; pick an earlier year for the near term.
        </li>
      </ul>
    </section>
  )
}
