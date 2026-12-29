import { useEffect, useRef, useState } from 'react'
import { Link, NavLink, useLocation, useNavigate } from 'react-router-dom'
import { Icon } from './Icons'
import { useAuth, HOME_PATH } from '../auth/auth'
import { canAccessAdmin } from '../lib/api'
import { useTheme } from '../lib/theme'
import { useLookups } from '../lib/lookups'
import { disciplinePath, specialtyPath, statePath } from '../lib/seo'
import { formatNumber, initials } from '../lib/format'

export function Logo({ light = false }: { light?: boolean }) {
  return (
    <Link to="/" className="logo" aria-label="LocumTenens home">
      <svg width="28" height="28" viewBox="0 0 32 32" aria-hidden="true">
        {/* A map pin holding a medical cross. `light` adds a ring so it reads on the dark footer. */}
        <rect width="32" height="32" rx="9" fill="#4338ca" stroke={light ? 'rgba(255,255,255,0.5)' : 'none'} />
        <path fill="#fff" d="M16 5.5c-5 0-9 3.9-9 8.8 0 6.2 9 12.2 9 12.2s9-6 9-12.2c0-4.9-4-8.8-9-8.8z" />
        <path fill="#f59e0b" d="M14.4 9.5h3.2v3.3h3.3V16h-3.3v3.3h-3.2V16h-3.3v-3.2h3.3z" />
      </svg>
      <span className="logo-word">
        Locum<em>Tenens</em>
      </span>
    </Link>
  )
}

/**
 * The specialty and profession menus.
 *
 * A content stub with a generic "Search jobs"
 * button would forget which specialty you came from, so the menu shows live counts and every entry links straight to
 * filtered results — the click-through is gone, and a link that would lead to an
 * empty page is not shown at all.
 */
function NavMenu({
  label,
  wide,
  children,
}: {
  label: string
  wide?: boolean
  children: (close: () => void) => React.ReactNode
}) {
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)
  const location = useLocation()

  useEffect(() => setOpen(false), [location.pathname, location.search])

  useEffect(() => {
    if (!open) return
    const onDown = (event: MouseEvent) => {
      if (ref.current && !ref.current.contains(event.target as Node)) setOpen(false)
    }
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setOpen(false)
    }
    document.addEventListener('mousedown', onDown)
    document.addEventListener('keydown', onKey)
    return () => {
      document.removeEventListener('mousedown', onDown)
      document.removeEventListener('keydown', onKey)
    }
  }, [open])

  return (
    <div className="nav-menu" ref={ref}>
      <button
        type="button"
        className={`nav-link${open ? ' active' : ''}`}
        aria-expanded={open}
        aria-haspopup="true"
        onClick={() => setOpen((v) => !v)}
      >
        {label}
        <Icon name="chevronDown" size={14} />
      </button>
      {open ? (
        <div className={`nav-panel${wide ? ' nav-panel-wide' : ''}`}>{children(() => setOpen(false))}</div>
      ) : null}
    </div>
  )
}

function SpecialtyMenu() {
  const { specialties, jobCountForSpecialty } = useLookups()

  // The featured subset, ordered by live volume. All 257 remain reachable from the
  // directory link at the foot of the panel — a menu with 257 entries is not a menu.
  // Zero-count entries are dropped, not grayed out. A navigation link that leads
  // to an empty results page is the exact failure this rebuild exists to remove.
  const top = specialties
    .filter((x) => x.isFeatured)
    .map((x) => ({ ...x, count: jobCountForSpecialty(x.id) }))
    .filter((x) => x.count > 0)
    .sort((a, b) => b.count - a.count)
    .slice(0, 24)

  return (
    <NavMenu label="Specialties" wide>
      {(close) => (
        <>
          <div className="nav-panel-cols">
            {top.map((specialty) => (
              <Link key={specialty.id} to={specialtyPath(specialty)} onClick={close}>
                <span>{specialty.name}</span>
                <span className="n">{formatNumber(specialty.count)}</span>
              </Link>
            ))}
          </div>
          <div className="nav-panel-foot">
            <span className="tiny muted">{formatNumber(specialties.length)} specialties in total</span>
            <Link to="/specialties" onClick={close} className="small strong">
              Browse all specialties <Icon name="arrowRight" size={13} />
            </Link>
          </div>
        </>
      )}
    </NavMenu>
  )
}

