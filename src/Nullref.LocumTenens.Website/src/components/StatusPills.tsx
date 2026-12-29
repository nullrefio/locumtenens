import { Chip } from './ui'
import type { CompactMemberStatus, LicensePath } from '../lib/api'
import { memberStatusLabel, memberStatusTone, pathLabel, pathTone } from '../lib/licensing'
import type { ChipTone } from './ui'
import type {
  FacilityUserRole,
  InterviewMode,
  InterviewStatus,
  JobStatus,
  LicenseStatus,
  OfferStatus,
  ReferenceStatus,
} from '../lib/types'

/**
 * Badges for the statuses added with interviews, offers, credentials, job
 * lifecycle and team seats.
 *
 * They are `Chip`s rather than a second badge element. `StatusBadge` owns the
 * five-stage application pipeline and its own `.status-*` classes; everything
 * here is a different vocabulary, and giving each of six new enums a bespoke
 * class would be six more colors to keep in step with the theme. A chip already
 * has a themed tone per meaning, so the only decision left is which meaning each
 * value carries — which is the part worth writing down.
 *
 * The tone is the *state*, never the value's position in the enum: a rescinded
 * offer and a declined one are both "this did not happen", and reading them as
 * different shades of red would suggest a difference the data does not have.
 */

const JOB_STATUS_TONE: Record<JobStatus, ChipTone> = {
  Draft: 'neutral',
  Published: 'green',
  Paused: 'amber',
  Filled: 'blue',
  Closed: 'neutral',
}

const JOB_STATUS_LABEL: Record<JobStatus, string> = {
  Draft: 'Draft',
  Published: 'Live',
  Paused: 'Paused',
  Filled: 'Filled',
  Closed: 'Closed',
}

export function JobStatusBadge({ status }: { status: JobStatus }) {
  return <Chip tone={JOB_STATUS_TONE[status]}>{JOB_STATUS_LABEL[status]}</Chip>
}

/** "Live" rather than "Published" everywhere a recruiter reads it — it answers the question they have. */
export function jobStatusLabel(status: JobStatus): string {
  return JOB_STATUS_LABEL[status]
}

const INTERVIEW_STATUS_TONE: Record<InterviewStatus, ChipTone> = {
  Proposed: 'amber',
  Confirmed: 'green',
  Rescheduled: 'amber',
  Completed: 'blue',
  Declined: 'neutral',
  Cancelled: 'neutral',
  NoShow: 'red',
}

const INTERVIEW_STATUS_LABEL: Record<InterviewStatus, string> = {
  Proposed: 'Awaiting a reply',
  Confirmed: 'Confirmed',
  Rescheduled: 'Times re-proposed',
  Completed: 'Completed',
  Declined: 'Declined',
  Cancelled: 'Cancelled',
  NoShow: 'No show',
}

export function InterviewStatusBadge({ status }: { status: InterviewStatus }) {
  return <Chip tone={INTERVIEW_STATUS_TONE[status]}>{INTERVIEW_STATUS_LABEL[status]}</Chip>
}

export const INTERVIEW_MODE_LABEL: Record<InterviewMode, string> = {
  Phone: 'Phone',
  Video: 'Video call',
  OnSite: 'On site',
}

const OFFER_STATUS_TONE: Record<OfferStatus, ChipTone> = {
  Draft: 'neutral',
  Extended: 'amber',
  Accepted: 'green',
  Declined: 'neutral',
  Rescinded: 'neutral',
  Expired: 'red',
}

const OFFER_STATUS_LABEL: Record<OfferStatus, string> = {
  Draft: 'Draft',
  Extended: 'With the clinician',
  Accepted: 'Accepted',
  Declined: 'Declined',
  Rescinded: 'Rescinded',
  Expired: 'Expired',
}

export function OfferStatusBadge({ status }: { status: OfferStatus }) {
  return <Chip tone={OFFER_STATUS_TONE[status]}>{OFFER_STATUS_LABEL[status]}</Chip>
}

const LICENSE_STATUS_TONE: Record<LicenseStatus, ChipTone> = {
  Unverified: 'neutral',
  Verified: 'green',
  Expired: 'red',
  Rejected: 'red',
}

const LICENSE_STATUS_LABEL: Record<LicenseStatus, string> = {
  Unverified: 'Not verified yet',
  Verified: 'Verified',
  Expired: 'Expired',
  Rejected: 'Rejected',
}

export function LicenseStatusBadge({ status }: { status: LicenseStatus }) {
  const icon = status === 'Verified' ? 'check' : undefined
  return (
    <Chip tone={LICENSE_STATUS_TONE[status]} icon={icon}>
      {LICENSE_STATUS_LABEL[status]}
    </Chip>
  )
}

const REFERENCE_STATUS_TONE: Record<ReferenceStatus, ChipTone> = {
  Pending: 'neutral',
  Contacted: 'amber',
  Responded: 'green',
  Declined: 'neutral',
}

const REFERENCE_STATUS_LABEL: Record<ReferenceStatus, string> = {
  Pending: 'Not asked yet',
  Contacted: 'Asked, no reply',
  Responded: 'Replied',
  Declined: 'Declined to reply',
}

export function ReferenceStatusBadge({ status }: { status: ReferenceStatus }) {
  return <Chip tone={REFERENCE_STATUS_TONE[status]}>{REFERENCE_STATUS_LABEL[status]}</Chip>
}

const ROLE_LABEL: Record<FacilityUserRole, string> = {
  Admin: 'Admin',
  Recruiter: 'Recruiter',
  HiringManager: 'Hiring manager',
  Viewer: 'Viewer',
}

export function roleLabel(role: FacilityUserRole): string {
  return ROLE_LABEL[role]
}

/** Admin is the only role with a color: it is the one that can change the others. */
export function SeatRoleBadge({ role }: { role: FacilityUserRole }) {
  return <Chip tone={role === 'Admin' ? 'plum' : 'neutral'}>{ROLE_LABEL[role]}</Chip>
}

/* ------------------------------------------------------------ license planner */

/**
 * One state's best licensing path. The tone comes from `pathTone` (lib/licensing.ts) so the chip,
 * the map tile and the legend can never disagree. Only the two paths that are actually licenses
 * are green; a privilege is blue and a faster application is amber, so a route that is not yet a
 * license never looks like one.
 */
export function LicensePathBadge({ path }: { path: LicensePath }) {
  return <Chip tone={pathTone(path)}>{pathLabel(path)}</Chip>
}

export function CompactMemberStatusBadge({ status }: { status: CompactMemberStatus }) {
  return <Chip tone={memberStatusTone(status)}>{memberStatusLabel(status)}</Chip>
}
