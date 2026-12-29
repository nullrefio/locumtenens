import { Fragment } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from './Icons'

export interface Crumb {
  label: string
  to?: string
}

/**
 * Breadcrumbs on the SEO routes, because a visitor arriving from a search engine
 * lands mid-hierarchy with no idea what else is nearby. They double as the
 * cheapest internal linking there is: an Arkansas allergy page that links up to
 * "Allergy jobs" and "Arkansas" is a page that passes traffic on rather than
 * absorbing it.
 *
 * At phone widths a four-segment trail ("Home > Family Practice jobs >
 * Wyoming > Job L40GTF1J") wraps onto its own line and crowds the page title.
 * Past two segments, everything between the first crumb (always Home) and the
 * last (the current page) is rendered twice — once as the real, linked
 * `.breadcrumb-mid` items for normal widths, once as a plain "…" — and CSS
 * toggles which one is visible rather than the JS deciding, so there's no
 * layout jump while a resize is in flight.
 */
export function Breadcrumb({ items }: { items: Crumb[] }) {
  const collapsible = items.length > 2

  return (
    <nav className="breadcrumb" aria-label="Breadcrumb">
      <CrumbLabel item={items[0]} isLast={items.length === 1} />

      {collapsible ? (
        <span className="breadcrumb-ellipsis" aria-hidden="true">
          <Icon name="chevronRight" size={12} />
          <span>…</span>
        </span>
      ) : null}

      {items.slice(1).map((item, i) => {
        const index = i + 1
        const isLast = index === items.length - 1
        const isMiddle = collapsible && !isLast

        return (
          <Fragment key={`${item.label}-${index}`}>
            <Icon name="chevronRight" size={12} className={isMiddle ? 'breadcrumb-mid' : undefined} />
            <span className={isMiddle ? 'breadcrumb-mid' : undefined}>
              <CrumbLabel item={item} isLast={isLast} />
            </span>
          </Fragment>
        )
      })}
    </nav>
  )
}

function CrumbLabel({ item, isLast }: { item: Crumb; isLast: boolean }) {
  return item.to && !isLast ? (
    <Link to={item.to}>{item.label}</Link>
  ) : (
    <span aria-current={isLast ? 'page' : undefined}>{item.label}</span>
  )
}