function ProfessionMenu() {
  const { disciplines, jobCountForDiscipline } = useLookups()
  const featured = disciplines
    .filter((x) => x.isFeatured)
    .map((x) => ({ ...x, count: jobCountForDiscipline(x.id) }))
    .filter((x) => x.count > 0)

  return (
    <NavMenu label="Professions">
      {(close) => (
        <>
          <div className="nav-panel-cols">
            {featured.map((discipline) => (
              <Link key={discipline.id} to={disciplinePath(discipline)} onClick={close}>
                <span>{discipline.longName}</span>
                <span className="n">{formatNumber(discipline.count)}</span>
              </Link>
            ))}
          </div>
          <div className="nav-panel-foot">
            <span className="tiny muted">{formatNumber(disciplines.length)} credentials accepted</span>
            <Link to="/professions" onClick={close} className="small strong">
              All professions <Icon name="arrowRight" size={13} />
            </Link>
          </div>
        </>
      )}
    </NavMenu>
  )
}

function LocationMenu() {
  const { states, jobCountForState } = useLookups()
  const top = states
    .filter((x) => x.isJobLocation)
    .map((x) => ({ ...x, count: jobCountForState(x.id) }))
    .filter((x) => x.count > 0)
    .sort((a, b) => b.count - a.count)
    .slice(0, 21)

  return (
    <NavMenu label="Locations" wide>
      {(close) => (
        <>
          <div className="nav-panel-cols">
            {top.map((state) => (
              <Link key={state.id} to={statePath(state)} onClick={close}>
                <span>{state.name}</span>
                <span className="n">{formatNumber(state.count)}</span>
              </Link>
            ))}
          </div>
          <div className="nav-panel-foot">
            <span className="tiny muted">All 50 states, D.C. and the territories</span>
            <Link to="/locations" onClick={close} className="small strong">
              Browse every location <Icon name="arrowRight" size={13} />
            </Link>
          </div>
        </>
      )}
    </NavMenu>
  )
}

function AccountMenu() {
  const { session, signOut } = useAuth()
  const navigate = useNavigate()
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)
  const location = useLocation()

  useEffect(() => setOpen(false), [location.pathname])

  useEffect(() => {
    if (!open) return
    const onDown = (event: MouseEvent) => {
      if (ref.current && !ref.current.contains(event.target as Node)) setOpen(false)
    }
    document.addEventListener('mousedown', onDown)
    return () => document.removeEventListener('mousedown', onDown)
  }, [open])

  if (!session) return null

  const isClinician = session.userType === 'clinician'
  const home = HOME_PATH[session.userType]

  return (
    <div className="menu-wrap" ref={ref}>
      <button
        type="button"
        className="avatar"
        aria-haspopup="menu"
        aria-expanded={open}
        aria-label="Account menu"
        onClick={() => setOpen((v) => !v)}
      >
        {initials(session.displayName || '?')}
      </button>
      {open ? (
        <div className="menu" role="menu">
          <div className="menu-label">{session.displayName}</div>
          <Link to={home} role="menuitem">
            <Icon name="grid" size={15} /> Dashboard
          </Link>
          {isClinician ? (
            <>
              <Link to="/clinician/applications" role="menuitem">
                <Icon name="briefcase" size={15} /> My applications
              </Link>
              <Link to="/clinician/saved" role="menuitem">
                <Icon name="bookmark" size={15} /> Saved jobs
              </Link>
              <Link to="/clinician/alerts" role="menuitem">
                <Icon name="bell" size={15} /> Job alerts
              </Link>
              <Link to="/clinician/messages" role="menuitem">
                <Icon name="mail" size={15} /> Messages
              </Link>
              <div className="menu-sep" />
              <Link to="/clinician/account" role="menuitem">
                <Icon name="user" size={15} /> Profile
              </Link>
            </>
          ) : (
            <>
              <Link to="/facility/applications" role="menuitem">
                <Icon name="users" size={15} /> Applicants
              </Link>
              <Link to="/facility/jobs" role="menuitem">
                <Icon name="briefcase" size={15} /> My postings
              </Link>
              <Link to="/facility/messages" role="menuitem">
                <Icon name="mail" size={15} /> Messages
              </Link>
              <div className="menu-sep" />
              <Link to="/facility/account" role="menuitem">
                <Icon name="building" size={15} /> Account &amp; organization
              </Link>
              {canAccessAdmin(session) ? (
                <Link to="/admin" role="menuitem">
                  <Icon name="shield" size={15} /> Admin
                </Link>
              ) : null}
            </>
          )}
          <div className="menu-sep" />
          <button
            type="button"
            role="menuitem"
            onClick={() => {
              signOut()
              navigate('/')
            }}
          >
            <Icon name="x" size={15} /> Sign out
          </button>
        </div>
      ) : null}
    </div>
  )
}

