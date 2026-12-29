import { useEffect, useMemo } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import type { Crumb } from '../components/Breadcrumb'
import { FilterPanel, ResultsView } from '../components/Results'
import type { LockedFilters } from '../components/Results'
import { SaveSearchButton } from '../components/SaveSearchButton'
import { NotFoundPage } from './NotFoundPage'
import { useLookups } from '../lib/lookups'
import { useJobSearch } from '../lib/jobSearch'
import { formatNumber } from '../lib/format'
import {
  applyMeta,
  disciplineMeta,
  disciplinePath,
  disciplineStatePath,
  specialtyMeta,
  specialtyPath,
  specialtyStatePath,
  statePath,
} from '../lib/seo'
import type { Discipline, Specialty, StateInfo } from '../lib/types'

/**
 * Every `/{something}-jobs` and `/{something}-jobs/{state}` page.
 *
 * This is the change that matters most to the brief. On the live site,
 * `/neurology-careers` is a page of generic copy whose only action is a "Search
 * jobs" button that lands on an unfiltered search screen — the specialty the
 * visitor arrived for is thrown away, and they have to re-select it. Here the
 * URL *is* the filter: the page opens on real, filtered, sorted results, the
 * locked filter is removed from the sidebar so it cannot be cleared by accident,
 * and the surrounding links go sideways to adjacent searches rather than back to
 * a search box.
 *
 * One component serves four route shapes because they differ only in which filter
 * is locked and what the heading says.
 */
export function SeoResultsPage() {
  const { slug = '', stateSlug } = useParams()
  const lookups = useLookups()

  const specialty = lookups.specialtyBySlug(slug)
  const discipline = specialty ? undefined : lookups.disciplineBySlug(slug)
  const state = stateSlug ? lookups.stateBySlug(stateSlug) : undefined

  const locked: LockedFilters = useMemo(
    () => ({
      specialtyId: specialty?.id,
      disciplineId: discipline?.id,
      stateId: state?.id,
    }),
    [specialty?.id, discipline?.id, state?.id],
  )

  const apiLocked = useMemo(() => {
    const out: Record<string, string[]> = {}
    if (specialty) out.specialtyFilter = [specialty.id]
    if (discipline) out.disciplineFilter = [discipline.id]
    if (state) out.stateFilter = [state.id]
    return out
  }, [specialty, discipline, state])

  const search = useJobSearch(apiLocked)

  const count = specialty
    ? lookups.jobCountForSpecialty(specialty.id)
    : discipline
      ? lookups.jobCountForDiscipline(discipline.id)
      : 0

  useEffect(() => {
    if (specialty) applyMeta(specialtyMeta(specialty, state ? (search.results?.totalItems ?? 0) : count, state))
    else if (discipline) applyMeta(disciplineMeta(discipline, state ? (search.results?.totalItems ?? 0) : count, state))
  }, [specialty, discipline, state, count, search.results?.totalItems])

  // Wait for the taxonomy before deciding a slug is unknown — 404-ing during the
  // first load would flash a not-found page on every SEO route.
  if (lookups.loading) {
    return (
      <main className="container" style={{ padding: '48px 24px' }}>
        <div className="sk sk-title" style={{ width: 280, height: 26 }} />
        <div className="sk sk-line" style={{ width: '52%' }} />
      </main>
    )
  }

  if (!specialty && !discipline) return <NotFoundPage />
  if (stateSlug && !state) return <NotFoundPage />

  const heading = specialty
    ? `${specialty.name} jobs${state ? ` in ${state.name}` : ''}`
    : `${discipline!.longName} jobs${state ? ` in ${state.name}` : ''}`

  const crumbs: Crumb[] = [{ label: 'Home', to: '/' }]
  if (specialty) {
    crumbs.push({ label: 'Specialties', to: '/specialties' })
    crumbs.push({ label: `${specialty.name} jobs`, to: specialtyPath(specialty) })
  } else {
    crumbs.push({ label: 'Professions', to: '/professions' })
    crumbs.push({ label: `${discipline!.longName} jobs`, to: disciplinePath(discipline!) })
  }
  if (state) crumbs.push({ label: state.name })

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={crumbs} />
          <h1>{heading}</h1>
          <p className="lede">{lede(specialty, discipline, state)}</p>
        </div>
      </div>

      <div className="container results-layout">
        <FilterPanel search={search} locked={locked} />
        <div>
          <ResultsView
            search={search}
            locked={locked}
            saveSearch={<SaveSearchButton filters={search.filters} locked={apiLocked} />}
            emptyHint={
              state
                ? `There is nothing open in ${state.name} right now. The links below show where these roles are being posted.`
                : 'Try widening the pay range, the assignment length, or the location.'
            }
          />

          <NearbyLinks specialty={specialty} discipline={discipline} state={state} />
        </div>
      </div>
    </main>
  )
}

