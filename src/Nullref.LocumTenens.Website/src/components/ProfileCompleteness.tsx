import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from './Icons'
import { Meter, SkeletonLines } from './ui'
import { useToken } from '../auth/auth'
import { fetchProfileCompleteness } from '../lib/api'
import type { ProfileCompleteness } from '../lib/types'

/**
 * The completeness meter, and the list of what is missing.
 *
 * A percentage on its own tells a clinician off without telling them anything:
 * "your profile is 62% complete" is a scolding, and the only actionable part of
 * the API's answer is the ranked list of gaps behind it. So the meter never ships
 * without the list, and every item in the list is a link to the page that fixes
 * it — the whole point of the feature is that the next step is one click away.
 *
 * The API returns a label and a weight and nothing else, so the route each gap
 * leads to is decided here. That mapping is the one piece of coupling worth
 * knowing about: `ProfileCompleteness.Checks` in the service is the source of the
 * labels, and a renamed check falls through to the profile page rather than
 * breaking, which is the right failure — the profile page is where most of them
 * live and none of the twelve is unreachable from it in two clicks.
 */

interface GapTarget {
  to: string
  action: string
}

const PROFILE = '/clinician/account'
const CREDENTIALS = '/clinician/credentials'
const CV = '/clinician/resume'

const GAP_TARGETS: Record<string, GapTarget> = {
  Discipline: { to: PROFILE, action: 'Choose your credential' },
  Specialty: { to: PROFILE, action: 'Choose your specialty' },
  Headline: { to: PROFILE, action: 'Write a headline' },
  'Years of experience': { to: PROFILE, action: 'Add your years of experience' },
  'Verified state license': { to: CREDENTIALS, action: 'Add a state license' },
  'Current resume': { to: CV, action: 'Upload your CV' },
  'Completed reference': { to: CREDENTIALS, action: 'Name a referee' },
  'CV summary': { to: PROFILE, action: 'Write a short summary' },
  'NPI number': { to: PROFILE, action: 'Add your NPI number' },
  'Availability date': { to: PROFILE, action: 'Say when you are free' },
  'Home state': { to: PROFILE, action: 'Set your home state' },
  'Mobile number': { to: PROFILE, action: 'Add a mobile number' },
}

function targetFor(label: string): GapTarget {
  return GAP_TARGETS[label] ?? { to: PROFILE, action: `Add ${label.toLowerCase()}` }
}

/** Loads the meter once. Returns null while it is in flight, and on failure. */
export function useProfileCompleteness(): ProfileCompleteness | null {
  const token = useToken()
  const [data, setData] = useState<ProfileCompleteness | null>(null)

  useEffect(() => {
    if (!token) return
    let cancelled = false
    fetchProfileCompleteness(token)
      .then((result) => !cancelled && setData(result))
      // A meter that failed to load is not worth an error banner on a page whose
      // real content loaded fine — the panel simply does not appear.
      .catch(() => undefined)
    return () => {
      cancelled = true
    }
  }, [token])

  return data
}

export function ProfileCompletenessPanel({
  data,
  limit = 5,
  heading = 'Finish your profile',
}: {
  data: ProfileCompleteness | null
  /** How many gaps to name. The rest are counted, never hidden silently. */
  limit?: number
  heading?: string
}) {
  if (!data) {
    return (
      <div className="card card-pad">
        <SkeletonLines count={3} />
      </div>
    )
  }

  const shown = data.gaps.slice(0, limit)
  const remaining = data.gaps.length - shown.length

  return (
    <section className="card card-pad">
      <div className="row" style={{ justifyContent: 'space-between', alignItems: 'baseline', gap: 16 }}>
        <h2 style={{ fontSize: 16 }}>{data.gaps.length === 0 ? 'Your profile is complete' : heading}</h2>
        <span className="tiny faint num">
          {data.completedCount} of {data.totalCount} done
        </span>
      </div>

      <div style={{ marginTop: 12 }}>
        <Meter value={data.percent} label={`${data.percent}% complete`} />
      </div>

      {data.gaps.length === 0 ? (
        <p className="small muted" style={{ marginTop: 12 }}>
          Every check a facility looks at is filled in. Keep your licenses current and this stays true.
        </p>
      ) : (
        <>
          <p className="small muted" style={{ marginTop: 14, marginBottom: 8 }}>
            Heaviest first — the top one moves the number most.
          </p>
          <ul className="gap-list">
            {shown.map((gap) => {
              const target = targetFor(gap.label)
              return (
                <li key={gap.label}>
                  <Link to={target.to}>
                    <Icon name="arrowRight" size={13} />
                    <span>{target.action}</span>
                  </Link>
                  <span className="tiny faint num">+{gap.weight}</span>
                </li>
              )
            })}
          </ul>
          {remaining > 0 ? (
            <p className="tiny faint" style={{ marginTop: 10 }}>
              And {remaining} smaller {remaining === 1 ? 'one' : 'ones'}.
            </p>
          ) : null}
        </>
      )}
    </section>
  )
}
