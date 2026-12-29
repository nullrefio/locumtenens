import { useEffect } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { Icon } from '../components/Icons'
import { applyMeta } from '../lib/seo'

/**
 * `/locum-agency` and `/locum-agency/:team`: specialty recruiting teams. The one named recruiter is
 * fictional, with a drawn portrait.
 */

interface Team {
  slug: string
  name: string
  summary: string
  coverage: string[]
  person?: { name: string; title: string; photo: string; bio: string }
}

const TEAMS: Team[] = [
  {
    slug: 'emergency-medicine',
    name: 'Emergency Medicine',
    summary:
      'A full-service recruiting team focused on Emergency Medicine, Pediatric Emergency Medicine, Urgent Care and Occupational Medicine — built to cover a service line that cannot run short.',
    coverage: ['Emergency Medicine', 'Pediatric Emergency Medicine', 'Urgent Care', 'Occupational Medicine'],
    person: {
      name: 'Casey Morrow, MHA',
      title: 'Director of Emergency Medicine & Urgent Care Staffing',
      photo: '/images/team/casey-morrow.svg',
      bio: 'Casey joined in 2016 after a decade in hospital operations and leads the team responsible for keeping client emergency departments covered. Casey is fictional, like everyone on this demonstration site.',
    },
  },
  {
    slug: 'hospital-medicine',
    name: 'Hospital Medicine',
    summary:
      'Specialists in Hospital Medicine, Pediatric Hospital Medicine, Critical Care, Intensive Care and Pulmonology, placing hospitalists into assignments across the country.',
    coverage: ['Hospital Medicine', 'Pediatric Hospital Medicine', 'Critical Care', 'Intensive Care', 'Pulmonology'],
  },
  {
    slug: 'primary-care',
    name: 'Primary Care',
    summary:
      'A dedicated team for Family Medicine, Internal Medicine and Pediatrics, matching primary care physicians and advanced practitioners with practices and clinics that need continuous coverage.',
    coverage: ['Family Medicine', 'Internal Medicine', 'Pediatrics'],
  },
  {
    slug: 'psychiatry',
    name: 'Behavioral Health',
    summary:
      'Recruiters focused on Psychiatry and the wider behavioral health workforce, at a time when demand for mental health coverage is outpacing supply nearly everywhere.',
    coverage: ['Psychiatry', 'Child & Adolescent Psychiatry', 'Addiction Medicine'],
  },
  {
    slug: 'anesthesiology',
    name: 'Anesthesiology',
    summary: 'A specialty team covering Anesthesiology and CRNA staffing for surgical centers, hospitals and pain clinics.',
    coverage: ['Anesthesiology', 'CRNA', 'Pain Management'],
  },
  {
    slug: 'radiology',
    name: 'Radiology',
    summary: 'Diagnostic and interventional Radiology coverage, including teleradiology arrangements for round-the-clock reads.',
    coverage: ['Diagnostic Radiology', 'Interventional Radiology', 'Teleradiology'],
  },
  {
    slug: 'surgery',
    name: 'Surgery',
    summary: 'General and subspecialty Surgery recruiting, from a single locum case to a multi-month coverage gap.',
    coverage: ['General Surgery', 'Orthopedic Surgery', 'Surgical Subspecialties'],
  },
  {
    slug: 'obgyn',
    name: "Women's Health",
    summary: "OB/GYN and women's health staffing for labor & delivery units and outpatient practices that cannot go dark.",
    coverage: ['Obstetrics & Gynecology', 'Maternal-Fetal Medicine'],
  },
]

function findTeam(slug?: string) {
  return TEAMS.find((t) => t.slug === slug)
}

