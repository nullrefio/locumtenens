import { useEffect } from 'react'
import { Link } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { applyMeta } from '../lib/seo'

/**
 * `/about-us/senior-leadership`, `/about-us/partner-companies` and
 * `/about-us/awards-recognition`. This is a mock site: every person, company and
 * award below is fictional, and the portraits and logos are drawn for it.
 */

interface Leader {
  name: string
  title: string
  photo: string
  bio: string
}

const LEADERS: Leader[] = [
  {
    name: 'Marcus Ellery',
    title: 'President',
    photo: '/images/leadership/marcus-ellery.svg',
    bio: 'Started as a recruiter covering rural emergency departments and went on to run sales, then operations, before being named President in 2019. Brings 22 years in healthcare staffing and sits on the board of a community clinic network.',
  },
  {
    name: 'Priya Raman',
    title: 'Executive Vice President',
    photo: '/images/leadership/priya-raman.svg',
    bio: 'Joined in 2009 after practising as a hospital pharmacist. Built the behavioral health and hospital medicine divisions and now oversees physician staffing, with a focus on keeping the same clinicians returning to the same facilities.',
  },
  {
    name: 'Dana Whitlock',
    title: 'Executive Vice President, Hospital Services',
    photo: '/images/leadership/dana-whitlock.svg',
    bio: 'Began in credentialing in 2006 and moved into account leadership five years later. Leads surgical, anesthesia and radiology teams, and introduced the coverage-planning reviews that facility partners now use each quarter.',
  },
  {
    name: 'Teresa Almonte',
    title: 'Executive Vice President, Enterprise Solutions',
    photo: '/images/leadership/teresa-almonte.svg',
    bio: 'A former health system administrator with 19 years in workforce planning. Responsible for multi-site accounts, vendor consolidation work and the advisory practice.',
  },
  {
    name: 'Graham Oduya',
    title: 'Executive Vice President, Technology',
    photo: '/images/leadership/graham-oduya.svg',
    bio: 'Came from logistics software in 2017 to rebuild how assignments are tracked. Leads product, engineering and data, and is the reason every posting on the board has to state its pay.',
  },
  {
    name: 'Helen Brandt',
    title: 'Executive Vice President, People Operations',
    photo: '/images/leadership/helen-brandt.svg',
    bio: 'Has spent more than 20 years hiring and developing recruiting teams. Oversees talent, training and engagement, and started the mentoring program every new associate joins.',
  },
  {
    name: 'Victor Salcedo',
    title: 'Senior Vice President, Customer Operations',
    photo: '/images/leadership/victor-salcedo.svg',
    bio: 'Joined as a travel coordinator in 2008 and has led each part of operations since. Oversees licensing, credentialing, travel and the after-hours support desk.',
  },
  {
    name: 'Renee Kastner',
    title: 'Senior Vice President, Partnerships',
    photo: '/images/leadership/renee-kastner.svg',
    bio: 'Spent a decade in medical group management before joining in 2015. Manages national facility partnerships and works with rural hospitals on long-term coverage.',
  },
  {
    name: 'Owen Tate',
    title: 'Senior Vice President, Anesthesia',
    photo: '/images/leadership/owen-tate.svg',
    bio: 'Started in finance in 2012 and moved to recruiting two years later. Built the anesthesia team from three people to a full division covering physicians and CRNAs.',
  },
  {
    name: 'Lauren Mbeki',
    title: 'Chief Medical Officer',
    photo: '/images/leadership/lauren-mbeki.svg',
    bio: 'A board-certified internist who worked locum assignments in nine states before moving into leadership. Chairs clinical quality and keeps the company honest about what a shift is really like.',
  },
]

interface Company {
  name: string
  logo: string
  description: string
}

const COMPANIES: Company[] = [
  {
    name: 'NightShift Jobs',
    logo: '/images/companies/nightshift-jobs.svg',
    description: 'A job board for overnight and weekend coverage, from a single shift to a standing rotation.',
  },
  {
    name: 'MindBridge Careers',
    logo: '/images/companies/mindbridge-careers.svg',
    description: 'A free job board covering the mental health professions, from psychiatry to social work.',
  },
  {
    name: 'Rosterly',
    logo: '/images/companies/rosterly.svg',
    description: 'Scheduling and coverage software that helps physician-led groups see gaps before they happen.',
  },
]

