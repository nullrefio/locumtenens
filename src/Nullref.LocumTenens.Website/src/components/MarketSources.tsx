import { Icon } from './Icons'
import { Notice, SkeletonLines } from './ui'
import { formatSourceAsOf } from '../lib/market'
import { useMarketSources } from '../lib/queries'

/**
 * "About the data": every public source behind the market pages, with publisher, coverage date and licence,
 * exactly as the API lists them. Required wherever a licence asks for credit on the page (GeoNames, CC BY 4.0;
 * Indeed Hiring Lab, CC BY 4.0) in addition to the line under each panel.
 */
export function MarketSources() {
  const sources = useMarketSources()

  return (
    <section className="card card-pad" aria-labelledby="market-sources-title" data-testid="market-sources">
      <h2 id="market-sources-title" style={{ fontSize: 14, marginBottom: 8 }}>
        About the data
      </h2>
      {sources.error ? (
        <Notice tone="error">{sources.error}</Notice>
      ) : !sources.data ? (
        <div aria-busy="true">
          <SkeletonLines count={4} />
        </div>
      ) : (
        <ul className="small muted mk-sources">
          {sources.data.map((s) => (
            <li key={s.key}>
              <a href={s.url} target="_blank" rel="noopener noreferrer">
                {s.publisher}
                <Icon name="externalLink" size={11} />
              </a>
              , {s.name}, {/^\d/.test(s.asOf) ? 'as of' : 'covering'} {formatSourceAsOf(s.asOf)}. Licence: {s.licence}.
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
