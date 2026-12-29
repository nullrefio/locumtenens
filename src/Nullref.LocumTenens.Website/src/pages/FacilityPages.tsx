import { useEffect, useMemo, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { Icon } from '../components/Icons'
import { FilterPanel, ResultsView } from '../components/Results'
import { EmptyState, Notice, SkeletonLines } from '../components/ui'
import { NotFoundPage } from './NotFoundPage'
import { ApiError, fetchFacilityBySlug, searchJobs } from '../lib/api'
import { useJobSearch } from '../lib/jobSearch'
import { formatNumber } from '../lib/format'
import { applyMeta, facilityPath } from '../lib/seo'
import type { FacilityInfo, JobListItem } from '../lib/types'

/**
 * A facility's own page: who they are and everything they have open.
 *
 * Worth having as a real page rather than a line of text on a job posting, because
 * a clinician who likes one assignment at a hospital very often wants the other
 * three — and because it gives the facility something to link to from their own
 * careers page.
 */
export function FacilityPage() {
  const { slug = '' } = useParams()
  const [facility, setFacility] = useState<FacilityInfo | null>(null)
  const [loading, setLoading] = useState(true)
  const [notFound, setNotFound] = useState(false)

  const apiLocked = useMemo(() => (facility ? { facilityFilter: [facility.facilityId] } : {}), [facility])
  const search = useJobSearch(apiLocked)

  useEffect(() => {
    let cancelled = false
    setLoading(true)
    setNotFound(false)

    fetchFacilityBySlug(slug)
      .then((result) => {
        if (cancelled) return
        setFacility(result)
        setLoading(false)
        applyMeta({
          title: `${result.name} Jobs | LocumTenens`,
          description:
            `${result.openJobCount} open locum tenens and permanent positions at ${result.name}` +
            `${result.city ? ` in ${result.city}, ${result.stateAbbr}` : ''}.`,
        })
      })
      .catch((err: Error) => {
        if (cancelled) return
        if (err instanceof ApiError && err.status === 404) setNotFound(true)
        setLoading(false)
      })

    return () => {
      cancelled = true
    }
  }, [slug])

  if (notFound) return <NotFoundPage />

  if (loading || !facility) {
    return (
      <main className="container" style={{ padding: '48px 24px' }}>
        <div className="card card-pad">
          <SkeletonLines count={3} />
        </div>
      </main>
    )
  }

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb
            items={[
              { label: 'Home', to: '/' },
              { label: 'Facilities', to: '/facilities' },
              { label: facility.name },
            ]}
          />
          <h1>{facility.name}</h1>
          <div className="job-row-meta" style={{ marginTop: 8 }}>
            {facility.city ? (
              <span className="m">
                <Icon name="mapPin" size={14} />
                {facility.city}, {facility.state}
              </span>
            ) : null}
            {facility.setting ? (
              <span className="m">
                <Icon name="building" size={14} />
                {facility.setting}
              </span>
            ) : null}
            {facility.bedCount ? (
              <span className="m num">
                <Icon name="grid" size={14} />
                {formatNumber(facility.bedCount)} beds
              </span>
            ) : null}
            <span className="m">
              <Icon name="briefcase" size={14} />
              {formatNumber(facility.openJobCount)} open
            </span>
          </div>
        </div>
      </div>

      <div className="container results-layout">
        <div>
          <FilterPanel search={search} />
          {facility.about ? (
            <div className="card card-pad" style={{ marginTop: 12 }}>
              <h2 style={{ fontSize: 14, marginBottom: 8 }}>About</h2>
              <p className="small muted">{facility.about}</p>
              {facility.websiteUrl ? (
                <a href={facility.websiteUrl} target="_blank" rel="noreferrer" className="small" style={{ display: 'inline-flex', gap: 5, marginTop: 10 }}>
                  Facility website <Icon name="externalLink" size={13} />
                </a>
              ) : null}
            </div>
          ) : null}
        </div>
        <ResultsView search={search} emptyHint={`${facility.name} has nothing open matching those filters right now.`} />
      </div>
    </main>
  )
}

/**
 * The facility index. Built from the job catalog rather than from a facilities
 * endpoint, because the only facilities worth listing here are the ones with
 * something open — an index full of organizations with no postings is exactly the
 * kind of page this rebuild is meant to remove.
 */
export function FacilityDirectoryPage() {
  const [facilities, setFacilities] = useState<{ id: string; name: string; slug: string; city: string; state: string; count: number }[] | null>(
    null,
  )
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    applyMeta({
      title: 'Facilities Hiring Now | LocumTenens',
      description: 'Hospitals, health systems and clinics with open locum tenens and permanent positions.',
    })

    let cancelled = false

    // One wide page of recent postings is enough to enumerate the active
    // facilities without adding an endpoint that would only ever be used here.
    searchJobs({ pageSize: 1000, pageNumber: 1, order: 'postedDate,desc' })
      .then((page) => {
        if (cancelled) return
        const byId = new Map<string, { id: string; name: string; slug: string; city: string; state: string; count: number }>()
        for (const job of page.items as JobListItem[]) {
          const existing = byId.get(job.facilityId)
          if (existing) existing.count++
          else
            byId.set(job.facilityId, {
              id: job.facilityId,
              name: job.facility,
              // The facility slug is not on the list model, so it is derived the
              // same way the seeder derives it. Kept in one place: if this ever
              // drifts, it drifts here and nowhere else.
              slug: job.facility.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, ''),
              city: job.city,
              state: job.state,
              count: 1,
            })
        }
        setFacilities([...byId.values()].sort((a, b) => b.count - a.count))
      })
      .catch((err: Error) => !cancelled && setError(err.message))

    return () => {
      cancelled = true
    }
  }, [])

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'Facilities' }]} />
          <h1>Facilities hiring now</h1>
          <p className="lede">Every organization on this list has at least one position open today.</p>
        </div>
      </div>

      <section className="section">
        <div className="container">
          {error ? (
            <Notice tone="error">{error}</Notice>
          ) : facilities === null ? (
            <div className="card card-pad">
              <SkeletonLines count={5} />
            </div>
          ) : facilities.length === 0 ? (
            <div className="card">
              <EmptyState icon="building" title="No facilities are hiring right now" />
            </div>
          ) : (
            <div className="tile-grid">
              {facilities.map((facility) => (
                <Link key={facility.id} to={facilityPath(facility.slug)} className="tile">
                  <b>{facility.name}</b>
                  <span>
                    {facility.city}, {facility.state} · {formatNumber(facility.count)} recent postings
                  </span>
                </Link>
              ))}
            </div>
          )}
        </div>
      </section>
    </main>
  )
}
