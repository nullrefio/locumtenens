import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { Icon } from '../components/Icons'
import { JobRow } from '../components/JobRow'
import { Select, TextInput } from '../components/ui'
import { WalkthroughTeaser } from '../components/WalkthroughTeaser'
import { JobListSkeleton } from '../components/ui'
import { useLookups } from '../lib/lookups'
import { fetchFeaturedJobs } from '../lib/api'
import { formatNumber } from '../lib/format'
import { applyMeta, disciplinePath, specialtyPath, statePath } from '../lib/seo'
import type { JobListItem } from '../lib/types'

/**
 * The home page has one job: get someone into a filtered result list.
 *
 * Everything here is measured against that. The hero is ~300px rather than the
 * live site's full viewport, the search box is the first interactive element, and
 * the panels below it are all links into real results with live counts beside them.
 * There is no stock photography of smiling clinicians, no testimonial carousel and
 * no "why choose us" band — none of them move anyone closer to a job.
 */
export function HomePage() {
  const navigate = useNavigate()
  const { specialties, states, disciplines, facets, jobCountForSpecialty, jobCountForState, jobCountForDiscipline } =
    useLookups()

  const [specialtyId, setSpecialtyId] = useState('')
  const [stateId, setStateId] = useState('')
  const [keywords, setKeywords] = useState('')
  const [featured, setFeatured] = useState<JobListItem[] | null>(null)

  useEffect(() => {
    applyMeta({
      title: 'LocumTenens | Locum Tenens & Permanent Healthcare Jobs',
      description:
        'Search locum tenens and permanent physician, NP, PA and CRNA jobs across 257 specialties and all 50 states. Pay, dates and facility on every posting — apply directly.',
    })
  }, [])

  useEffect(() => {
    let cancelled = false
    fetchFeaturedJobs(6)
      .then((res) => !cancelled && setFeatured(res.items))
      .catch(() => !cancelled && setFeatured([]))
    return () => {
      cancelled = true
    }
  }, [])

  const topSpecialties = useMemo(
    () =>
      specialties
        .map((x) => ({ ...x, count: jobCountForSpecialty(x.id) }))
        .filter((x) => x.count > 0)
        .sort((a, b) => b.count - a.count)
        .slice(0, 12),
    [specialties, jobCountForSpecialty],
  )

  const topStates = useMemo(
    () =>
      states
        .filter((x) => x.isJobLocation)
        .map((x) => ({ ...x, count: jobCountForState(x.id) }))
        .filter((x) => x.count > 0)
        .sort((a, b) => b.count - a.count)
        .slice(0, 12),
    [states, jobCountForState],
  )

  const featuredDisciplines = useMemo(
    () =>
      disciplines
        .filter((x) => x.isFeatured)
        .map((x) => ({ ...x, count: jobCountForDiscipline(x.id) }))
        .filter((x) => x.count > 0)
        .slice(0, 8),
    [disciplines, jobCountForDiscipline],
  )

  const specialtyOptions = useMemo(
    () =>
      [...specialties].sort((a, b) => {
        const diff = jobCountForSpecialty(b.id) - jobCountForSpecialty(a.id)
        return diff !== 0 ? diff : a.name.localeCompare(b.name)
      }),
    [specialties, jobCountForSpecialty],
  )

  /**
   * Searching from here goes straight to the specialty's own SEO page when only a
   * specialty was chosen, so the visitor lands on a canonical, linkable URL rather
   * than a query string. Anything more specific goes to /jobs with the filters set.
   */
  function submit(event: React.FormEvent) {
    event.preventDefault()

    const specialty = specialties.find((x) => x.id === specialtyId)
    const state = states.find((x) => x.id === stateId)

    if (specialty && !keywords.trim()) {
      navigate(state ? `${specialtyPath(specialty)}/${state.slug}` : specialtyPath(specialty))
      return
    }

    const sp = new URLSearchParams()
    if (keywords.trim()) sp.set('q', keywords.trim())
    if (specialtyId) sp.append('specialty', specialtyId)
    if (stateId) sp.append('state', stateId)
    navigate(`/jobs${sp.toString() ? `?${sp}` : ''}`)
  }

  return (
    <main>
      <section className="hero">
        <div className="container hero-inner">
          <div>
            <span className="eyebrow">Locum tenens &amp; permanent placement</span>
            <h1>Find your next assignment without the run-around.</h1>
            <p className="hero-sub">
              Every posting shows the pay, the dates, the schedule and the facility before you click. Search{' '}
              {formatNumber(facets?.totalJobs ?? 0)} open jobs across {formatNumber(specialties.length)} specialties
              and apply in one step.
            </p>

            <form className="searchbox" onSubmit={submit} role="search">
              <TextInput
                value={keywords}
                onChange={(e) => setKeywords(e.target.value)}
                placeholder="Job title, facility or job ID"
                aria-label="Keywords"
              />
              <Select value={specialtyId} onChange={(e) => setSpecialtyId(e.target.value)} aria-label="Specialty">
                <option value="">All specialties</option>
                {specialtyOptions.map((specialty) => (
                  <option key={specialty.id} value={specialty.id}>
                    {specialty.name}
                  </option>
                ))}
              </Select>
              <Select value={stateId} onChange={(e) => setStateId(e.target.value)} aria-label="State">
                <option value="">Anywhere</option>
                {states
                  .filter((x) => x.isJobLocation)
                  .map((state) => (
                    <option key={state.id} value={state.id}>
                      {state.name}
                    </option>
                  ))}
              </Select>
              <button type="submit" className="btn btn-go">
                <Icon name="search" size={16} /> Search jobs
              </button>
            </form>

            <div className="quicklinks">
              <span>Popular:</span>
              {topSpecialties.slice(0, 6).map((specialty) => (
                <Link key={specialty.id} to={specialtyPath(specialty)} className="quicklink">
                  {specialty.name}
                </Link>
              ))}
            </div>
          </div>

          <div>
            <div className="hero-stats">
              <div className="hero-stat">
                <b>{formatNumber(facets?.totalJobs ?? 0)}</b>
                <span>Open positions</span>
              </div>
              <div className="hero-stat">
                <b>{formatNumber(specialties.length)}</b>
                <span>Specialties</span>
              </div>
              <div className="hero-stat">
                <b>{formatNumber(disciplines.length)}</b>
                <span>Credentials</span>
              </div>
            </div>

            <div className="card card-pad" style={{ marginTop: 12 }}>
              <h3 style={{ fontSize: 14, marginBottom: 10 }}>Browse by profession</h3>
              <div className="stack" style={{ gap: 0 }}>
                {featuredDisciplines.map((discipline) => (
                  <Link
                    key={discipline.id}
                    to={disciplinePath(discipline)}
                    style={{
                      display: 'flex',
                      justifyContent: 'space-between',
                      padding: '6px 0',
                      fontSize: 13.5,
                      borderBottom: '1px solid var(--line)',
                    }}
                  >
                    <span>{discipline.longName}</span>
                    <span className="faint num tiny">{formatNumber(discipline.count)}</span>
                  </Link>
                ))}
              </div>
            </div>
          </div>
        </div>
      </section>

      <section className="section">
        <div className="container">
          <div className="section-head">
            <div>
              <h2>Featured assignments</h2>
              <p>Hand-picked postings from facilities actively hiring right now.</p>
            </div>
            <Link to="/jobs" className="btn btn-outline btn-sm">
              See all jobs <Icon name="arrowRight" size={14} />
            </Link>
          </div>

          {featured === null ? (
            <JobListSkeleton rows={4} />
          ) : featured.length > 0 ? (
            <div className="job-list">
              {featured.map((job) => (
                <JobRow key={job.jobId} job={job} />
              ))}
            </div>
          ) : null}
        </div>
      </section>

      <section className="section section-tint">
        <div className="container">
          <div className="section-head">
            <div>
              <h2>Jobs by specialty</h2>
              <p>
                Every specialty has its own page with live results — no landing page, no second search, no lost
                context.
              </p>
            </div>
            <Link to="/specialties" className="btn btn-outline btn-sm">
              All {formatNumber(specialties.length)} specialties
            </Link>
          </div>

          <div className="dir-grid">
            {topSpecialties.map((specialty) => (
              <Link key={specialty.id} to={specialtyPath(specialty)}>
                <span>{specialty.name}</span>
                <span className="n">{formatNumber(specialty.count)}</span>
              </Link>
            ))}
          </div>
        </div>
      </section>

      <section className="section">
        <div className="container">
          <div className="section-head">
            <div>
              <h2>Jobs by state</h2>
              <p>Licensure is the long pole in any placement. Start where you are already licensed.</p>
            </div>
            <Link to="/locations" className="btn btn-outline btn-sm">
              All locations
            </Link>
          </div>

          <div className="dir-grid">
            {topStates.map((state) => (
              <Link key={state.id} to={statePath(state)}>
                <span>{state.name}</span>
                <span className="n">{formatNumber(state.count)}</span>
              </Link>
            ))}
          </div>
        </div>
      </section>

      <section className="section section-ice">
        <div className="container">
          <div className="grid grid-2" style={{ gap: 32, alignItems: 'center' }}>
            <div>
              <span className="eyebrow">For facilities</span>
              <h2>Post a job. See who applied. Move them through.</h2>
              <p className="muted" style={{ marginTop: 8, fontSize: 14.5 }}>
                A five-stage pipeline, an applicant inbox that shows licensure and experience before you open anything,
                and direct messaging with every candidate. No spreadsheet, no forwarded CVs.
              </p>
              <div className="row" style={{ marginTop: 20 }}>
                <Link to="/facility/register" className="btn btn-go">
                  Post jobs
                </Link>
                <Link to="/employers" className="btn btn-outline">
                  How it works
                </Link>
              </div>
            </div>

            <div className="card card-pad">
              <h3 style={{ fontSize: 14, marginBottom: 12 }}>What a facility sees</h3>
              <ul className="req-list">
                {[
                  'Applicants ranked with license status in your state on the card',
                  'Five pipeline stages — New, Reviewed, Interviewing, Offer, Hired',
                  'Private notes that survive a stage change',
                  'A message thread opened automatically with every application',
                  'Whether each applicant’s NPI matches the public NPI registry, shown as a status',
                  'How many NPI-registered clinicians in your specialty work in each state, beside the postings here',
                ].map((line) => (
                  <li key={line}>
                    <Icon name="checkCircle" size={15} />
                    {line}
                  </li>
                ))}
              </ul>
            </div>
          </div>
        </div>
      </section>

      <section className="section">
        <div className="container">
          <div className="grid grid-2" style={{ gap: 32, alignItems: 'center' }}>
            <div>
              <span className="eyebrow">Market data</span>
              <h2>Know the market before you take or post the job.</h2>
              <p className="muted" style={{ marginTop: 8, fontSize: 14.5 }}>
                Our pay pages set the typical advertised pay for a specialty and state beside how many NPI-registered
                clinicians there are per 100,000 people, compared with the whole country, and how many new ones joined
                the registry lately. The supply figures come from the public NPI registry (npidata.cc), refreshed in
                the background and dated on the page.
              </p>
              <div className="row" style={{ marginTop: 20 }}>
                <Link to="/pay" className="btn btn-outline">
                  Explore pay and supply data
                </Link>
              </div>
            </div>
            <div className="card card-pad">
              <h3 style={{ fontSize: 14, marginBottom: 12 }}>What the numbers are, and are not</h3>
              <ul className="req-list">
                {[
                  'Counts are clinicians who hold an NPI, not total headcount; use them to compare places',
                  'Every figure shows where it came from and when it was last refreshed',
                  'A specialty we cannot match to the registry says so instead of guessing',
                ].map((line) => (
                  <li key={line}>
                    <Icon name="checkCircle" size={15} />
                    {line}
                  </li>
                ))}
              </ul>
            </div>
          </div>
        </div>
      </section>

      <WalkthroughTeaser />
    </main>
  )
}
