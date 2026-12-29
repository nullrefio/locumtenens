import type { SectionNavItem } from '../../components/SectionLayout'

export const CLINICIAN_NAV: SectionNavItem[] = [
  { label: 'Dashboard', to: '/clinician', icon: 'grid', end: true },
  { label: 'Applications', to: '/clinician/applications', icon: 'briefcase' },
  { label: 'Interviews', to: '/clinician/interviews', icon: 'calendar' },
  { label: 'Offers', to: '/clinician/offers', icon: 'checkCircle' },
  { label: 'Saved jobs', to: '/clinician/saved', icon: 'bookmark' },
  { label: 'Job alerts', to: '/clinician/alerts', icon: 'bell' },
  { label: 'CV', to: '/clinician/resume', icon: 'archive' },
  // Credentials sits beside the CV rather than under the profile: a clinician
  // thinks of their licenses and their CV as the same errand, and the two pages
  // link to each other for the same reason.
  { label: 'Credentials', to: '/clinician/credentials', icon: 'shield' },
  { label: 'Messages', to: '/clinician/messages', icon: 'mail' },
  { label: 'Profile', to: '/clinician/account', icon: 'user' },
]
