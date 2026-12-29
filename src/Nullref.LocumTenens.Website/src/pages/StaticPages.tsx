import { useEffect } from 'react'
import { Link } from 'react-router-dom'
import { Breadcrumb } from '../components/Breadcrumb'
import { Icon } from '../components/Icons'
import { useLookups } from '../lib/lookups'
import { formatNumber } from '../lib/format'
import { applyMeta, disciplinePath, specialtyPath, statePath } from '../lib/seo'

/**
 * About, contact, facility information, the sample legal pages and a navigable sitemap.
 */

function Shell({
  title,
  lede,
  crumb,
  children,
}: {
  title: string
  lede?: string
  crumb: string
  children: React.ReactNode
}) {
  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: crumb }]} />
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

export function AboutPage() {
  useEffect(() => {
    applyMeta({
      title: 'About Us | LocumTenens',
      description:
        'LocumTenens connects clinicians with the healthcare facilities hiring them, across 257 specialties and all 50 states.',
    })
  }, [])

  return (
    <Shell
      title="About LocumTenens"
      crumb="About us"
      lede="Connecting great clinicians with great healthcare facilities."
    >
      <div className="card card-pad">
        <p>
          We place physicians, nurse practitioners, physician assistants, CRNAs and every other credential in the
          directory into locum tenens and permanent roles at hospitals, health systems and clinics across the country.
        </p>
        <p>
          The platform is built around a simple idea: a clinician should be able to see what a job pays, when it runs
          and who it is with <em>before</em> speaking to anyone, and a facility should be able to see who applied and
          move them forward without a spreadsheet. Everything else follows from those two.
        </p>
        <h2 style={{ fontSize: 16, margin: '24px 0 10px' }}>What we do differently</h2>
        <ul className="req-list">
          {[
            'Pay, dates, schedule and facility on every posting — no "competitive compensation".',
            'Every specialty and every credential has its own page of live results, not a landing page with a search button.',
            'Applications open a direct message thread with the facility. No forwarded CVs.',
            'Pay data calculated from live postings rather than a gated survey.',
            'Supply data from the public NPI registry beside the pay, so you can see how thin or deep a market is. Counts are NPI holders, each dated.',
            'An optional NPI check for clinicians, shown to facilities as a status only. An outage is never reported as a mismatch.',
          ].map((line) => (
            <li key={line}>
              <Icon name="checkCircle" size={15} />
              {line}
            </li>
          ))}
        </ul>
      </div>
    </Shell>
  )
}

export function ContactPage() {
  useEffect(() => {
    applyMeta({
      title: 'Contact Us | LocumTenens',
      description: 'Get in touch with the LocumTenens team.',
    })
  }, [])

  return (
    <Shell title="Contact us" crumb="Contact" lede="We answer within one business day.">
      <div className="grid grid-2">
        <div className="card card-pad">
          <span className="tile-icon">
            <Icon name="stethoscope" size={17} />
          </span>
          <h2 style={{ fontSize: 16 }}>Clinicians</h2>
          <p className="small muted">
            Questions about an assignment, an application or your licensing timeline.
          </p>
          <ul className="side-list" style={{ marginTop: 12 }}>
            <li>
              <span className="k">Phone</span>
              <span className="v">
                <a href="tel:8005551212">800.555.1212</a>
              </span>
            </li>
            <li>
              <span className="k">Email</span>
              <span className="v">
                <a href="mailto:clinicians@locumtenens.example">clinicians@locumtenens.example</a>
              </span>
            </li>
          </ul>
        </div>

        <div className="card card-pad">
          <span className="tile-icon">
            <Icon name="building" size={17} />
          </span>
          <h2 style={{ fontSize: 16 }}>Facilities</h2>
          <p className="small muted">Posting a role, coverage planning, or help with your pipeline.</p>
          <ul className="side-list" style={{ marginTop: 12 }}>
            <li>
              <span className="k">Phone</span>
              <span className="v">
                <a href="tel:8005551212">800.555.1212</a>
              </span>
            </li>
            <li>
              <span className="k">Email</span>
              <span className="v">
                <a href="mailto:facilities@locumtenens.example">facilities@locumtenens.example</a>
              </span>
            </li>
          </ul>
          <Link to="/facility/register" className="btn btn-go btn-block" style={{ marginTop: 16 }}>
            Post a job
          </Link>
        </div>
      </div>
    </Shell>
  )
}

