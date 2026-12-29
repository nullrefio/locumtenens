import type { ReactNode } from 'react'
import { Icon } from './Icons'
import { formatSourceAsOf } from '../lib/market'
import { showsDemoNote } from '../lib/pay'
import type { MarketSource } from '../lib/types'

/**
 * The line under every public-data panel: who published the figures, as of when, under what licence,
 * and where to get them. A figure with no source line does not belong on the market page.
 *
 * The licence text comes from the API and is printed as given — for the Indeed series that is
 * "CC BY 4.0, credit Indeed Hiring Lab", which is the credit the licence requires. Figures computed from
 * the seeded demo postings never get one of these: they keep the demo note instead.
 */
export function SourceNote({ sources, children }: { sources: MarketSource[]; children?: ReactNode }) {
  if (sources.length === 0) return null
  return (
    <p className="tiny faint mk-source" data-testid="source-note">
      {sources.length === 1 ? 'Source: ' : 'Sources: '}
      {sources.map((s, i) => (
        <span key={s.key}>
          {i > 0 ? ' · ' : ''}
          <a href={s.url} target="_blank" rel="noopener noreferrer">
            {s.publisher}
            <Icon name="externalLink" size={11} />
          </a>
          {`, ${s.name.toLowerCase().startsWith(s.publisher.toLowerCase()) ? '' : `${s.name}, `}${/^\d/.test(s.asOf) ? 'as of ' : 'covering '}${formatSourceAsOf(s.asOf)}. Licence: ${s.licence}.`}
        </span>
      ))}
      {children ? <> {children}</> : null}
    </p>
  )
}

/**
 * The demo caveat for any figure derived from the seeded postings (the "demo postings" dot sizes). Follows the
 * same rule as the pay pages: shown in development and in demo builds (`VITE_DEMO_DATA=true`), left off a build
 * pointed at real postings. Public-data figures never carry it; they carry a SourceNote.
 */
export function MarketDemoNote({ children }: { children?: ReactNode }) {
  if (!showsDemoNote()) return null
  return (
    <div className="demo-note" data-testid="market-demo-note">
      <strong>Demo postings.</strong> {children ?? 'The postings counted here are seeded sample listings on this demo board, not real jobs.'}
    </div>
  )
}