const AWARD_BADGES = [
  { src: '/images/awards/clinician-choice-2026.svg', alt: 'Clinician Choice 2026 (fictional award)' },
  { src: '/images/awards/facility-partner-2025.svg', alt: 'Facility Partner 2025 (fictional award)' },
  { src: '/images/awards/great-team-2025.svg', alt: 'Great Team 2025 (fictional award)' },
]

const AWARD_YEARS: { year: string; items: string[] }[] = [
  { year: '2026', items: ['Clinician Choice Award', 'Rural Coverage Recognition'] },
  { year: '2025', items: ['Facility Partner of the Year', 'Great Team Award'] },
  { year: '2024', items: ['Clinician Choice Award', 'Community Service Recognition'] },
  { year: '2023', items: ['Facility Partner of the Year'] },
]

function Shell({ title, lede, crumb, children }: { title: string; lede?: string; crumb: string; children: React.ReactNode }) {
  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'About us', to: '/about' }, { label: crumb }]} />
          <h1>{title}</h1>
          {lede ? <p className="lede">{lede}</p> : null}
        </div>
      </div>
      <section className="section">
        <div className="container">{children}</div>
      </section>
    </main>
  )
}

export function LeadershipPage() {
  useEffect(() => {
    applyMeta({
      title: 'Senior Leadership | LocumTenens',
      description: 'Meet the senior leadership team behind LocumTenens. A mock site: these people are fictional.',
    })
  }, [])

  return (
    <Shell title="Senior leadership" crumb="Senior leadership" lede="The team leading LocumTenens and its partner companies. This is a demonstration site and these people are fictional.">
      <div className="people-grid">
        {LEADERS.map((l) => (
          <div className="person-card" key={l.name}>
            <img src={l.photo} alt={l.name} className="person-photo" loading="lazy" />
            <b>{l.name}</b>
            <span className="person-role">{l.title}</span>
            <p>{l.bio}</p>
          </div>
        ))}
      </div>
    </Shell>
  )
}

export function CompaniesPage() {
  useEffect(() => {
    applyMeta({
      title: 'LocumTenens Companies | LocumTenens',
      description: 'The family of companies working alongside LocumTenens to place clinicians and support facilities.',
    })
  }, [])

  return (
    <Shell
      title="LocumTenens companies"
      crumb="Our companies"
      lede="A collection of companies united by one goal: rewarding locum tenens experiences for clinicians, and the technology, insight and expertise facilities need to expand access to care."
    >
      <div className="logo-strip">
        {COMPANIES.map((c) => (
          <div className="logo-tile" key={c.name}>
            <img src={c.logo} alt={c.name} />
            <p>{c.description}</p>
          </div>
        ))}
      </div>
    </Shell>
  )
}

export function AwardsPage() {
  useEffect(() => {
    applyMeta({
      title: 'Awards & Recognition | LocumTenens',
      description: 'Recognition shown on the LocumTenens demonstration site. The awards are fictional.',
    })
  }, [])

  return (
    <Shell
      title="Awards and recognition"
      crumb="Awards"
      lede="Recognition for service and culture. This is a demonstration site and these awards are fictional."
    >
      <div className="card card-pad" style={{ marginBottom: 24 }}>
        <div className="badge-strip">
          {AWARD_BADGES.map((b) => (
            <img key={b.src} src={b.src} alt={b.alt} />
          ))}
        </div>
      </div>

      <div className="grid grid-2">
        {AWARD_YEARS.map((y) => (
          <div className="card card-pad" key={y.year}>
            <h2 style={{ fontSize: 15, marginBottom: 8 }}>{y.year}</h2>
            <ul className="req-list">
              {y.items.map((i) => (
                <li key={i} style={{ display: 'block' }}>
                  {i}
                </li>
              ))}
            </ul>
          </div>
        ))}
      </div>

      <div className="row" style={{ marginTop: 24, justifyContent: 'center' }}>
        <Link to="/about-us/senior-leadership" className="btn btn-outline">
          Meet our leadership
        </Link>
      </div>
    </Shell>
  )
}
