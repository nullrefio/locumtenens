import { useEffect } from 'react'
import { Link } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { Icon } from '../components/Icons'
import type { IconName } from '../components/Icons'
import { applyMeta, disciplinePath } from '../lib/seo'
import { useLookups } from '../lib/lookups'
import { formatNumber } from '../lib/format'

/**
 * `/online-experience`, `/career-center`, `/advanced-practitioners` and `/residents`: the
 * Clinicians footer column. Every link on these pages stays inside the app and describes something
 * the app really does; `/advanced-practitioners` filters the discipline list to PAs and APRNs.
 */

function Banner({ crumb, title, lede }: { crumb: string; title: string; lede: string }) {
  return (
    <div className="page-banner">
      <div className="container">
        <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: crumb }]} />
        <h1>{title}</h1>
        <p className="lede">{lede}</p>
      </div>
    </div>
  )
}

interface Tile {
  icon: IconName
  title: string
  body: string
  to: string
}

function TileGrid({ tiles }: { tiles: Tile[] }) {
  return (
    <div className="tile-grid">
      {tiles.map((tile) => (
        <Link key={tile.title} to={tile.to} className="tile">
          <span className="tile-icon">
            <Icon name={tile.icon} size={17} />
          </span>
          <b>{tile.title}</b>
          <span>{tile.body}</span>
        </Link>
      ))}
    </div>
  )
}

const EXPERIENCE_TILES: Tile[] = [
  {
    icon: 'briefcase',
    title: 'Applications, interviews and offers',
    body: 'Track every application from submitted to hired in one place — no separate email thread to lose.',
    to: '/clinician/applications',
  },
  {
    icon: 'bookmark',
    title: 'Saved jobs and alerts',
    body: 'Save a posting to come back to, or set an alert so a matching role finds you instead of the other way around.',
    to: '/clinician/saved',
  },
  {
    icon: 'dollar',
    title: 'Pay data',
    body: 'See what a specialty and location actually pays, calculated from live postings rather than a gated survey.',
    to: '/pay',
  },
  {
    icon: 'checkCircle',
    title: 'Credentials and resume',
    body: 'Keep your CV, licenses and certifications current in one profile that every application draws from.',
    to: '/clinician/credentials',
  },
  {
    icon: 'mail',
    title: 'Direct messages',
    body: 'Every application opens a message thread with the facility — no forwarded emails, no intermediary.',
    to: '/clinician/messages',
  },
  {
    icon: 'user',
    title: 'Profile and preferences',
    body: 'Assignment type, length, availability and location — set once, and matching jobs and alerts follow it.',
    to: '/clinician/account',
  },
]

export function OnlineExperiencePage() {
  useEffect(() => {
    applyMeta({
      title: 'The LocumTenens Online Experience | LocumTenens',
      description:
        'A digital dashboard for managing your locum tenens work — applications, interviews, pay data, credentials and messages in one place.',
    })
  }, [])

  return (
    <main>
      <Banner
        crumb="Online experience"
        title="The LocumTenens online experience"
        lede="A digital dashboard for managing your locum tenens work — from your next application to your last credential renewal."
      />

      <section className="section">
        <div className="container">
          <div className="section-head">
            <h2>Everything in one dashboard</h2>
            <p>Sign in and it's all here — no separate portal, no waiting on an emailed spreadsheet.</p>
          </div>
          <TileGrid tiles={EXPERIENCE_TILES} />

          <div className="card card-pad" style={{ marginTop: 24, textAlign: 'center' }}>
            <h2 style={{ fontSize: 18 }}>New here?</h2>
            <p className="muted small" style={{ margin: '8px 0 18px' }}>
              Create a free account and the dashboard is waiting on your first application.
            </p>
            <div className="row" style={{ justifyContent: 'center' }}>
              <Link to="/clinician/register" className="btn btn-go btn-lg">
                Create an account
              </Link>
              <Link to="/clinician/login" className="btn btn-outline btn-lg">
                Sign in
              </Link>
            </div>
          </div>
        </div>
      </section>
    </main>
  )
}

const CAREER_RESOURCES: Tile[] = [
  {
    icon: 'search',
    title: 'Search open jobs',
    body: 'Filter by specialty, credential and location and see pay, dates and facility on every posting.',
    to: '/jobs',
  },
  {
    icon: 'dollar',
    title: 'Pay data',
    body: 'What a specialty and location actually pays, calculated from live postings rather than a gated survey.',
    to: '/pay',
  },
  {
    icon: 'grid',
    title: 'Browse specialties',
    body: 'All 257 specialties, each with its own page of live results rather than a landing page and a search button.',
    to: '/specialties',
  },
  {
    icon: 'users',
    title: 'Find a recruiter',
    body: 'Specialty-focused recruiting teams — meet the team that covers your field.',
    to: '/locum-agency',
  },
]

export function CareerCenterPage() {
  useEffect(() => {
    applyMeta({
      title: 'Career Center | LocumTenens',
      description:
        'Job search, pay data, specialty pages and recruiting teams — the resources a locum tenens clinician actually needs, in one place.',
    })
  }, [])

  return (
    <main>
      <Banner
        crumb="Career center"
        title="Career center"
        lede="The tools clinicians actually use, not another article to scroll past — job search, pay data, specialty pages and a recruiter who knows your field."
      />

      <section className="section">
        <div className="container">
          <TileGrid tiles={CAREER_RESOURCES} />

          <div className="card card-pad" style={{ marginTop: 24 }}>
            <h2 style={{ fontSize: 16, marginBottom: 10 }}>New to locum tenens?</h2>
            <p className="muted small">
              Every posting shows pay, dates, schedule and facility up front, and every application opens a direct
              message thread — so you can size up a role and start a conversation without a recruiter as a
              middleman. If you'd rather have one, <Link to="/locum-agency">find a recruiter</Link> for your
              specialty.
            </p>
          </div>
        </div>
      </section>
    </main>
  )
}