function lede(specialty?: Specialty, discipline?: Discipline, state?: StateInfo): string {
  if (specialty && state) {
    return `Open ${specialty.name.toLowerCase()} locum tenens and permanent positions in ${state.name}. Pay, start date, assignment length and facility are on every posting — filter and apply without a phone call first.`
  }
  if (specialty) {
    return `Every open ${specialty.name.toLowerCase()} position on the board, filtered and sorted the way you want it. Narrow by state, credential, pay or assignment length on the left.`
  }
  if (discipline && state) {
    return `${discipline.longName} positions in ${state.name}, across every specialty. Filter by pay, dates and assignment length.`
  }
  return `Every open position for a ${discipline!.longName.toLowerCase()}, across all specialties and all 50 states.`
}

/**
 * Sideways links: the adjacent searches this page's visitor is most likely to want
 * next. This is what keeps a specialty page from being a dead end when its results
 * are thin, and it is the internal linking that makes the SEO structure worth
 * having in the first place.
 */
function NearbyLinks({
  specialty,
  discipline,
  state,
}: {
  specialty?: Specialty
  discipline?: Discipline
  state?: StateInfo
}) {
  const { states, specialties, disciplines, jobCountForState, jobCountForSpecialty } = useLookups()

  const topStates = useMemo(
    () =>
      states
        .filter((x) => x.isJobLocation && x.id !== state?.id)
        .map((x) => ({ ...x, count: jobCountForState(x.id) }))
        .sort((a, b) => b.count - a.count)
        .slice(0, 12),
    [states, state?.id, jobCountForState],
  )

  const relatedSpecialties = useMemo(() => {
    if (!specialty) return []
    return specialties
      .filter((x) => x.id !== specialty.id && x.disciplineId === specialty.disciplineId)
      .map((x) => ({ ...x, count: jobCountForSpecialty(x.id) }))
      .sort((a, b) => b.count - a.count)
      .slice(0, 12)
  }, [specialties, specialty, jobCountForSpecialty])

  return (
    <section style={{ marginTop: 32 }}>
      {specialty ? (
        <div className="card card-pad" style={{ marginBottom: 12 }}>
          <h2 style={{ fontSize: 15, marginBottom: 12 }}>
            {specialty.name} jobs by state
          </h2>
          <div className="dir-grid">
            {topStates.map((s) => (
              <Link key={s.id} to={specialtyStatePath(specialty, s)}>
                <span>
                  {specialty.name} in {s.name}
                </span>
                <span className="n">{formatNumber(s.count)}</span>
              </Link>
            ))}
          </div>
        </div>
      ) : null}

      {discipline ? (
        <div className="card card-pad" style={{ marginBottom: 12 }}>
          <h2 style={{ fontSize: 15, marginBottom: 12 }}>{discipline.name} jobs by state</h2>
          <div className="dir-grid">
            {topStates.map((s) => (
              <Link key={s.id} to={disciplineStatePath(discipline, s)}>
                <span>
                  {discipline.name} in {s.name}
                </span>
                <span className="n">{formatNumber(s.count)}</span>
              </Link>
            ))}
          </div>
        </div>
      ) : null}

      {relatedSpecialties.length > 0 ? (
        <div className="card card-pad">
          <h2 style={{ fontSize: 15, marginBottom: 12 }}>Related specialties</h2>
          <div className="dir-grid">
            {relatedSpecialties.map((s) => (
              <Link key={s.id} to={specialtyPath(s)}>
                <span>{s.name}</span>
                <span className="n">{formatNumber(s.count)}</span>
              </Link>
            ))}
          </div>
        </div>
      ) : null}

      {state ? (
        <div className="card card-pad" style={{ marginTop: 12 }}>
          <h2 style={{ fontSize: 15, marginBottom: 12 }}>Everything open in {state.name}</h2>
          <p className="small muted" style={{ marginBottom: 12 }}>
            {formatNumber(jobCountForState(state.id))} positions across every specialty and credential.
          </p>
          <Link to={statePath(state)} className="btn btn-outline btn-sm">
            Browse {state.name} jobs
          </Link>
        </div>
      ) : null}

      {!specialty && !discipline ? null : (
        <p className="tiny faint" style={{ marginTop: 16 }}>
          Every link on this page lands on filtered results. There is no intermediate landing page and no second search.
        </p>
      )}

      {disciplines.length === 0 ? null : null}
    </section>
  )
}
