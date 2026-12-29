import { useEffect } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { Icon } from '../components/Icons'
import { applyMeta } from '../lib/seo'

/**
 * `/facilities/solution-suite` and `/facilities/solution-suite/:slug`: services for facilities,
 * grouped under three headings. Copy and icons are original to this mock site.
 */

interface Solution {
  slug: string
  name: string
  group: 'Locum tenens staffing' | 'Workforce solutions' | 'Technology'
  icon: string
  tagline: string
  /** Optional in-context photo for the detail page — used sparingly, per the design brief (no full-bleed stock imagery). */
  image?: { src: string; alt: string }
  body: string[]
  stats?: { value: string; label: string }[]
  bullets?: string[]
}

const SOLUTIONS: Solution[] = [
  {
    slug: 'physician-staffing',
    name: 'Physician staffing',
    group: 'Locum tenens staffing',
    icon: '/images/solution-suite/physician-placement.svg',
    tagline: 'Get qualified physicians for your medical workforce so a service line never goes dark.',
    body: [
      'Physician shortages leave service lines one resignation away from closing. We keep a pool of credentialed physicians who can start on short notice.',
      'Every request goes to a recruiter who works that specialty, so the first conversation is about coverage, not paperwork.',
    ],
    stats: [
      { value: '257', label: 'Specialties on the board' },
      { value: '50', label: 'States covered' },
    ],
    bullets: [
      'Intake — specialty, timeline and coverage requirements go straight to a specialty-focused recruiter.',
      'Match — facilities are paired with credentialed physicians from a national network.',
      'Credentialing and licensing — licensing, privileging and logistics are handled end to end.',
      'Deployment — the physician arrives prepared and credentialed to begin patient care.',
    ],
  },
  {
    slug: 'consultative-services',
    name: 'Consultative services',
    group: 'Workforce solutions',
    icon: '/images/solution-suite/consultative-services.svg',
    tagline: 'Rethink how care gets delivered, with staffing models built for provider utilization and patient access.',
    body: [
      'Adding another vendor fills a shift without fixing the reason it was empty.',
      'Our advisory team starts with how care is delivered across sites and service lines, finds where the gaps come from, and designs a staffing model around that.',
      'Employed staff, float pools, direct contractors and agencies are planned together, with one view of coverage, time to fill and spend.',
    ],
    bullets: [
      'An assessment of care delivery across settings, teams and service lines.',
      'A care model designed with clinical, operational and leadership priorities agreed first.',
      'A single supplier panel in place of disconnected vendor management.',
      'Dashboards for coverage, time to fill, vendor performance and spend.',
      'Scheduling and credentialing software that enforces the model day to day.',
      'Less reliance on premium staffing over time.',
    ],
  },
  {
    slug: 'advanced-practice-provider-placement',
    name: 'APP placement',
    group: 'Locum tenens staffing',
    icon: '/images/solution-suite/app-placement.svg',
    tagline: 'Strengthen advanced practice provider staffing to improve access, lower cost and add flexibility.',
    body: [
      'Nurse practitioners and physician assistants extend coverage at a lower marginal cost than physician-only staffing, and demand for both has grown sharply. Our APP-focused recruiters place credentialed advanced practice providers into locum tenens and permanent roles nationwide.',
    ],
  },
  {
    slug: 'licensing-and-deployment',
    name: 'Licensing and deployment',
    group: 'Locum tenens staffing',
    icon: '/images/solution-suite/licensing-deployment.svg',
    tagline: 'Everything a clinician needs to be ready for Day One, handled for you.',
    body: [
      'State licensing, privileging, credentialing and travel logistics are the part of a placement a facility never wants to manage itself. Our licensing and deployment team owns the whole checklist so a clinician arrives ready to see patients, not still waiting on paperwork.',
    ],
  },
  {
    slug: 'transition-management',
    name: 'Transition management',
    group: 'Workforce solutions',
    icon: '/images/solution-suite/transition-management.svg',
    tagline: 'Project-based engagements that simplify a complex staffing transition.',
    body: [
      'Moving a service line from outsourced to employed, standing up a new site, or unwinding a vendor relationship all create a coverage risk window. Transition management is a defined, project-based engagement to get through that window without a gap in care.',
    ],
  },
  {
    slug: 'provider-enrollment',
    name: 'Provider enrollment',
    group: 'Workforce solutions',
    icon: '/images/solution-suite/provider-enrollment.svg',
    tagline: 'Maximize reimbursements by optimizing the enrollment process for locum tenens clinicians.',
    body: [
      'Most facilities use locum tenens clinicians to keep up with demand, but a facility that doesn’t enroll every locum clinician with every payer is leaving reimbursement on the table.',
      'Our provider enrollment concierge service ranges from advising an in-house enrollment department to completing and submitting paperwork with top payers directly, with consistent monitoring and follow-up until each application clears.',
    ],
  },
  {
    slug: 'telehealth',
    name: 'Telehealth',
    group: 'Workforce solutions',
    icon: '/images/solution-suite/telehealth.svg',
    tagline: 'Sophisticated, customized telehealth staffing solutions tailored to your workflow.',
    body: [
      'From overnight virtual coverage to a fully remote specialty program, our telehealth team designs and staffs a program around how your organization actually delivers care rather than a one-size-fits-all platform.',
    ],
  },
  {
    slug: 'client-portal',
    name: 'Client portal',
    group: 'Technology',
    icon: '/images/solution-suite/client-portal.svg',
    tagline: 'Unlock operational insight with reporting built for staffing decisions, not just billing.',
    body: [
      'The client portal gives facility teams a live view of active assignments, spend and pipeline — the same numbers our own account teams use — so a staffing conversation starts from shared data instead of a spreadsheet reconciliation.',
    ],
  },
  {
    slug: 'workforce-management-software',
    name: 'Workforce management software',
    group: 'Technology',
    icon: '/images/solution-suite/workforce-management-software.svg',
    tagline: 'Software that simplifies labor management across an entire clinical workforce.',
    body: [
      'Scheduling, credential tracking and shift coverage in one system, so a workforce team is not reconciling three tools to answer "who is covering Thursday nights next month."',
    ],
  },
  {
    slug: 'self-service-job-board',
    name: 'Self-service job board',
    group: 'Technology',
    icon: '/images/solution-suite/self-service-job-board.svg',
    tagline: 'Find and connect with candidates directly, on your own timeline.',
    body: [
      'Facilities that want to run their own search can post directly to the job board and manage applicants without a recruiter in the loop — the same pipeline our recruiting teams use, opened up for self-service.',
    ],
  },
]

