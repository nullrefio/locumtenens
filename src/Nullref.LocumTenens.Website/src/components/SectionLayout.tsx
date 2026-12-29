import { NavLink } from 'react-router-dom'
import type { ReactNode } from 'react'
import { Icon } from './Icons'
import type { IconName } from './Icons'

export interface SectionNavItem {
  label: string
  to: string
  icon: IconName
  end?: boolean
  badge?: number
}

/**
 * The signed-in shell: a dark bar naming which side of the platform you are on,
 * with that side's navigation in it.
 *
 * This exists because the platform is genuinely two products sharing a database.
 * Without a persistent marker, a facility user and a clinician see near-identical
 * chrome and the only clue as to which account they are in is the content — which
 * is how someone ends up wondering why they cannot find the Apply button.
 */
export function SectionLayout({
  title,
  nav,
  children,
}: {
  title: string
  nav: SectionNavItem[]
  children: ReactNode
}) {
  return (
    <>
      <div className="account-bar">
        <div className="container account-bar-inner">
          <span className="account-bar-title">{title}</span>
          <nav className="account-nav" aria-label={title}>
            {nav.map((item) => (
              <NavLink key={item.to} to={item.to} end={item.end} className={({ isActive }) => (isActive ? 'active' : '')}>
                <Icon name={item.icon} size={15} />
                {item.label}
                {item.badge ? <span className="n">{item.badge > 99 ? '99+' : item.badge}</span> : null}
              </NavLink>
            ))}
          </nav>
        </div>
      </div>
      <main>{children}</main>
    </>
  )
}