export function LocumAgencyPage() {
  useEffect(() => {
    applyMeta({
      title: 'Find a Recruiter | LocumTenens',
      description:
        'Full-service locum tenens recruiting, organized by specialty. Meet the teams behind our placements and find the one that covers your field.',
    })
  }, [])

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'Find a recruiter' }]} />
          <h1>Full-service locum tenens recruiting</h1>
          <p className="lede">
            Alongside the free self-service job board, we run specialty-focused recruiting teams for physicians,
            advanced practice providers, psychologists and social workers. Recruiters stay within one field long
            enough to know it — the facilities that need coverage and the clinicians who can fill it.
          </p>
        </div>
      </div>

      <section className="section">
        <div className="container">
          <div className="section-head">
            <h2>Recruiting teams by specialty</h2>
            <p>Every team below runs its own pipeline of credentialed, ready-to-deploy clinicians.</p>
          </div>
          <div className="tile-grid" style={{ gridTemplateColumns: 'repeat(4, minmax(0, 1fr))' }}>
            {TEAMS.map((team) => (
              <Link key={team.slug} to={`/locum-agency/${team.slug}`} className="tile">
                <span className="tile-icon">
                  <Icon name="users" size={17} />
                </span>
                <b>{team.name}</b>
                <span>{team.coverage.slice(0, 2).join(', ')}</span>
              </Link>
            ))}
          </div>

          <div className="card card-pad" style={{ marginTop: 24, textAlign: 'center' }}>
            <h2 style={{ fontSize: 18 }}>Don't see your specialty?</h2>
            <p className="muted small" style={{ margin: '8px 0 18px' }}>
              We recruit across 257 specialties. Search open roles directly, or tell us what you need.
            </p>
            <div className="row" style={{ justifyContent: 'center' }}>
              <Link to="/jobs" className="btn btn-go btn-lg">
                Search jobs
              </Link>
              <Link to="/contact" className="btn btn-outline btn-lg">
                Contact us
              </Link>
            </div>
          </div>
        </div>
      </section>
    </main>
  )
}

export function LocumAgencyTeamPage() {
  const { team: slug } = useParams<{ team: string }>()
  const team = findTeam(slug)

  useEffect(() => {
    if (!team) return
    applyMeta({
      title: `${team.name} Staffing & Recruiting | LocumTenens`,
      description: team.summary,
    })
  }, [team])

  if (!team) {
    return (
      <main>
        <div className="page-banner">
          <div className="container">
            <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'Find a recruiter', to: '/locum-agency' }, { label: 'Not found' }]} />
            <h1>Team not found</h1>
            <p className="lede">
              We don't have a dedicated page for that team yet. Browse every recruiting team or search jobs directly.
            </p>
          </div>
        </div>
        <section className="section">
          <div className="container container-narrow">
            <Link to="/locum-agency" className="btn btn-outline">
              Back to all teams
            </Link>
          </div>
        </section>
      </main>
    )
  }

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'Find a recruiter', to: '/locum-agency' }, { label: team.name }]} />
          <h1>{team.name} staffing and recruiting</h1>
          <p className="lede">{team.summary}</p>
        </div>
      </div>

      <section className="section">
        <div className="container">
          <div className={team.person ? 'grid grid-2' : undefined}>
            <div className="card card-pad">
              <h2 style={{ fontSize: 16, marginBottom: 10 }}>Specialty coverage</h2>
              <ul className="req-list">
                {team.coverage.map((c) => (
                  <li key={c}>
                    <Icon name="checkCircle" size={15} />
                    {c}
                  </li>
                ))}
              </ul>
              <div className="row" style={{ marginTop: 18 }}>
                <Link to="/jobs" className="btn btn-go">
                  Search {team.name} jobs
                </Link>
                <Link to="/contact" className="btn btn-outline">
                  Talk to a recruiter
                </Link>
              </div>
            </div>

            {team.person ? (
              <div className="person-card">
                <img src={team.person.photo} alt={team.person.name} className="person-photo" loading="lazy" />
                <b>{team.person.name}</b>
                <span className="person-role">{team.person.title}</span>
                <p>{team.person.bio}</p>
              </div>
            ) : null}
          </div>
        </div>
      </section>
    </main>
  )
}
