import { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { BarList, ChartFrame, FunnelBars, RateMeter, ShareBar, TrendChart } from '../../components/Charts'
import { Field, Notice, Select, SkeletonLines, Stat, TextInput } from '../../components/ui'
import { jobStatusLabel } from '../../components/StatusPills'
import { useToken } from '../../auth/auth'
import { useLookups } from '../../lib/lookups'
import { fetchHiringAnalytics } from '../../lib/api'
import { UnderpricedList } from '../../components/PayParts'
import { YourMarketPanel } from '../../components/YourMarketPanel'
import { useUnderpricedJobs } from '../../lib/queries'
import type { AnalyticsQuery } from '../../lib/api'
import { formatDate, formatNumber } from '../../lib/format'
import type { HiringAnalytics } from '../../lib/types'

/**
 * The facility's hiring report.
 *
 * One request, one window, one filter row. Every panel below reads the same
 * response, so nothing on the page can disagree with anything else on it — and
 * the filters sit above all of them rather than inside each card, because a
 * per-chart filter is how a dashboard ends up showing two different quarters side
 * by side with nothing saying so.
 *
 * The window lives in the query string, so a report is a link somebody can send.
 *
 * What the numbers mean is stated beside them wherever it is not obvious. "Median
 * time to fill: 34" is not a fact anyone can act on until they know it is days,
 * measured from the posting going live, and over the postings that actually
 * filled.
 */

/** `YYYY-MM-DD`, which is what the API's `LocalDate` binder reads and what a date input emits. */
function isoDay(date: Date): string {
  return date.toISOString().slice(0, 10)
}

function defaultFrom(): string {
  const date = new Date()
  date.setDate(date.getDate() - 90)
  return isoDay(date)
}

/** "Mar 3" — the week's start, short enough to sit under a chart. */
function weekLabel(iso: string): string {
  return formatDate(iso, iso)
    .replace(/,? \d{4}$/, '')
}

function rounded(value: number | null | undefined, suffix: string): string {
  if (value == null) return '—'
  return `${Math.round(value * 10) / 10} ${suffix}`
}

export function FacilityAnalyticsPage() {
  const token = useToken()
  const { specialties, disciplines, states } = useLookups()
  const underpriced = useUnderpricedJobs(token)
  const [searchParams, setSearchParams] = useSearchParams()

  const [data, setData] = useState<HiringAnalytics | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  const from = searchParams.get('from') ?? defaultFrom()
  const to = searchParams.get('to') ?? isoDay(new Date())
  const specialtyId = searchParams.get('specialty') ?? ''
  const disciplineId = searchParams.get('discipline') ?? ''
  const stateId = searchParams.get('state') ?? ''
  const topCount = Number(searchParams.get('top') ?? '5')

  const query = useMemo<AnalyticsQuery>(
    () => ({
      from,
      to,
      specialtyFilter: specialtyId ? [specialtyId] : undefined,
      disciplineFilter: disciplineId ? [disciplineId] : undefined,
      stateFilter: stateId ? [stateId] : undefined,
      topCount,
    }),
    [from, to, specialtyId, disciplineId, stateId, topCount],
  )

  const load = useCallback(() => {
    if (!token) return
    setLoading(true)
    setError(null)
    fetchHiringAnalytics(token, query)
      .then((result) => {
        setData(result)
        setLoading(false)
      })
      .catch((err: Error) => {
        setError(err.message)
        setLoading(false)
      })
  }, [token, query])

  useEffect(load, [load])

  function update(next: Record<string, string>) {
    const sp = new URLSearchParams(searchParams)
    for (const [key, value] of Object.entries(next)) {
      if (!value) sp.delete(key)
      else sp.set(key, value)
    }
    setSearchParams(sp)
  }

  const jobStates = states.filter((x) => x.isJobLocation)
  const orderedSpecialties = useMemo(
    () => [...specialties].sort((a, b) => a.name.localeCompare(b.name)),
    [specialties],
  )

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Hiring analytics</h1>
          <p>
            {data
              ? `${data.facility} · ${formatDate(data.from, '')} to ${formatDate(data.to, '')}`
              : 'Your postings, applicants and hires over a window you choose.'}
          </p>
        </div>
      </div>

      {/* One filter row, above everything it scopes. */}
      <div className="card card-pad-sm analytics-filters">
        <Field label="From">
          <TextInput type="date" value={from} onChange={(e) => update({ from: e.target.value })} />
        </Field>
        <Field label="To">
          <TextInput type="date" value={to} onChange={(e) => update({ to: e.target.value })} />
        </Field>
        <Field label="Specialty">
          <Select value={specialtyId} onChange={(e) => update({ specialty: e.target.value })}>
            <option value="">All specialties</option>
            {orderedSpecialties.map((specialty) => (
              <option key={specialty.id} value={specialty.id}>
                {specialty.name}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Credential">
          <Select value={disciplineId} onChange={(e) => update({ discipline: e.target.value })}>
            <option value="">Any credential</option>
            {disciplines.map((discipline) => (
              <option key={discipline.id} value={discipline.id}>
                {discipline.longName}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="State">
          <Select value={stateId} onChange={(e) => update({ state: e.target.value })}>
            <option value="">Anywhere</option>
            {jobStates.map((state) => (
              <option key={state.id} value={state.id}>
                {state.name}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Show top">
          <Select value={String(topCount)} onChange={(e) => update({ top: e.target.value })}>
            {[5, 10, 25].map((count) => (
              <option key={count} value={count}>
                {count}
              </option>
            ))}
          </Select>
        </Field>
      </div>

      {error ? (
        <Notice tone="error">
          {error} —{' '}
          <button type="button" className="btn btn-ghost btn-sm" onClick={load}>
            Try again
          </button>
        </Notice>
      ) : null}

      {!data ? (
        <div className="card card-pad">
          <SkeletonLines count={6} />
        </div>
      ) : (
        // Held at reduced opacity while a new window loads rather than replaced by
        // a skeleton: the layout does not jump and the previous figures stay
        // readable until the new ones land.
        <div style={loading ? { opacity: 0.55, transition: 'opacity .15s' } : undefined}>
          <section className="card card-pad hero-panel">
            <span className="hero-figure num">{Math.round(data.fillRate * 100)}%</span>
            <p className="small muted">
              of the {formatNumber(data.jobsPosted)} {data.jobsPosted === 1 ? 'posting' : 'postings'} opened in this
              window have been filled — {formatNumber(data.jobsFilled)} of them.
            </p>
          </section>

          <div className="stat-row" style={{ marginTop: 16 }}>
            <Stat value={formatNumber(data.totalApplications)} label="Applications" tone="accent" />
            <Stat value={formatNumber(data.totalHires)} label="Hires" tone="good" />
            <Stat value={rounded(data.medianTimeToFillDays, 'd')} label="Median time to fill" />
            <Stat value={rounded(data.medianTimeToFirstResponseHours, 'h')} label="Median first response" tone="warn" />
            <Stat value={formatNumber(data.conversion.interviewsScheduled)} label="Interviews scheduled" />
          </div>

          <div className="dash-grid" style={{ marginTop: 16 }}>
            <div className="stack" style={{ gap: 16 }}>
              <section className="card card-pad">
                <ChartFrame
                  title="Applications a week"
                  note="Every application received, by the week it arrived."
                >
                  <TrendChart
                    points={data.perWeek.map((week) => ({ label: weekLabel(week.weekStart), value: week.applications }))}
                    valueLabel="Applications"
                  />
                </ChartFrame>
              </section>

              {/* A small multiple rather than a second line on the chart above:
                  hires are an order of magnitude smaller than applications, so on
                  one scale they lie flat along the axis — and a second y-axis
                  would invent a correlation nobody measured. */}
              <section className="card card-pad">
                <ChartFrame title="Hires a week" note="Same weeks, its own scale.">
                  <TrendChart
                    points={data.perWeek.map((week) => ({ label: weekLabel(week.weekStart), value: week.hires }))}
                    color="var(--chart-3)"
                    valueLabel="Hires"
                  />
                </ChartFrame>
              </section>

              <section className="card card-pad">
                <ChartFrame
                  title="Where applications stand"
                  note="Every application in the window, at the stage it has reached."
                >
                  <FunnelBars
                    data={data.funnel.map((stage) => ({
                      key: stage.status,
                      label: stage.status,
                      value: stage.count,
                      share: Number(stage.share),
                    }))}
                  />
                </ChartFrame>
              </section>

              <section className="card card-pad">
                <ChartFrame title="Busiest postings" note="Applications received, and hires made from them.">
                  <BarList
                    data={data.topJobs.map((job) => ({
                      key: job.jobId,
                      label: job.title.split('—')[0].trim(),
                      value: job.applications,
                      detail: job.hires > 0 ? `${job.hires} hired` : undefined,
                    }))}
                    emptyText="No postings took an application in this window."
                  />
                </ChartFrame>
                {data.topJobs.length > 0 ? (
                  <ul className="side-list" style={{ marginTop: 12 }}>
                    {data.topJobs.map((job) => (
                      <li key={job.jobId}>
                        <span className="k">
                          <Link to={`/facility/jobs/${job.jobId}`}>{job.referenceId}</Link>
                        </span>
                        <span className="v tiny faint">{jobStatusLabel(job.status)}</span>
                      </li>
                    ))}
                  </ul>
                ) : null}
              </section>
            </div>

            <div className="stack" style={{ gap: 16 }}>
              <section className="card card-pad">
                <ChartFrame title="Postings by status" note="Everything you have open, whatever state it is in.">
                  <BarList
                    data={data.jobsByStatus.map((row) => ({
                      key: row.status,
                      label: jobStatusLabel(row.status),
                      value: row.count,
                    }))}
                    emptyText="No postings in this window."
                  />
                </ChartFrame>
              </section>

              <section className="card card-pad">
                <ChartFrame title="How they found you" note="The route each application came in by.">
                  <ShareBar
                    data={data.sourceMix.map((row) => ({
                      key: row.source,
                      label: row.source === 'JobAlert' ? 'Job alert' : row.source,
                      value: row.count,
                      share: Number(row.share),
                    }))}
                  />
                </ChartFrame>
              </section>

              <section className="card card-pad">
                <ChartFrame title="Conversion" note="How far applications get, stage by stage.">
                  <div className="stack" style={{ gap: 14 }}>
                    <RateMeter
                      label="Application to interview"
                      rate={Number(data.conversion.applicationToInterviewRate)}
                      detail={`${formatNumber(data.conversion.applicationsInterviewed)} of ${formatNumber(data.totalApplications)} applications reached an interview`}
                    />
                    <RateMeter
                      label="Interview to offer"
                      rate={Number(data.conversion.interviewToOfferRate)}
                      color="var(--chart-2)"
                      detail={`${formatNumber(data.conversion.applicationsOffered)} offered · ${formatNumber(data.conversion.interviewsCompleted)} interviews completed`}
                    />
                    <RateMeter
                      label="Offer acceptance"
                      rate={Number(data.conversion.offerAcceptanceRate)}
                      color="var(--chart-3)"
                      detail={`${formatNumber(data.conversion.offersAccepted)} accepted · ${formatNumber(data.conversion.offersDeclined)} declined of ${formatNumber(data.conversion.offersExtended)} extended`}
                    />
                  </div>
                </ChartFrame>
              </section>

              <section className="card card-pad">
                <ChartFrame title="Top specialties" note="By applications received.">
                  <BarList
                    data={data.topSpecialties.map((row) => ({
                      key: row.id,
                      label: row.name,
                      value: row.applications,
                      detail: row.hires > 0 ? `${row.hires} hired` : undefined,
                    }))}
                    color="var(--chart-2)"
                  />
                </ChartFrame>
              </section>

              <section className="card card-pad">
                <ChartFrame title="Top states" note="By applications received.">
                  <BarList
                    data={data.topStates.map((row) => ({
                      key: row.id,
                      label: row.abbr ? `${row.name} (${row.abbr})` : row.name,
                      value: row.applications,
                      detail: row.hires > 0 ? `${row.hires} hired` : undefined,
                    }))}
                    color="var(--chart-3)"
                  />
                </ChartFrame>
              </section>

              <section className="card card-pad">
                <h2 style={{ fontSize: 14, marginBottom: 10 }}>Time to fill</h2>
                <ul className="side-list">
                  <li>
                    <span className="k">Median</span>
                    <span className="v num">{rounded(data.medianTimeToFillDays, 'days')}</span>
                  </li>
                  <li>
                    <span className="k">Mean</span>
                    <span className="v num">{rounded(data.meanTimeToFillDays, 'days')}</span>
                  </li>
                  <li>
                    <span className="k">Median first response</span>
                    <span className="v num">{rounded(data.medianTimeToFirstResponseHours, 'hours')}</span>
                  </li>
                  <li>
                    <span className="k">Mean first response</span>
                    <span className="v num">{rounded(data.meanTimeToFirstResponseHours, 'hours')}</span>
                  </li>
                </ul>
                <p className="tiny faint" style={{ marginTop: 10 }}>
                  Time to fill counts only the postings that filled, from the day they went live. First response is how
                  long an applicant waits before anybody at your facility touches their application — it is the number
                  clinicians feel.
                </p>
              </section>
            </div>
          </div>
        </div>
      )}

      {/* Not tied to the window above: it is the facility's open jobs as they are priced today. */}
      <div style={{ marginTop: 16 }}>
        <UnderpricedList state={underpriced} jobHref={(job) => `/facility/jobs/${job.jobId}`} />
      </div>

      <YourMarketPanel />
    </div>
  )
}