export function Header() {
  const { session } = useAuth()
  const { theme, toggleTheme } = useTheme()
  const [mobileOpen, setMobileOpen] = useState(false)
  const location = useLocation()

  useEffect(() => setMobileOpen(false), [location.pathname])

  // A facility user is never a job seeker. Once one is signed in the specialty and
  // location menus come off the bar entirely — there is nothing behind them for
  // them to click, and a nav full of dead ends is what makes a two-sided site feel
  // like two sites bolted together.
  const isFacility = session?.userType === 'facility'

  return (
    <header className="site-header">
      <div className="container header-bar">
        <Logo />

        {!isFacility ? (
          <nav className="main-nav" aria-label="Main">
            <NavLink to="/jobs" className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}>
              Search jobs
            </NavLink>
            <SpecialtyMenu />
            <ProfessionMenu />
            <LocationMenu />
            <NavLink to="/pay" className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}>
              Pay data
            </NavLink>
            <NavLink to="/market" className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}>
              Market data
            </NavLink>
            <NavLink to="/news" className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}>
              News
            </NavLink>
          </nav>
        ) : (
          <nav className="main-nav" aria-label="Main">
            <NavLink to="/facility" end className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}>
              Dashboard
            </NavLink>
            <NavLink to="/facility/applications" className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}>
              Applicants
            </NavLink>
            <NavLink to="/facility/jobs" className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}>
              Postings
            </NavLink>
          </nav>
        )}

        <div className="header-actions">
          <button
            type="button"
            className="btn btn-icon"
            onClick={toggleTheme}
            aria-label={theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'}
            title={theme === 'dark' ? 'Light mode' : 'Dark mode'}
          >
            <Icon name={theme === 'dark' ? 'sun' : 'moon'} size={17} />
          </button>

          {session ? (
            <AccountMenu />
          ) : (
            <>
              <Link to="/facility/login" className="btn btn-outline btn-sm">
                For facilities
              </Link>
              <Link to="/clinician/login" className="btn btn-primary btn-sm">
                Sign in
              </Link>
            </>
          )}

          <button
            type="button"
            className="btn btn-icon nav-toggle"
            aria-label={mobileOpen ? 'Close menu' : 'Open menu'}
            aria-expanded={mobileOpen}
            onClick={() => setMobileOpen((v) => !v)}
          >
            <Icon name={mobileOpen ? 'x' : 'menu'} size={20} />
          </button>
        </div>
      </div>

      <nav className={`container mobile-nav${mobileOpen ? ' open' : ''}`} aria-label="Mobile">
        {isFacility ? (
          <>
            <Link to="/facility">Dashboard</Link>
            <Link to="/facility/applications">Applicants</Link>
            <Link to="/facility/jobs">Postings</Link>
            <Link to="/facility/messages">Messages</Link>
          </>
        ) : (
          <>
            <Link to="/jobs">Search jobs</Link>
            <Link to="/specialties">Specialties</Link>
            <Link to="/professions">Professions</Link>
            <Link to="/locations">Locations</Link>
            <Link to="/pay">Pay data</Link>
            <Link to="/market">Market data</Link>
            <Link to="/employers">For facilities</Link>
            <Link to="/facility/login">Facility sign in</Link>
          </>
        )}
      </nav>
    </header>
  )
}