export function EmployersPage() {
  useEffect(() => {
    applyMeta({
      title: 'For Facilities | LocumTenens',
      description:
        'Post locum tenens and permanent roles, see who applied with license status on the card, and move candidates through a five-stage pipeline.',
    })
  }, [])

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'For facilities' }]} />
          <h1>Post a job. See who applied. Move them through.</h1>
          <p className="lede">
            A working applicant pipeline, not an inbox full of forwarded CVs. Free to post; you talk to candidates
            directly.
          </p>
        </div>
      </div>

      <section className="section">
        <div className="container">
          <div className="tile-grid">
            {[
              {
                icon: 'briefcase' as const,
                title: 'Post in about two minutes',
                body: 'Specialty, credential, dates, pay and schedule. The posting appears on the specialty and state pages immediately.',
              },
              {
                icon: 'users' as const,
                title: 'Triage from the card',
                body: 'Every applicant shows their credential, specialty, years of experience, and whether they are already licensed in your state.',
              },
              {
                icon: 'grid' as const,
                title: 'Five stages, not eight',
                body: 'New, Reviewed, Interviewing, Offer, Hired. Private notes survive a stage change; archiving keeps the stage it reached.',
              },
              {
                icon: 'mail' as const,
                title: 'Talk directly',
                body: 'Every application opens a message thread with the applicant. No intermediary, no forwarded email chains.',
              },
              {
                icon: 'users' as const,
                title: 'See the NPI check',
                body: 'Clinicians can check their NPI and last name against the public NPI registry. You see a status only: matched, not matched or not checked. It confirms the NPI exists and carries that surname; it is not a license or credential verification.',
              },
              {
                icon: 'briefcase' as const,
                title: 'See the supply behind your search',
                body: 'The pay pages show how many NPI-registered clinicians a specialty has per 100,000 people in each state against the country, beside the postings on this site. Counts are clinicians with an NPI, not total headcount.',
              },
            ].map((item) => (
              <div key={item.title} className="tile" style={{ cursor: 'default' }}>
                <span className="tile-icon">
                  <Icon name={item.icon} size={17} />
                </span>
                <b>{item.title}</b>
                <span>{item.body}</span>
              </div>
            ))}
          </div>

          <div className="card card-pad" style={{ marginTop: 24, textAlign: 'center' }}>
            <h2 style={{ fontSize: 18 }}>Ready to post?</h2>
            <p className="muted small" style={{ margin: '8px 0 18px' }}>
              Create a facility account and your first posting goes live the same day.
            </p>
            <div className="row" style={{ justifyContent: 'center' }}>
              <Link to="/facility/register" className="btn btn-go btn-lg">
                Create a facility account
              </Link>
              <Link to="/facility/login" className="btn btn-outline btn-lg">
                Sign in
              </Link>
            </div>
          </div>
        </div>
      </section>
    </main>
  )
}

