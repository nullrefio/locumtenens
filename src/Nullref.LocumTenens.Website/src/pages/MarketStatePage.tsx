import { useEffect } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { CountyMap } from '../components/CountyMap'
import { StateBuyersSection } from '../components/BuyerPanels'
import { MarketSources } from '../components/MarketSources'
import { ProjectionExplorer } from '../components/ProjectionChart'
import { Field, Select } from '../components/ui'
import { NotFoundPage } from './NotFoundPage'
import { useLookups } from '../lib/lookups'
import { applyMeta, marketStateMeta, marketStatePath } from '../lib/seo'

/**
 * `/market/texas` — the county shortage map for one state (V2).
 *
 * The state-level maps live on `/market`; each tile there links here. Everything on this page is public data
 * (HRSA designations, Census county figures); the only thing from this site is the demo-postings column, which
 * the map labels as such.
 */
export function MarketStatePage() {
  const { stateSlug = '' } = useParams()
  const lookups = useLookups()
  const navigate = useNavigate()
  const state = lookups.stateBySlug(stateSlug)

  useEffect(() => {
    if (state) applyMeta(marketStateMeta(state.name))
  }, [state])

  if (lookups.loading) {
    return (
      <main className="container" style={{ padding: '48px 24px' }}>
        <div className="sk sk-title" style={{ width: 240, height: 26 }} />
      </main>
    )
  }
  if (!state || !state.isJobLocation) return <NotFoundPage />

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb
            items={[{ label: 'Home', to: '/' }, { label: 'Market data', to: '/market' }, { label: state.name }]}
          />
          <h1>Healthcare shortage areas in {state.name}</h1>
          <p className="lede">
            Which {state.name} counties HRSA designates as primary care, mental health or dental health professional
            shortage areas, and how severe each designation scores. The designations are public data; the job listings
            on this site are demo data.
          </p>
        </div>
      </div>

      <section className="section">
        <div className="container stack" style={{ gap: 20 }}>
          <div className="card card-pad">
            <Field label="State">
              <Select
                value={state.slug}
                onChange={(e) => navigate(marketStatePath({ slug: e.target.value }))}
                aria-label="State"
              >
                {lookups.states
                  .filter((s) => s.isJobLocation)
                  .map((s) => (
                    <option key={s.id} value={s.slug}>
                      {s.name}
                    </option>
                  ))}
              </Select>
            </Field>
          </div>

          <CountyMap stateSlug={state.slug} stateAbbr={state.abbr} stateName={state.name} linkToJobs />

          <ProjectionExplorer stateSlug={state.slug} stateName={state.name} />

          <StateBuyersSection stateSlug={state.slug} />

          <MarketSources />
        </div>
      </section>
    </main>
  )
}