const GROUPS: Solution['group'][] = ['Locum tenens staffing', 'Workforce solutions', 'Technology']

function findSolution(slug?: string) {
  return SOLUTIONS.find((s) => s.slug === slug)
}

export function SolutionSuitePage() {
  useEffect(() => {
    applyMeta({
      title: 'Solution Suite for Facilities | LocumTenens',
      description:
        'Staffing, workforce solutions and technology in one connected ecosystem — physician and APP placement, consultative services, licensing, telehealth and more.',
    })
  }, [])

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'Solution suite' }]} />
          <h1>Your strategic partner across the locum tenens lifecycle</h1>
          <p className="lede">
            Staffing, workforce and technology solutions in one connected ecosystem — built to help facilities see
            patients faster, protect revenue and keep care uninterrupted.
          </p>
        </div>
      </div>

      {GROUPS.map((group) => (
        <section className="section" key={group}>
          <div className="container">
            <div className="section-head">
              <h2>{group}</h2>
            </div>
            <div className="solution-tile-grid">
              {SOLUTIONS.filter((s) => s.group === group).map((s) => (
                <Link key={s.slug} to={`/facilities/solution-suite/${s.slug}`} className="solution-tile">
                  <img src={s.icon} alt="" aria-hidden="true" />
                  <b>{s.name}</b>
                  <span>{s.tagline}</span>
                </Link>
              ))}
            </div>
          </div>
        </section>
      ))}

      <section className="section section-tint">
        <div className="container center">
          <h2 style={{ fontSize: 18 }}>Not sure which solution fits?</h2>
          <p className="muted small" style={{ margin: '8px 0 18px' }}>
            Tell us the coverage gap you're trying to close and we'll point you at the right one.
          </p>
          <Link to="/contact" className="btn btn-go btn-lg">
            Talk to us
          </Link>
        </div>
      </section>
    </main>
  )
}

export function SolutionSuiteDetailPage() {
  const { slug } = useParams<{ slug: string }>()
  const solution = findSolution(slug)

  useEffect(() => {
    if (!solution) return
    applyMeta({ title: `${solution.name} | LocumTenens`, description: solution.tagline })
  }, [solution])

  if (!solution) {
    return (
      <main>
        <div className="page-banner">
          <div className="container">
            <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'Solution suite', to: '/facilities/solution-suite' }, { label: 'Not found' }]} />
            <h1>Solution not found</h1>
          </div>
        </div>
        <section className="section">
          <div className="container">
            <Link to="/facilities/solution-suite" className="btn btn-outline">
              Back to the solution suite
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
          <Breadcrumb
            items={[
              { label: 'Home', to: '/' },
              { label: 'Solution suite', to: '/facilities/solution-suite' },
              { label: solution.name },
            ]}
          />
          <div className="row" style={{ marginBottom: 10 }}>
            <img src={solution.icon} alt="" aria-hidden="true" width={34} height={34} />
          </div>
          <h1>{solution.name}</h1>
          <p className="lede">{solution.tagline}</p>
        </div>
      </div>

      <section className="section">
        <div className="container">
          {solution.stats ? (
            <div className="stat-row" style={{ gridTemplateColumns: `repeat(${solution.stats.length}, minmax(0, 1fr))` }}>
              {solution.stats.map((s) => (
                <div className="stat" key={s.label}>
                  <b>{s.value}</b>
                  <span>{s.label}</span>
                </div>
              ))}
            </div>
          ) : null}

          <div className="card card-pad">
            {solution.image ? (
              <img
                className="solution-photo"
                src={solution.image.src}
                alt={solution.image.alt}
                width={560}
                height={362}
                loading="lazy"
              />
            ) : null}

            {solution.body.map((p) => (
              <p key={p}>{p}</p>
            ))}

            {solution.bullets ? (
              <ul className="req-list" style={{ marginTop: 12 }}>
                {solution.bullets.map((b) => (
                  <li key={b}>
                    <Icon name="checkCircle" size={15} />
                    {b}
                  </li>
                ))}
              </ul>
            ) : null}

            <div className="row" style={{ marginTop: 20 }}>
              <Link to="/contact" className="btn btn-go">
                Schedule a consultation
              </Link>
              <Link to="/facilities/solution-suite" className="btn btn-outline">
                See every solution
              </Link>
            </div>
          </div>
        </div>
      </section>
    </main>
  )
}
