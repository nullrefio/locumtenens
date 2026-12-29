import type { SectionNavItem } from '../../components/SectionLayout'

export const FACILITY_NAV: SectionNavItem[] = [
  { label: 'Dashboard', to: '/facility', icon: 'grid', end: true },
  { label: 'Applicants', to: '/facility/applications', icon: 'users' },
  { label: 'Postings', to: '/facility/jobs', icon: 'briefcase' },
  { label: 'Templates', to: '/facility/templates', icon: 'archive' },
  { label: 'Analytics', to: '/facility/analytics', icon: 'trendUp' },
  { label: 'Messages', to: '/facility/messages', icon: 'mail' },
  { label: 'Account', to: '/facility/account', icon: 'building' },
]
