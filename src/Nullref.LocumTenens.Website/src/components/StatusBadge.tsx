import { PIPELINE } from '../lib/types'
import type { ApplicationStatus } from '../lib/types'

export function StatusBadge({
  status,
  isWithdrawn,
  isArchived,
}: {
  status: ApplicationStatus
  isWithdrawn?: boolean
  isArchived?: boolean
}) {
  // Withdrawn and archived override the stage in the badge because they are what
  // the reader needs to know first — but the underlying stage is preserved on the
  // row, and the pipeline rail below still shows how far it got.
  if (isWithdrawn) return <span className="status status-withdrawn">Withdrawn</span>
  if (isArchived) return <span className="status status-archived">Archived</span>
  return <span className={`status status-${status.toLowerCase()}`}>{status}</span>
}

/**
 * The five-stage rail.
 *
 * Withdrawn and archived applications keep the stage they reached and show it
 * grayed rather than being pushed off the rail — "we archived them at Interviewing"
 * is the part worth knowing a year later.
 */
export function Pipeline({
  status,
  muted = false,
  labels = false,
}: {
  status: ApplicationStatus
  muted?: boolean
  labels?: boolean
}) {
  const index = PIPELINE.indexOf(status)

  return (
    <div>
      <div className="pipeline" role="img" aria-label={`Stage: ${status}`}>
        {PIPELINE.map((stage, i) => (
          <span
            key={stage}
            className={`pipeline-step${muted ? '' : i < index ? ' done' : i === index ? ' current' : ''}`}
          />
        ))}
      </div>
      {labels ? (
        <div className="pipeline-labels">
          {PIPELINE.map((stage) => (
            <span key={stage}>{stage}</span>
          ))}
        </div>
      ) : null}
    </div>
  )
}