/**
 * The live site's own definition: "Physician Associates/Physician Assistants (PAs) as well as
 * all Advanced Practice Registered Nurses (APRNs), including Clinical Nurse Specialists,
 * Certified Nurse-Midwives and Nurse Anesthetists." Matched here by discipline code against
 * `TaxonomyData.cs`'s seed list.
 */
const ADVANCED_PRACTICE_CODES = ['NP', 'PA', 'CRNA', 'CAA', 'DNP', 'CNM', 'CNS', 'DNAP']

export function AdvancedPractitionersPage() {
  const { disciplines, jobCountForDiscipline } = useLookups()

  useEffect(() => {
    applyMeta({
      title: 'Advanced Practice Professionals | LocumTenens',
      description:
        'Locum tenens and permanent roles for nurse practitioners, physician assistants, CRNAs and every other advanced practice credential — each with its own page of live, filtered openings.',
    })
  }, [])

  const apDisciplines = disciplines.filter((d) => ADVANCED_PRACTICE_CODES.includes(d.code))

  return (
    <main>
      <Banner
        crumb="Advanced practitioners"
        title="Advanced practice professionals"
        lede="Physician assistants and every APRN credential — nurse practitioners, CRNAs, CAAs, DNPs, certified nurse-midwives and clinical nurse specialists — get their own filtered job pages here, not a landing page with a search button."
      />

      <section className="section">
        <div className="container">
          <div className="section-head">
            <h2>Openings by credential</h2>
            <p>Every credential below links straight to its live, open roles.</p>
          </div>
          <div className="tile-grid">
            {apDisciplines.map((discipline) => {
              const count = jobCountForDiscipline(discipline.id)
              return (
                <Link key={discipline.id} to={disciplinePath(discipline)} className="tile">
                  <span className="tile-icon">
                    <Icon name="stethoscope" size={17} />
                  </span>
                  <b>{discipline.longName}</b>
                  <span>{discipline.code} · {count > 0 ? `${formatNumber(count)} open` : 'none open right now'}</span>
                </Link>
              )
            })}
          </div>

          <div className="card card-pad" style={{ marginTop: 24, textAlign: 'center' }}>
            <h2 style={{ fontSize: 18 }}>Don't see your credential?</h2>
            <p className="muted small" style={{ margin: '8px 0 18px' }}>
              Every profession and credential we place is on one page, filterable alongside specialty and location.
            </p>
            <div className="row" style={{ justifyContent: 'center' }}>
              <Link to="/professions" className="btn btn-go btn-lg">
                Browse all professions
              </Link>
              <Link to="/jobs" className="btn btn-outline btn-lg">
                Search all jobs
              </Link>
            </div>
          </div>
        </div>
      </section>
    </main>
  )
}

const RESIDENT_FAQ: { q: string; a: string }[] = [
  {
    q: 'What is locum tenens?',
    a: 'Temporary clinical work — days to months, at a facility that needs coverage — done as an independent contractor rather than a permanent hire.',
  },
  {
    q: 'Why do residents and fellows move into it?',
    a: 'Flexibility over schedule and location, the chance to see how different facilities and patient populations practice before settling into a permanent role, and pay set by the assignment rather than a fixed salary.',
  },
  {
    q: 'Can I start before I finish training?',
    a: "You'll need an active license and, for most assignments, completed residency or fellowship — but there's nothing stopping you from creating an account, browsing openings and talking to a recruiter well before your last day.",
  },
  {
    q: 'Do I need an agency, or can I do this myself?',
    a: 'Both work. The job board is free and self-service — search, apply, message the facility directly. A specialty-focused recruiter is there if you would rather have someone who knows your field handle the search.',
  },
]

export function ResidentsPage() {
  useEffect(() => {
    applyMeta({
      title: 'Resident & Fellow Resources | LocumTenens',
      description:
        'What locum tenens is, why residents and fellows move into it, and how to search for your first assignment — plus a recruiter and a career center for the rest.',
    })
  }, [])

  return (
    <main>
      <Banner
        crumb="Residents"
        title="Resident and fellow resources"
        lede="Finishing training and weighing locum tenens for the first time? Here's what it is, why clinicians choose it, and how to look at real openings."
      />

      <section className="section">
        <div className="container">
          <div className="card card-pad">
            <h2 style={{ fontSize: 16, marginBottom: 12 }}>Frequently asked</h2>
            <div className="stack" style={{ gap: 16 }}>
              {RESIDENT_FAQ.map((item) => (
                <div key={item.q}>
                  <b style={{ display: 'block', marginBottom: 4 }}>{item.q}</b>
                  <p className="muted small">{item.a}</p>
                </div>
              ))}
            </div>
          </div>

          <div className="card card-pad" style={{ marginTop: 24, textAlign: 'center' }}>
            <h2 style={{ fontSize: 18 }}>Ready to look?</h2>
            <p className="muted small" style={{ margin: '8px 0 18px' }}>
              Browse open roles, or talk to a recruiter who works your specialty.
            </p>
            <div className="row" style={{ justifyContent: 'center' }}>
              <Link to="/jobs" className="btn btn-go btn-lg">
                Search jobs
              </Link>
              <Link to="/locum-agency" className="btn btn-outline btn-lg">
                Find a recruiter
              </Link>
              <Link to="/career-center" className="btn btn-outline btn-lg">
                Career center
              </Link>
            </div>
          </div>
        </div>
      </section>
    </main>
  )
}
