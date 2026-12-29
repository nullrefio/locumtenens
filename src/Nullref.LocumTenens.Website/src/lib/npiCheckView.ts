import type { NpiCheck, NpiCheckStatus } from './types'

/** What a facility sees next to an applicant's NPI. Status only; the registry's other details never reach a facility. */
export const NPI_STATUS_LABEL: Record<NpiCheckStatus, string> = {
  NotChecked: 'Not checked',
  Matched: 'Matched in NPI registry',
  NotMatched: 'Not matched in NPI registry',
}

/** The clinician's own explanation of their result. A registry outage is said as an outage, never as a mismatch. */
export function npiCheckMessage(check: NpiCheck | null, hasNpi: boolean): string {
  if (!hasNpi) return 'Add your NPI number and save to check it against the public NPI registry.'
  if (!check) return ''
  if (!check.registryReachable)
    return 'The NPI registry could not be reached just now. Nothing was changed; try again later.'
  if (check.isExcluded) {
    return 'The registry matched your NPI, and it also appears on an exclusion list. Facilities cannot see this; contact support if it is wrong.'
  }
  switch (check.status) {
    case 'Matched':
      return 'Matched: an active provider with this NPI and your last name is in the NPI registry.'
    case 'NotMatched':
      return 'Not matched: the registry has no active provider with this NPI and your last name. Check both for typos.'
    default:
      return 'Not checked yet.'
  }
}
