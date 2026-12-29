import { useState } from 'react'
import { Notice, Field, Select, SkeletonLines } from '../../components/ui'
import { SourceNote } from '../../components/SourceNote'
import { useToken } from '../../auth/auth'
import { fetchBuyerTargets, fetchMarketTargets } from '../../lib/api'
import { formatDollarsShort, quarterLabel } from '../../lib/buyers'
import { formatNumber } from '../../lib/format'
import { useLookups } from '../../lib/lookups'
import { formatShare, NOT_PUBLISHED } from '../../lib/market'
import type { BuyerTargets, MarketTarget } from '../../lib/types'

/**
 * Buyer targets: who buys clinical labor in a state. Site admins only (the API refuses everyone else).
 *
 * Three real, named lists the public pages never show: the hospitals that spend most on contract labor (CMS cost
 * reports), the nursing homes that buy the largest share of their care hours from agencies (CMS Payroll-Based
 * Journal), and, when a specialty is chosen, the organizations the NPI registry shows employing the most of its
 * clinicians. The registry list is lined up with the hospital list by name, city and state, spelled the same after
 * lower-casing and dropping punctuation; nothing is matched by similarity, so a spelling that differs stays unmatched
 * and is listed as such. An empty registry list means no registry pairing for the specialty or an unreachable registry.
 */
