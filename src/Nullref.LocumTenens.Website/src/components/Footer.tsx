import { Link } from 'react-router-dom'
import { Logo } from './Header'
import { useLookups } from '../lib/lookups'
import { specialtyPath, statePath } from '../lib/seo'

/**
 * The specialty and location columns link to real, filtered results rather than to article stubs.
 * There are no social links: this is a mock site with no accounts to point at.
 */

export function Footer() {
  const { specialties, states, jobCountForSpecialty, jobCountForState } = useLookups()

  const topSpecialties = specialties
    .map((x) => ({ ...x, count: jobCountForSpecialty(x.id) }))
    .filter((x) => x.count > 0)
    .sort((a, b) => b.count - a.count)
    .slice(0, 6)

  const topStates = states
    .filter((x) => x.isJobLocation)
    .map((x) => ({ ...x, count: jobCountForState(x.id) }))
    .filter((x) => x.count > 0)
    .sort((a, b) => b.count - a.count)
    .slice(0, 6)

  return (
    <footer className="site-footer">
      <div className="container footer-top">
        <div className="footer-grid">
          <div className="footer-brand">
            <Logo light />
            <p>Connecting great clinicians with great healthcare facilities — across 257 specialties and all 50 states.</p>
          </div>

          <nav className="footer-col" aria-label="For clinicians">
            <h3>Clinicians</h3>
            <ul>
              <li><Link to="/jobs">Search jobs</Link></li>
              <li><Link to="/online-experience">Online experience</Link></li>
              <li><Link to="/locum-agency">Find a recruiter</Link></li>
              <li><Link to="/specialties">Browse specialties</Link></li>
              <li><Link to="/professions">Browse professions</Link></li>
              <li><Link to="/locations">Browse by state</Link></li>
              <li><Link to="/pay">Pay data</Link></li>
              <li><Link to="/market">Market data</Link></li>
              <li><Link to="/career-center">Career center</Link></li>
              <li><Link to="/advanced-practitioners">Advanced practitioners</Link></li>
              <li><Link to="/residents">Residents</Link></li>
              <li><Link to="/clinician/register">Create an account</Link></li>
              <li><Link to="/clinician/login">Sign in</Link></li>
            </ul>
          </nav>

          <nav className="footer-col" aria-label="For facilities">
            <h3>Facilities</h3>
            <ul>
              <li><Link to="/employers">How it works</Link></li>
              <li><Link to="/facilities/solution-suite">Solution suite</Link></li>
              <li><Link to="/facilities/solution-suite/physician-staffing">Physician staffing</Link></li>
              <li><Link to="/facilities/solution-suite/consultative-services">Consultative services</Link></li>
              <li><Link to="/facility/register">Post a job</Link></li>
              <li><Link to="/facility/login">Sign in</Link></li>
              <li><Link to="/facilities">Browse facilities</Link></li>
            </ul>
          </nav>

          <nav className="footer-col" aria-label="Company">
            <h3>Company</h3>
            <ul>
              <li><Link to="/about">About us</Link></li>
              <li><Link to="/about-us/senior-leadership">Leadership</Link></li>
              <li><Link to="/about-us/partner-companies">Our companies</Link></li>
              <li><Link to="/about-us/awards-recognition">Awards</Link></li>
              <li><Link to="/news">News</Link></li>
              <li><Link to="/contact">Contact</Link></li>
            </ul>
          </nav>

          <nav className="footer-col" aria-label="Popular specialties">
            <h3>Popular specialties</h3>
            <ul>
              {topSpecialties.map((s) => (
                <li key={s.id}>
                  <Link to={specialtyPath(s)}>{s.name}</Link>
                </li>
              ))}
            </ul>
          </nav>

          <nav className="footer-col" aria-label="Popular locations">
            <h3>Popular states</h3>
            <ul>
              {topStates.map((s) => (
                <li key={s.id}>
                  <Link to={statePath(s)}>{s.name}</Link>
                </li>
              ))}
              <li><Link to="/locations">Browse all states</Link></li>
            </ul>
          </nav>
        </div>
      </div>

      <div className="container">
        <div className="footer-bottom">
          <p>© {new Date().getFullYear()} LocumTenens. All rights reserved.</p>
          <nav className="footer-legal" aria-label="Legal">
            <Link to="/about">About us</Link>
            <Link to="/news">News</Link>
            <Link to="/contact">Contact</Link>
            <Link to="/privacy">Privacy</Link>
            <Link to="/terms">Terms of use</Link>
            <Link to="/sitemap">Sitemap</Link>
            <a href="tel:8005551212">800.555.1212</a>
          </nav>
        </div>
      </div>
    </footer>
  )
}
