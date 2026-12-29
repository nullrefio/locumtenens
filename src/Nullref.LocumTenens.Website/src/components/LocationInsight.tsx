import { Chip, Notice, SkeletonLines } from './ui'
import { SourceNote } from './SourceNote'
import { formatNumber } from '../lib/format'
import { coverageLabel, formatPercent, NOT_PUBLISHED, ruralLabel, SHORTAGE_DISCIPLINES, SHORTAGE_HELP, shortageBadgeText } from '../lib/market'
import { useLocationInsight } from '../lib/queries'
import type { JobListItem, LocationShortage } from '../lib/types'

/**
 * Whether a posting sits in a county HRSA lists as a primary care shortage area. Wording is a statement about
 * the county, not about the clinician: it never says the job qualifies for anything. The score comes with it
 * because a bare badge says nothing about how severe the designation is.
 */
export function ShortageBadge({
  job,
}: {
  job: Pick<JobListItem, 'inPrimaryCareShortageArea' | 'primaryCareShortageScore' | 'primaryCareShortageCoverage' | 'countyName'>
}) {
  if (!job.inPrimaryCareShortageArea) return null
  const where = job.countyName ? ` (${job.countyName})` : ''
  return (
    <Chip
      tone="green"
      icon="mapPin"
      title={`HRSA lists this posting's county${where} as a primary care shortage area. Confirm a site's status with HRSA.`}
    >
      {shortageBadgeText(job.primaryCareShortageScore, job.primaryCareShortageCoverage)}
    </Chip>
  )
}

/** The three facts clinicians mix up about shortage areas, kept short and apart. */
export function ShortageHelp() {
  return (
    <details className="shortage-help small muted">
      <summary>What a shortage area does and does not mean</summary>
      <ul>
        {SHORTAGE_HELP.map((line) => (
          <li key={line}>{line}</li>
        ))}
      </ul>
    </details>
  )
}

/** Two lines per discipline: the geographic designation (which is what a shortage area is) and, apart, any population-group or facility one. */
function shortageLines(rows: LocationShortage[], key: string): string[] {
  const row = rows.find((r) => r.discipline === key)
  if (!row) return ['No live designation']
  const lines: string[] = []
  if (row.hasGeographic) {
    const score = row.geographicScore == null ? 'score not published' : `HRSA score ${row.geographicScore}`
    lines.push(`Geographic: ${score} (${coverageLabel(row.coverage).toLowerCase()})`)
  } else {
    lines.push('No geographic designation')
  }
  if (row.otherScore != null) lines.push(`Population-group or facility designation (score ${row.otherScore})`)
  return lines
}

/**
 * V8 — "about this location" on a job page: the county's shortage designations, what housing costs against
 * what households earn there, how far prices in the state sit from the national average and where the
 * profession's supply is projected to land. Every figure is public data with its source; the posting itself is demo data.
 */
export function LocationInsightCard({ referenceId }: { referenceId: string }) {
  const insight = useLocationInsight(referenceId)
  const data = insight.data

  // No card at all when the lookup fails: this is context, not the job, and an error box on a posting is noise.
  if (insight.error) return null

  return (
    <section className="detail-section loc-insight" data-testid="location-insight">
      <h2>About this location</h2>
      {!data ? (
        <div aria-busy="true">
          <SkeletonLines count={4} />
        </div>
      ) : data.countyFips == null ? (
        <Notice tone="info">The county of this posting is not recorded, so there are no county figures to show.</Notice>
      ) : (
        <>
          <p className="small muted" style={{ marginTop: 0 }}>
            {data.countyName ? `${data.countyName}, ${data.stateName}` : data.stateName}
            {data.countyPopulation == null ? '' : ` · population ${formatNumber(data.countyPopulation)}`}
            {data.ruralStatus ? ` · ${ruralLabel(data.ruralStatus)}` : ''}
          </p>

          <dl>
            {SHORTAGE_DISCIPLINES.map((d) => (
              <div key={d.key}>
                <dt>{d.label} shortage area</dt>
                <dd>
                  {shortageLines(data.shortages, d.key).map((line) => (
                    <span key={line} className="loc-line">
                      {line}
                    </span>
                  ))}
                </dd>
              </div>
            ))}
            <div>
              <dt>Median gross rent</dt>
              <dd>{data.medianGrossRent == null ? NOT_PUBLISHED : `$${formatNumber(data.medianGrossRent)} a month`}</dd>
            </div>
            <div>
              <dt>Median household income</dt>
              <dd>{data.medianHouseholdIncome == null ? NOT_PUBLISHED : `$${formatNumber(data.medianHouseholdIncome)} a year`}</dd>
            </div>
            <div>
              <dt>{data.stateName} prices, US average = 100</dt>
              <dd>{data.statePriceParity == null ? NOT_PUBLISHED : data.statePriceParity.toFixed(1)}</dd>
            </div>
            {data.professionLabel ? (
              <div>
                <dt>
                  {data.professionLabel} supply vs demand in {data.stateName}, {data.outlookYear}
                </dt>
                <dd>{data.stateOutlook == null ? NOT_PUBLISHED : formatPercent(data.stateOutlook)}</dd>
              </div>
            ) : null}
          </dl>

          <ShortageHelp />
          <SourceNote sources={data.sources}>This posting is demo data; the county figures are public.</SourceNote>
        </>
      )}
    </section>
  )
}
