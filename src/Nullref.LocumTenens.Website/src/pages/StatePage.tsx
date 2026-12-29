import { useEffect, useMemo } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { CountyMap } from '../components/CountyMap'
import { FilterPanel, ResultsView } from '../components/Results'
import { SaveSearchButton } from '../components/SaveSearchButton'
import { NotFoundPage } from './NotFoundPage'
import { useLookups } from '../lib/lookups'
import { useJobSearch } from '../lib/jobSearch'
import { formatNumber } from '../lib/format'
import { applyMeta, disciplineStatePath, licensingStatePath, specialtyStatePath } from '../lib/seo'

/**
 * `/locations/arkansas` — everything open in one state.
 *
 * A state hub rather than another `-jobs` slug, because "Arkansas jobs" is not a
 * specialty and giving it the same URL shape would make the two-segment route
 * ambiguous with `/{specialty}-jobs/{state}`.
 */
export function StatePage() {
  const { stateSlug = '' } = useParams()
  const lookups = useLookups()
  const state = lookups.stateBySlug(stateSlug)

  const apiLocked = useMemo(() => (state ? { stateFilter: [state.id] } : {}), [state])
  const search = useJobSearch(apiLocked)

  useEffect(() => {
    if (!state) return
    applyMeta({
      title: `Locum Tenens & Permanent Jobs in ${state.name} | LocumTenens`,
      description:
        `Every open locum tenens and permanent healthcare position in ${state.name}, across all specialties and ` +
        `credentials. Filter by pay, dates and assignment length.`,
    })
  }, [state])

  const topSpecialties = useMemo(
    () =>
      lookups.specialties
        .map((x) => ({ ...x, count: lookups.jobCountForSpecialty(x.id) }))
        .sort((a, b) => b.count - a.count)
        .slice(0, 16),
    [lookups],
  )

  const featuredDisciplines = useMemo(
    () => lookups.disciplines.filter((x) => x.isFeatured),
    [lookups.disciplines],
  )

  if (lookups.loading) {
    return (
      <main className="container" style={{ padding: '48px 24px' }}>
        <div className="sk sk-title" style={{ width: 240, height: 26 }} />
      </main>
    )
  }

  if (!state) return <NotFoundPage />

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb
            items={[{ label: 'Home', to: '/' }, { label: 'Locations', to: '/locations' }, { label: state.name }]}
          />
          <h1>Healthcare jobs in {state.name}</h1>
          <p className="lede">
            {formatNumber(lookups.jobCountForState(state.id))} open positions across every specialty and credential in
            the {state.region.toLowerCase()}. Pay, dates and facility are on every posting.
          </p>
        </div>
      </div>

      <div className="container results-layout">
        <FilterPanel search={search} locked={{ stateId: state.id }} />
        <div>
          <ResultsView
            search={search}
            locked={{ stateId: state.id }}
            saveSearch={<SaveSearchButton filters={search.filters} locked={apiLocked} />}
          />

          <section style={{ marginTop: 32 }}>
            <div style={{ marginBottom: 12 }}>
              <CountyMap stateSlug={state.slug} stateAbbr={state.abbr} stateName={state.name} />
            </div>

            <div className="card card-pad" style={{ marginBottom: 12 }}>
              <h2 style={{ fontSize: 15, marginBottom: 12 }}>{state.name} jobs by specialty</h2>
              <div className="dir-grid">
                {topSpecialties.map((specialty) => (
                  <Link key={specialty.id} to={specialtyStatePath(specialty, state)}>
                    <span>{specialty.name}</span>
                    <span className="n">{formatNumber(specialty.count)}</span>
                  </Link>
                ))}
              </div>
            </div>

            <div className="card card-pad">
              <h2 style={{ fontSize: 15, marginBottom: 12 }}>{state.name} jobs by profession</h2>
              <div className="dir-grid">
                {featuredDisciplines.map((discipline) => (
                  <Link key={discipline.id} to={disciplineStatePath(discipline, state)}>
                    <span>{discipline.longName}</span>
                    <span className="n">{formatNumber(lookups.jobCountForDiscipline(discipline.id))}</span>
                  </Link>
                ))}
              </div>
            </div>

            <div className="card card-pad" style={{ marginTop: 12 }}>
              <h2 style={{ fontSize: 15, marginBottom: 4 }}>Licensing in {state.name}</h2>
              <p className="small muted" style={{ marginBottom: 12 }}>
                What it takes to get licensed here, and whether a compact gives you a faster route.
              </p>
              <div className="dir-grid">
                {featuredDisciplines.map((discipline) => (
                  <Link key={discipline.id} to={licensingStatePath(discipline, state)}>
                    <span>{discipline.longName}</span>
                  </Link>
                ))}
              </div>
            </div>
          </section>
        </div>
      </div>
    </main>
  )
}
