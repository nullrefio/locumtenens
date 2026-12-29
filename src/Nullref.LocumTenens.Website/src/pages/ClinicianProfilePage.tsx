import { useEffect, useState } from 'react'
import { useParams } from 'react-router-dom'
import { Icon } from '../components/Icons'
import { Chip, EmptyState, SkeletonLines } from '../components/ui'
import { NotFoundPage } from './NotFoundPage'
import { ApiError, fetchClinicianPublicProfile } from '../lib/api'
import { formatDate, initials } from '../lib/format'
import { applyMeta } from '../lib/seo'
import type { ClinicianPublicProfile } from '../lib/types'

/**
 * A clinician's public profile page, at `/lt/{slug}` — a LinkedIn-style read built from the
 * profile and the parsed resume.
 *
 * Public and anonymous on purpose: a facility user reading an applicant card links out to this
 * page in a new tab (see `ApplicationDetailPage` and the facility `Messages` pane), and the point
 * of that link is that it works without asking the reader to sign in to anything. It is
 * deliberately narrower than the clinician's own account view — no email, phone or identifying
 * numbers, nothing that a facility application card does not already show its own facility.
 */
export function ClinicianProfilePage() {
  const { slug = '' } = useParams()
  const [profile, setProfile] = useState<ClinicianPublicProfile | null>(null)
  const [loading, setLoading] = useState(true)
  const [notFound, setNotFound] = useState(false)

  useEffect(() => {
    let cancelled = false
    setLoading(true)
    setNotFound(false)

    fetchClinicianPublicProfile(slug)
      .then((result) => {
        if (cancelled) return
        setProfile(result)
        setLoading(false)
        applyMeta({
          title: `${result.firstName} ${result.lastName} | LocumTenens`,
          description:
            result.headline ??
            [result.specialty, result.discipline].filter(Boolean).join(' · ') ??
            `${result.firstName} ${result.lastName}'s profile on LocumTenens.`,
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

  if (notFound) return <NotFoundPage title="That profile is not available" />

  if (loading || !profile) {
    return (
      <main className="container" style={{ padding: '48px 24px' }}>
        <div className="card card-pad">
          <SkeletonLines count={4} />
        </div>
      </main>
    )
  }

  const name = `${profile.firstName} ${profile.lastName}`
  const place = [profile.city, profile.state].filter(Boolean).join(', ')

  return (
    <main className="container" style={{ padding: '32px 24px 64px' }}>
      <section className="card">
        <div className="card-body">
          <div className="row" style={{ gap: 16, alignItems: 'flex-start' }}>
            <span className="applicant-avatar" style={{ width: 64, height: 64, fontSize: 20 }} aria-hidden="true">
              {initials(name)}
            </span>
            <div style={{ flex: 1 }}>
              <h1 style={{ fontSize: 24 }}>{name}</h1>
              <p className="muted" style={{ marginTop: 2 }}>
                {profile.headline ?? ([profile.specialty, profile.discipline].filter(Boolean).join(' · ') || 'Locum tenens clinician')}
              </p>
              {place ? (
                <p className="small muted" style={{ marginTop: 4, display: 'flex', alignItems: 'center', gap: 5 }}>
                  <Icon name="mapPin" size={13} /> {place}
                </p>
              ) : null}
              <div className="applicant-meta" style={{ marginTop: 10 }}>
                {profile.discipline ? <Chip tone="blue">{profile.discipline}</Chip> : null}
                {profile.specialty ? <Chip>{profile.specialty}</Chip> : null}
                {profile.yearsExperience ? <Chip>{profile.yearsExperience} years experience</Chip> : null}
                {profile.isBoardCertified ? (
                  <Chip tone="green" icon="checkCircle">
                    Board certified
                  </Chip>
                ) : profile.isBoardEligible ? (
                  <Chip tone="amber">Board eligible</Chip>
                ) : null}
                {profile.isOpenToWork ? (
                  <Chip tone="green" icon="check">
                    Open to work
                  </Chip>
                ) : null}
              </div>
              {profile.linkedInUrl ? (
                <a
                  href={profile.linkedInUrl}
                  target="_blank"
                  rel="noreferrer"
                  className="small"
                  style={{ display: 'inline-flex', gap: 5, marginTop: 12 }}
                >
                  LinkedIn <Icon name="externalLink" size={13} />
                </a>
              ) : null}
            </div>
          </div>
        </div>
      </section>

      {profile.resumeSummary ? (
        <section className="card" style={{ marginTop: 16 }}>
          <div className="card-head">
            <h2>Summary</h2>
          </div>
          <div className="card-body">
            <p style={{ fontSize: 14.5, whiteSpace: 'pre-wrap' }}>{profile.resumeSummary}</p>
          </div>
        </section>
      ) : null}

      {profile.employment.length > 0 ? (
        <section className="card" style={{ marginTop: 16 }}>
          <div className="card-head">
            <h2>Experience</h2>
          </div>
          <div className="card-body">
            <ul className="side-list" style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
              {profile.employment.map((item) => (
                <li key={item.id} style={{ display: 'block' }}>
                  <strong style={{ fontSize: 14.5 }}>{item.title ?? 'Position'}</strong>
                  <div className="small muted">
                    {[item.employer, [item.city, item.stateName].filter(Boolean).join(', ')].filter(Boolean).join(' · ')}
                  </div>
                  <div className="tiny faint" style={{ marginTop: 2 }}>
                    {formatDate(item.startDate, '')} — {item.endDate ? formatDate(item.endDate) : 'Present'}
                  </div>
                  {item.description ? (
                    <p className="small" style={{ marginTop: 6, whiteSpace: 'pre-wrap' }}>
                      {item.description}
                    </p>
                  ) : null}
                </li>
              ))}
            </ul>
          </div>
        </section>
      ) : null}

      {profile.education.length > 0 ? (
        <section className="card" style={{ marginTop: 16 }}>
          <div className="card-head">
            <h2>Education</h2>
          </div>
          <div className="card-body">
            <ul className="side-list" style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
              {profile.education.map((item) => (
                <li key={item.id} style={{ display: 'block' }}>
                  <strong style={{ fontSize: 14.5 }}>{item.schoolName ?? 'School'}</strong>
                  <div className="small muted">{[item.degreeName, item.major].filter(Boolean).join(', ')}</div>
                  <div className="tiny faint" style={{ marginTop: 2 }}>
                    {formatDate(item.startDate, '')} — {formatDate(item.endDate, 'Present')}
                  </div>
                </li>
              ))}
            </ul>
          </div>
        </section>
      ) : null}

      {profile.certifications.length > 0 ? (
        <section className="card" style={{ marginTop: 16 }}>
          <div className="card-head">
            <h2>Certifications</h2>
          </div>
          <div className="card-body">
            <div className="applicant-meta">
              {profile.certifications.map((item) => (
                <Chip key={item.id}>{item.text}</Chip>
              ))}
            </div>
          </div>
        </section>
      ) : null}

      {profile.licensedStateAbbrs.length > 0 ? (
        <section className="card" style={{ marginTop: 16 }}>
          <div className="card-head">
            <h2>Licensed in</h2>
          </div>
          <div className="card-body">
            <div className="applicant-meta">
              {profile.licensedStateAbbrs.map((abbr) => (
                <Chip key={abbr}>{abbr}</Chip>
              ))}
            </div>
          </div>
        </section>
      ) : null}

      {profile.employment.length === 0 &&
      profile.education.length === 0 &&
      profile.certifications.length === 0 &&
      !profile.resumeSummary ? (
        <div className="card" style={{ marginTop: 16 }}>
          <EmptyState icon="user" title="Nothing else on file yet">
            {name.split(' ')[0]} hasn't added a CV summary or resume details to their profile yet.
          </EmptyState>
        </div>
      ) : null}
    </main>
  )
}