export function PrivacyPage() {
  useEffect(() => {
    applyMeta({ title: 'Privacy Policy | LocumTenens', description: 'How LocumTenens handles your data.' })
  }, [])

  return (
    <Shell title="Privacy policy" crumb="Privacy" lede="Last updated November 1, 2026.">
      <div className="card card-pad">
        <p>
          LocumTenens ("we," "us"), a demonstration site, provides temporary and permanent placement services
          for healthcare professionals. This policy explains what personal information we collect, how we use it,
          who we share it with, and the choices and rights available to you.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Information we collect</h2>
        <p>
          We collect information you provide directly &mdash; through job applications, career searches, account
          registration, online forms, and direct communications with our team &mdash; as well as information
          generated through the recruiting relationship, such as a facility's staffing needs and postings. We also
          collect information from marketing campaigns, social media interactions, and through cookies and similar
          automated tracking technologies when you use the site.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>How we use your information</h2>
        <p>
          We use the information we collect to facilitate staffing placements, respond to inquiries, improve our
          services, conduct marketing, and comply with applicable legal requirements. We do not sell your personal
          information to third parties.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Who we share information with</h2>
        <p>
          We may share information with healthcare facility clients (for example, to present a candidate's profile
          for an open role), with service providers who support our operations, with affiliated companies, and with
          regulators or government agencies when required by law.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>NPI registry checks</h2>
        <p>
          If you add your NPI number to your profile, we may check it against the public NPI registry (npidata.cc).
          That check sends only your NPI number and last name, from our servers and never from your browser, and
          returns whether they match. Facilities that view your application see the result as a status (matched, not
          matched or not checked) and nothing else from the registry. If the registry also reports that you appear on
          an exclusion list, we tell you once and do not store it or show it to facilities. We repeat the check about
          every 30 days. If the registry is unreachable we leave your status unchanged; an outage is never recorded
          as a mismatch. Market figures on our pay pages are public aggregate data and involve no personal
          information.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Cookies</h2>
        <p>
          The site uses four categories of cookies: strictly necessary cookies required for the site to operate,
          analytical cookies that help us understand site performance, functionality cookies that remember your
          preferences, and targeting cookies used for advertising purposes.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Your privacy rights</h2>
        <p>
          If you live in a state with a comprehensive privacy law &mdash; including California, Virginia, Colorado,
          and others &mdash; you may have the right to request access to, deletion of, or a limit on our use of your
          personal information. We will not discriminate against you for exercising these rights.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Security</h2>
        <p>
          We maintain commercially reasonable security safeguards designed to protect your personal information,
          though no system can be guaranteed completely secure.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Contact us</h2>
        <p>
          Questions or concerns about this policy can be sent to{' '}
          <a href="mailto:customerservice@locumtenens.example">customerservice@locumtenens.example</a>.
        </p>
      </div>
    </Shell>
  )
}

export function TermsPage() {
  useEffect(() => {
    applyMeta({ title: 'Terms of Use | LocumTenens', description: 'Terms governing use of LocumTenens.' })
  }, [])

  return (
    <Shell title="Terms of use" crumb="Terms of use" lede="Effective April 27, 2026.">
      <div className="card card-pad">
        <p>
          These Terms and Conditions govern your use of www.locumtenens.cc, a demonstration site. By
          using the site you agree to these Terms and our Privacy Policy, which is incorporated by reference. If you
          do not agree, please do not use the site.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>About the site</h2>
        <p>
          The site provides information about locum tenens staffing and healthcare workforce solutions for
          informational purposes only. It does not constitute medical, legal or professional advice and does not
          guarantee employment placement.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Eligibility and accounts</h2>
        <p>
          You must be at least 18 years old and have the legal authority to enter into these Terms. If you use the
          site on behalf of an organization, you confirm you are authorized to bind it. Account features require
          accurate and current information, and you are responsible for safeguarding your password and for all
          activity on your account. We may disable an account at our discretion.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Acceptable use</h2>
        <p>
          You agree to use the site lawfully. You may not violate applicable laws, transmit spam, impersonate
          another person, restrict others' access to the site, attempt unauthorized access to our systems, or use
          automated tools to access the site without our permission.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Intellectual property</h2>
        <p>
          The site's content, features and functionality are owned by LocumTenens or its licensors and are
          protected by copyright, trademark and other laws. We grant you a limited, non-exclusive, non-transferable,
          revocable license to access and use the site for personal, non-commercial purposes. Reproducing or
          distributing site content requires our prior written consent.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Postings and applications</h2>
        <p>
          Facilities are responsible for the accuracy of their postings, including compensation, dates and
          requirements; postings that misrepresent a role may be removed. Clinicians are responsible for the
          accuracy of their profile and licensure claims. A clinician may withdraw an application at any time, and a
          withdrawn application cannot be advanced by the facility.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Content you submit</h2>
        <p>
          Any content you submit to the site grants us a non-exclusive, royalty-free, fully paid-up license to use,
          reproduce, modify, publish, adapt, distribute and display it. You warrant that you own or have the rights
          to any content you submit and that it does not violate any third party's rights.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Third-party links</h2>
        <p>
          The site may link to third-party websites for your convenience; we do not endorse them and are not
          responsible for any damage or loss arising from your use of or reliance on their content, goods or
          services.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Disclaimers and limitation of liability</h2>
        <p>
          The site and its content are provided "as is" and "as available," without warranties of any kind, and we
          do not guarantee uninterrupted, error-free or secure service. To the fullest extent permitted by law,
          LocumTenens and its affiliates, officers, directors, employees and agents will not be liable for any
          indirect, incidental, special, consequential or punitive damages arising from your use of the site.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Governing law</h2>
        <p>
          This is a demonstration site. No service is offered through it and these sample terms create no
          contract.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Changes to these terms</h2>
        <p>
          We may modify these Terms at our discretion. We will provide notice of material changes on the homepage or
          by updating the effective date above. Continuing to use the site after a revision constitutes acceptance
          of the updated Terms.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Text messaging</h2>
        <p>
          If you opt in to marketing text messages, message and data rates may apply and frequency varies. Consent
          to receive marketing texts is not required to use LocumTenens's services. Text STOP to 55555 to opt
          out at any time; text HELP to 55555, or call <a href="tel:8005551212">800.555.1212</a>, for assistance.
        </p>

        <h2 style={{ fontSize: 16, margin: '20px 0 8px' }}>Contact</h2>
        <p>
          Questions about these Terms, including intellectual property concerns, can be sent to{' '}
          <a href="mailto:customerservice@locumtenens.example">customerservice@locumtenens.example</a>.
        </p>
      </div>
    </Shell>
  )
}

