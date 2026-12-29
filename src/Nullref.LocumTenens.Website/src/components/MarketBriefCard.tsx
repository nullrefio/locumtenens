import { Notice, SkeletonLines } from './ui'
import { useMarketBrief } from '../lib/queries'
import { formatDateTime, formatNumber } from '../lib/format'

const percent = (value: number | null | undefined) =>
  value === null || value === undefined ? '—' : `${Math.round(value * 100)}%`

const perHundredThousand = (value: number | null | undefined) =>
  value === null || value === undefined ? '—' : value.toFixed(1)

/**
 * Clinician supply from the public NPI registry beside this site's own open postings. Reads only
 * the stored snapshot (the server refreshes it in the background), so it renders at once and a
 * specialty without a registry pairing says so instead of showing a guess.
 */
export function MarketBriefCard({
  specialtySlug,
  state,
}: {
  specialtySlug: string
  state?: string
}) {
  const brief = useMarketBrief({ specialtySlug, state })

  return (
    <section className="card card-pad" data-testid="market-brief">
      <h2 style={{ fontSize: 14, marginBottom: 8 }}>
        Clinician supply{brief.data?.specialtyName ? ` — ${brief.data.specialtyName}` : ''}
        {state ? ` in ${state}` : ''}
      </h2>
      {brief.loading ? (
        <SkeletonLines count={3} />
      ) : brief.error ? (
        <Notice tone="error">{brief.error}</Notice>
      ) : !brief.data ? null : !brief.data.available ? (
        <p className="small muted">
          {brief.data.note}
          {brief.data.openJobs > 0
            ? ` ${formatNumber(brief.data.openJobs)} open postings here.`
            : ''}
        </p>
      ) : (
        <>
          <ul className="side-list">
            <li>
              <span className="k">Providers in the registry</span>
              <span className="v num">{formatNumber(brief.data.providerCount)}</span>
            </li>
            <li>
              <span className="k">Per 100,000 people</span>
              <span className="v num">
                {perHundredThousand(brief.data.per100k)} (national{' '}
                {perHundredThousand(brief.data.nationalPer100k)})
              </span>
            </li>
            <li>
              <span className="k">Graduated 30+ years ago</span>
              <span className="v num">
                {percent(brief.data.retirementExposure)} (year known for{' '}
                {percent(brief.data.knownGraduationShare)})
              </span>
            </li>
            <li>
              <span className="k">New to the registry, last 12 months</span>
              <span className="v num">{formatNumber(brief.data.newNpiLast12Months)}</span>
            </li>
            <li>
              <span className="k">Open postings on this site</span>
              <span className="v num">{formatNumber(brief.data.openJobs)}</span>
            </li>
          </ul>
          {brief.data.note ? (
            <p className="small muted" style={{ marginTop: 8 }}>
              {brief.data.note}
            </p>
          ) : null}
          <p className="small muted" style={{ marginTop: 8 }}>
            {brief.data.source}, as of {formatDateTime(brief.data.refreshedTimestamp, 'unknown')}.
          </p>
        </>
      )}
    </section>
  )
}
