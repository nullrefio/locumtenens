import { useEffect, useMemo } from 'react'
import { Link } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { Icon } from '../components/Icons'
import { useLookups } from '../lib/lookups'
import { formatNumber } from '../lib/format'
import { applyMeta, disciplinePath, specialtyPath, statePath } from '../lib/seo'

/**
 * The three directories: every specialty, every profession, every location.
 *
 * These are the hubs the SEO structure hangs off. All 257 specialties are listed —
 * not the curated two dozen the navigation shows — because a directory that hides
 * the long tail is a directory that never gets crawled. Live counts sit beside every
 * entry, so an empty page is visible as empty before anyone clicks it.
 */

function groupByLetter<T extends { name: string }>(items: T[]): [string, T[]][] {
  const groups = new Map<string, T[]>()
  for (const item of items) {
    const letter = item.name[0]?.toUpperCase() ?? '#'
    const key = /[A-Z]/.test(letter) ? letter : '#'
    if (!groups.has(key)) groups.set(key, [])
    groups.get(key)!.push(item)
  }
  return [...groups.entries()].sort((a, b) => a[0].localeCompare(b[0]))
}

export function SpecialtyDirectoryPage() {
  const { specialties, jobCountForSpecialty, loading } = useLookups()

  useEffect(() => {
    applyMeta({
      title: 'All Specialties | LocumTenens',
      description:
        'Browse locum tenens and permanent jobs across all 257 clinical specialties. Every specialty links straight to filtered, live results.',
    })
  }, [])

  const sorted = useMemo(
    () => [...specialties].sort((a, b) => a.name.localeCompare(b.name)),
    [specialties],
  )
  const groups = useMemo(() => groupByLetter(sorted), [sorted])

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'Specialties' }]} />
          <h1>All specialties</h1>
          <p className="lede">
            {formatNumber(specialties.length)} clinical specialties, each with its own page of live results. The number
            beside a specialty is what is open right now.
          </p>
        </div>
      </div>

      <section className="section">
        <div className="container">
          {loading ? (
            <p className="muted">Loading specialties…</p>
          ) : (
            <div className="dir-grid">
              {groups.map(([letter, items]) => (
                <div key={letter} style={{ display: 'contents' }}>
                  <div className="letter-head">{letter}</div>
                  {items.map((specialty) => (
                    <Link key={specialty.id} to={specialtyPath(specialty)}>
                      <span>{specialty.name}</span>
                      <span className="n">{formatNumber(jobCountForSpecialty(specialty.id))}</span>
                    </Link>
                  ))}
                </div>
              ))}
            </div>
          )}
        </div>
      </section>
    </main>
  )
}

export function ProfessionDirectoryPage() {
  const { disciplines, jobCountForDiscipline, specialties } = useLookups()

  useEffect(() => {
    applyMeta({
      title: 'All Professions & Credentials | LocumTenens',
      description:
        'Physician, NP, PA, CRNA, CAA, DNP, PsyD, LCSW and every other credential we place. Each links to live, filtered openings.',
    })
  }, [])

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'Professions' }]} />
          <h1>Professions and credentials</h1>
          <p className="lede">
            A specialty and a credential are separate things here — Family Practice is filled by physicians, nurse
            practitioners and physician assistants alike, so both are filterable on their own.
          </p>
        </div>
      </div>

      <section className="section">
        <div className="container">
          <div className="tile-grid">
            {disciplines.map((discipline) => {
              const count = jobCountForDiscipline(discipline.id)
              const primary = specialties.filter((x) => x.disciplineId === discipline.id).length
              return (
                <Link key={discipline.id} to={disciplinePath(discipline)} className="tile">
                  <span className="tile-icon">
                    <Icon name="stethoscope" size={17} />
                  </span>
                  <b>{discipline.longName}</b>
                  <span>
                    {discipline.code} ·{' '}
                    {count > 0 ? `${formatNumber(count)} open` : 'none open right now'} ·{' '}
                    {primary === 1 ? '1 primary specialty' : `${primary} primary specialties`}
                  </span>
                </Link>
              )
            })}
          </div>
        </div>
      </section>
    </main>
  )
}

export function LocationDirectoryPage() {
  const { states, regions, jobCountForState } = useLookups()

  useEffect(() => {
    applyMeta({
      title: 'Jobs by State | LocumTenens',
      description:
        'Locum tenens and permanent openings in all 50 states, the District of Columbia and the U.S. territories.',
    })
  }, [])

  const byRegion = useMemo(() => {
    return regions
      .map((region) => ({
        region,
        states: states
          .filter((x) => x.regionId === region.id && x.isJobLocation)
          .sort((a, b) => a.name.localeCompare(b.name)),
      }))
      .filter((group) => group.states.length > 0)
  }, [regions, states])

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'Locations' }]} />
          <h1>Jobs by location</h1>
          <p className="lede">
            Licensure is usually the longest pole in a placement, so it is worth starting where you are already
            licensed — or where the compact makes it quick.
          </p>
        </div>
      </div>

      <section className="section">
        <div className="container stack" style={{ gap: 24 }}>
          {byRegion.map(({ region, states: regionStates }) => (
            <div key={region.id} className="card card-pad">
              <h2 style={{ fontSize: 15, marginBottom: 12 }}>{region.name}</h2>
              <div className="dir-grid">
                {regionStates.map((state) => (
                  <Link key={state.id} to={statePath(state)}>
                    <span>{state.name}</span>
                    <span className="n">{formatNumber(jobCountForState(state.id))}</span>
                  </Link>
                ))}
              </div>
            </div>
          ))}
        </div>
      </section>
    </main>
  )
}