export function AdminTargetsTab() {
  const token = useToken()
  const { specialties, states } = useLookups()
  const [specialtySlug, setSpecialtySlug] = useState('')
  const [state, setState] = useState('')
  const [employers, setEmployers] = useState<MarketTarget[] | null>(null)
  const [buyers, setBuyers] = useState<BuyerTargets | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function load() {
    if (!token || !state) return
    setBusy(true)
    setError(null)
    try {
      const [bought, registry] = await Promise.all([
        fetchBuyerTargets(token, { state, specialtySlug: specialtySlug || undefined, count: 25 }),
        specialtySlug ? fetchMarketTargets(token, { specialtySlug, state, count: 50 }) : Promise.resolve(null),
      ])
      setBuyers(bought)
      setEmployers(registry ? registry.items : null)
    } catch (err) {
      setBuyers(null)
      setEmployers(null)
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  const matchedNpis = new Set((buyers?.hospitals ?? []).map((h) => h.matchedNpi).filter((x): x is string => !!x))
  const merge = buyers?.merge ?? null
  const costSources = (buyers?.sources ?? []).filter((s) => s.key === 'cms-cost-report')
  const pbjSources = (buyers?.sources ?? []).filter((s) => s.key === 'cms-pbj')

  return (
    <section className="card card-pad stack" style={{ gap: 16 }} data-testid="admin-targets">
      <div>
        <h2 style={{ fontSize: 16, marginBottom: 4 }}>Buyer targets</h2>
        <p className="small muted" style={{ margin: 0 }}>
          Hospitals and nursing homes that buy the most contract labor in a state, from federal filings, lined up with the
          organizations the public NPI registry shows employing the most clinicians in a specialty.
        </p>
      </div>
      <div className="row row-wrap" style={{ gap: 12, alignItems: 'end' }}>
        <Field label="State">
          <Select value={state} onChange={(e) => setState(e.target.value)}>
            <option value="">Choose…</option>
            {states.map((x) => (
              <option key={x.abbr} value={x.abbr}>
                {x.name}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Specialty (for the registry list)">
          <Select value={specialtySlug} onChange={(e) => setSpecialtySlug(e.target.value)}>
            <option value="">None: hospitals and nursing homes only</option>
            {specialties.map((x) => (
              <option key={x.slug} value={x.slug}>
                {x.name}
              </option>
            ))}
          </Select>
        </Field>
        <button type="button" className="btn btn-primary btn-sm" onClick={load} disabled={busy || !state}>
          Find buyers
        </button>
      </div>

      {error ? <Notice tone="error">{error}</Notice> : null}
      {busy ? <SkeletonLines count={4} /> : null}

      {!busy && buyers ? (
        <>
          {specialtySlug ? (
            <div data-testid="targets-merge">
              <h3 style={{ fontSize: 14, margin: '0 0 4px' }}>Registry employers and hospital filings</h3>
              {merge && merge.registryAvailable ? (
                <p className="small" style={{ margin: 0 }}>
                  {merge.matchedEmployerCount} of {merge.employerCount} registry employers match a hospital filing in{' '}
                  {buyers.stateName} ({merge.matchRate == null ? NOT_PUBLISHED : `${Math.round(merge.matchRate * 100)}%`}).{' '}
                  {merge.matchedRankedHospitalCount} of the {buyers.hospitals.length} hospitals below have a registry employer.
                  Unmatched employers are physician groups, staffing firms and clinics with no hospital filing, or a name spelled
                  differently.
                </p>
              ) : (
                <p className="small muted" style={{ margin: 0 }}>
                  No registry list to line up: this specialty has no registry pairing, or the registry could not be reached.
                </p>
              )}
              {employers && employers.length > 0 ? (
                <div className="table-wrap" style={{ marginTop: 8 }}>
                  <table className="table">
                    <thead>
                      <tr>
                        <th>Organization</th>
                        <th>City</th>
                        <th>Clinicians</th>
                        <th>NPI</th>
                        <th>Hospital filing</th>
                      </tr>
                    </thead>
                    <tbody>
                      {employers.map((row) => (
                        <tr key={row.npi}>
                          <td>{row.name}</td>
                          <td>{row.city ?? NOT_PUBLISHED}</td>
                          <td className="num">{formatNumber(row.clinicianCount)}</td>
                          <td className="num">{row.npi}</td>
                          <td>{matchedNpis.has(row.npi) ? 'Matched' : 'No match'}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              ) : null}
              <p className="tiny faint" style={{ margin: '6px 0 0' }}>
                Registry employer figures: NPI registry via npidata.cc. Matched on lower-cased name, city and state only.
              </p>
            </div>
          ) : null}

          <div data-testid="targets-hospitals">
            <h3 style={{ fontSize: 14, margin: '0 0 4px' }}>
              Hospitals by contract labor, {buyers.stateName} ({buyers.hospitalCount} filings)
            </h3>
            {buyers.hospitals.length === 0 ? (
              <p className="small muted" style={{ margin: 0 }}>No hospital filing is published for this state.</p>
            ) : (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Hospital</th>
                      <th>City</th>
                      <th>Contract labor</th>
                      <th>Share of salaries</th>
                      <th>Beds</th>
                      <th>Setting</th>
                      {specialtySlug ? <th>Registry employer</th> : null}
                    </tr>
                  </thead>
                  <tbody>
                    {buyers.hospitals.map((h) => (
                      <tr key={h.ccn}>
                        <td>{h.name}</td>
                        <td>{h.city ?? NOT_PUBLISHED}</td>
                        <td className="num">{h.contractLabor == null ? 'None claimed' : formatDollarsShort(h.contractLabor)}</td>
                        <td className="num">{formatShare(h.shareOfSalaries)}</td>
                        <td className="num">{h.beds == null ? NOT_PUBLISHED : formatNumber(h.beds)}</td>
                        <td>
                          {h.isRural == null ? NOT_PUBLISHED : h.isRural ? 'Rural' : 'Urban'}
                          {h.medicareRuralClass ? (
                            <span className="tiny faint" style={{ display: 'block' }}>
                              {h.medicareRuralClass === 'Rural' ? 'reclassified rural for Medicare' : 'Medicare classes it urban'}
                            </span>
                          ) : null}
                        </td>
                        {specialtySlug ? (
                          <td>{h.matchedNpi ? `${formatNumber(h.matchedClinicianCount ?? 0)} clinicians` : 'No match'}</td>
                        ) : null}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <SourceNote sources={costSources}>
              Each hospital's latest cost report; fiscal years differ. A blank contract-labor line is shown as none claimed, not zero spend.
            </SourceNote>
          </div>

          <div data-testid="targets-nursing-homes">
            <h3 style={{ fontSize: 14, margin: '0 0 4px' }}>
              Nursing homes by agency share, {buyers.nursingHomeQuarter ? quarterLabel(buyers.nursingHomeQuarter) : NOT_PUBLISHED} ({buyers.nursingHomeCount} homes with 1,000 or more resident days)
            </h3>
            {buyers.nursingHomes.length === 0 ? (
              <p className="small muted" style={{ margin: 0 }}>No nursing-home staffing is published for this state.</p>
            ) : (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th>Nursing home</th>
                      <th>City</th>
                      <th>Agency share</th>
                      <th>Contract hours</th>
                      <th>All hours</th>
                      <th>Resident days</th>
                    </tr>
                  </thead>
                  <tbody>
                    {buyers.nursingHomes.map((n) => (
                      <tr key={n.providerNumber}>
                        <td>{n.name}</td>
                        <td>{n.city ?? NOT_PUBLISHED}</td>
                        <td className="num">{formatShare(n.agencyShare)}</td>
                        <td className="num">{formatNumber(Math.round(n.contractHours))}</td>
                        <td className="num">{formatNumber(Math.round(n.totalHours))}</td>
                        <td className="num">{formatNumber(Math.round(n.residentDays))}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <SourceNote sources={pbjSources}>Direct-care hours of RNs, LPNs and nursing assistants for the quarter.</SourceNote>
          </div>
        </>
      ) : null}
    </section>
  )
}
