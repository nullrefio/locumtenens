import { useEffect, useState } from 'react'
import { SourceNote } from './SourceNote'
import { Notice, SkeletonLines } from './ui'
import { useToken } from '../auth/auth'
import { fetchFacilityMarket } from '../lib/api'
import { countyMethodText, countyShortageLines, hospitalComparisonText, quarterLabel } from '../lib/buyers'
import { formatNumber } from '../lib/format'
import { formatShare, NOT_PUBLISHED } from '../lib/market'
import { showsDemoNote } from '../lib/pay'
import type { FacilityMarket } from '../lib/types'

/**
 * V10 — "Your market" on the facility analytics page: the shortage status of the facility's county, and how real
 * hospitals of its size and the nursing homes of its state use agency labor.
 *
 * Everything here comes from public filings by other organizations. The facility on a demo board is itself a demo
 * account, so the panel says so and says the figures are not about it.
 */
export function YourMarketPanel() {
  const token = useToken()
  const [market, setMarket] = useState<FacilityMarket | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!token) return
    let live = true
    fetchFacilityMarket(token)
      .then((m) => live && setMarket(m))
      .catch((e: Error) => live && setError(e.message))
    return () => {
      live = false
    }
  }, [token])

  const stateName = market?.stateName ?? null
  const shortage = market ? countyShortageLines(market) : []
  const method = market ? countyMethodText(market.countyMethod, market.city, market.stateAbbr) : null
  const h = market?.hospitals ?? null

  return (
    <section className="card card-pad stack" style={{ gap: 14, marginTop: 16 }} data-testid="your-market">
      <div>
        <h2 style={{ fontSize: 16, marginBottom: 4 }}>Your market</h2>
        <p className="small muted" style={{ margin: 0 }}>
          {showsDemoNote() ? (
            <>
              <strong>This facility is a demo account.</strong>{' '}
            </>
          ) : null}
          The figures below are not from your account: they come from public filings by other hospitals and nursing homes,
          and from federal shortage-area and census files.
        </p>
      </div>

      {error ? <Notice tone="error">{error}</Notice> : null}
      {!market && !error ? (
        <div aria-busy="true">
          <SkeletonLines count={4} />
        </div>
      ) : null}

      {market ? (
        market.stateAbbr == null ? (
          <Notice tone="info">Your facility has no state on file, so there is no market to compare it with.</Notice>
        ) : (
          <>
            <div>
              <h3 style={{ fontSize: 14, margin: '0 0 4px' }}>
                {market.countyName ? `${market.countyName}, ${stateName}` : `Your county in ${stateName}`}
              </h3>
              {market.countyFips ? (
                <>
                  <div data-testid="your-market-shortage">
                    {shortage.map((line) => (
                      <p key={line} className="small" style={{ margin: '0 0 2px' }}>{line}</p>
                    ))}
                  </div>
                  {method ? <p className="tiny faint" style={{ margin: '2px 0 0' }}>{method}</p> : null}
                </>
              ) : (
                <p className="small muted" style={{ margin: 0 }}>
                  Your county could not be worked out from your city or your postings, so there is no shortage status to show.
                </p>
              )}
            </div>

            {h ? (
              <div data-testid="your-market-hospitals">
                <h3 style={{ fontSize: 14, margin: '0 0 4px' }}>Contract labor at hospitals like yours</h3>
                <p className="small" style={{ margin: 0 }}>{hospitalComparisonText(h, stateName)}</p>
                {h.median != null ? (
                  <ul className="side-list" style={{ margin: '8px 0 0' }}>
                    <li><span className="k">Median</span><span className="v num">{formatShare(h.median)}</span></li>
                    <li><span className="k">25th to 75th percentile</span><span className="v num">{formatShare(h.p25)} to {formatShare(h.p75)}</span></li>
                    <li><span className="k">Hospitals compared</span><span className="v num">{formatNumber(h.hospitals)}</span></li>
                    <li><span className="k">All {stateName} hospitals</span><span className="v num">{formatShare(h.stateShare)}</span></li>
                    <li><span className="k">United States</span><span className="v num">{formatShare(h.nationalShare)}</span></li>
                  </ul>
                ) : null}
                <p className="tiny faint" style={{ margin: '6px 0 0' }}>
                  {market.bedCount == null
                    ? 'No bed count is on file for your facility, so it is compared with every hospital in the state.'
                    : h.widenedToState
                      ? `Fewer than five hospitals in your size band (${market.bedCount} beds) reported, so the comparison widens to the whole state.`
                      : `Hospitals in your size band (${market.bedCount} beds).`}{' '}
                  A hospital that left the contract-labor line blank counts as none claimed.
                </p>
              </div>
            ) : null}

            <div data-testid="your-market-nursing">
              <h3 style={{ fontSize: 14, margin: '0 0 4px' }}>Agency hours at nursing homes in {stateName}</h3>
              <p className="small" style={{ margin: 0 }}>
                {market.nursingHomeStateShare == null
                  ? NOT_PUBLISHED
                  : `${formatShare(market.nursingHomeStateShare)} of direct-care hours came from agency or contract staff in ${market.nursingHomeQuarter ? quarterLabel(market.nursingHomeQuarter) : 'the latest quarter'}`}
                {market.nursingHomeNationalShare == null ? '' : `, against ${formatShare(market.nursingHomeNationalShare)} across the United States.`}
              </p>
            </div>

            <SourceNote sources={market.sources} />
          </>
        )
      ) : null}
    </section>
  )
}