export function SitemapPage() {
  const { specialties, disciplines, states, jobCountForSpecialty } = useLookups()

  useEffect(() => {
    applyMeta({ title: 'Sitemap | LocumTenens', description: 'Every section of LocumTenens.' })
  }, [])

  const topSpecialties = [...specialties]
    .map((x) => ({ ...x, count: jobCountForSpecialty(x.id) }))
    .sort((a, b) => b.count - a.count)
    .slice(0, 30)

  return (
    <Shell title="Sitemap" crumb="Sitemap">
      <div className="stack" style={{ gap: 16 }}>
        <div className="card card-pad">
          <h2 style={{ fontSize: 15, marginBottom: 10 }}>Main sections</h2>
          <div className="dir-grid">
            <Link to="/">
              <span>Home</span>
            </Link>
            <Link to="/jobs">
              <span>Search jobs</span>
            </Link>
            <Link to="/specialties">
              <span>All specialties</span>
            </Link>
            <Link to="/professions">
              <span>All professions</span>
            </Link>
            <Link to="/locations">
              <span>All locations</span>
            </Link>
            <Link to="/facilities">
              <span>Facilities hiring</span>
            </Link>
            <Link to="/pay">
              <span>Pay data</span>
            </Link>
            <Link to="/news">
              <span>News</span>
            </Link>
            <Link to="/employers">
              <span>For facilities</span>
            </Link>
            <Link to="/walkthrough">
              <span>Platform walkthrough</span>
            </Link>
            <Link to="/about">
              <span>About us</span>
            </Link>
            <Link to="/contact">
              <span>Contact</span>
            </Link>
            <Link to="/privacy">
              <span>Privacy</span>
            </Link>
            <Link to="/terms">
              <span>Terms of use</span>
            </Link>
          </div>
        </div>

        <div className="card card-pad">
          <h2 style={{ fontSize: 15, marginBottom: 10 }}>Professions</h2>
          <div className="dir-grid">
            {disciplines.map((discipline) => (
              <Link key={discipline.id} to={disciplinePath(discipline)}>
                <span>{discipline.longName}</span>
              </Link>
            ))}
          </div>
        </div>

        <div className="card card-pad">
          <h2 style={{ fontSize: 15, marginBottom: 10 }}>Busiest specialties</h2>
          <div className="dir-grid">
            {topSpecialties.map((specialty) => (
              <Link key={specialty.id} to={specialtyPath(specialty)}>
                <span>{specialty.name}</span>
                <span className="n">{formatNumber(specialty.count)}</span>
              </Link>
            ))}
          </div>
          <p className="tiny faint" style={{ marginTop: 12 }}>
            <Link to="/specialties">All {formatNumber(specialties.length)} specialties →</Link>
          </p>
        </div>

        <div className="card card-pad">
          <h2 style={{ fontSize: 15, marginBottom: 10 }}>States</h2>
          <div className="dir-grid">
            {states
              .filter((x) => x.isJobLocation)
              .map((state) => (
                <Link key={state.id} to={statePath(state)}>
                  <span>{state.name}</span>
                </Link>
              ))}
          </div>
        </div>
      </div>
    </Shell>
  )
}
