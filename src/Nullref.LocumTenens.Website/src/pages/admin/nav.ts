import type { SectionNavItem } from '../../components/SectionLayout'

/** The avatar menu's way into the Admin section. Only offered to site admins (see `canAccessAdmin`). */
export const ADMIN_NAV_ITEM = {
  label: 'Admin',
  to: '/admin',
  icon: 'shield',
} satisfies SectionNavItem

/**
 * The Admin section's tabs, shown in the section bar like the other areas' navigation.
 * HireHub syncs the platform; Buyer targets reads the NPI registry.
 */
export const ADMIN_TABS: SectionNavItem[] = [
  { label: 'HireHub', to: '/admin/hirehub', icon: 'refresh' },
  { label: 'Buyer targets', to: '/admin/targets', icon: 'search' },
]
