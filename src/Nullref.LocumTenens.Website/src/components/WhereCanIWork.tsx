import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from './Icons'
import { AsOfSources } from './LicensingParts'
import { LicensePathBadge } from './StatusPills'
import { Field, Notice, Select, SkeletonLines } from './ui'
import { useLookups } from '../lib/lookups'
import { useMyLicensePlan } from '../lib/queries'
import { PATH_ORDER, countByPath, describePath, oldestAsOf } from '../lib/licensing'
import { addLicensePath, licensingPath, licensingStatePath } from '../lib/seo'
import type { ClinicianLicense } from '../lib/types'

const DEFAULT_DISCIPLINE = 'nurse-practitioner'
/** The paths worth a row of their own: a route that is not just "apply to the board". */
const ROUTE_PATHS = ['CoveredByMultistate', 'CompactPrivilege', 'CompactExpedited'] as const

/**
 * "Where can I work?" on /clinician/credentials. Pre-filled from the signed-in clinician's own
 * license rows through GET licensing/mine, so there is nothing to enter. Each compact route has an
 * "Add this license" link back to the existing license form (opened with the state and credential
 * chosen), for a clinician who already holds it and has not recorded it.
 */
export function WhereCanIWork({ token, licenses }: { token: string; licenses: ClinicianLicense[] }) {
  const { disciplines, disciplineBySlug } = useLookups()
  const owned = licenses.find((l) => l.disciplineId)?.disciplineId
  const initial =
    disciplines.find((d) => d.id === owned)?.slug ??
    disciplineBySlug(DEFAULT_DISCIPLINE)?.slug ??
    disciplines[0]?.slug ??
    ''
  const [chosen, setChosen] = useState<string | null>(null)
  const slug = chosen ?? initial
  const discipline = disciplineBySlug(slug)

  // `licenses.length` is in the key so the plan reloads after a license is added or removed here.
  const plan = useMyLicensePlan(token, slug || null, licenses.length)
  const results = plan.data?.results ?? []
  const counts = countByPath(results)
  const routes = results.filter((r) => (ROUTE_PATHS as readonly string[]).includes(r.path))
  const held = results.filter((r) => r.path === 'AlreadyLicensed').map((r) => r.stateAbbr)
  const asOf = oldestAsOf(results.map((r) => r.asOfDate))
  const home = plan.data?.homeStateAbbr

  return (
    <section className="card" aria-labelledby="wcw-heading" data-testid="where-can-i-work">
      <div className="card-head">
        <h2 id="wcw-heading">Where can I work?</h2>
        {discipline ? (
          <Link
            className="small"
            to={`${licensingPath()}?discipline=${discipline.slug}${held.length ? `&held=${held.join(',')}` : ''}${home ? `&home=${home}` : ''}`}
          >
            Open the full map <Icon name="arrowRight" size={13} />
          </Link>
        ) : null}
      </div>
      <div className="card-body">
        <div className="lp-panel-row">
          <Field label="Credential" className="lp-panel-field">
            <Select value={slug} onChange={(e) => setChosen(e.target.value)}>
              {disciplines.map((d) => (
                <option key={d.id} value={d.slug}>
                  {d.longName}
                </option>
              ))}
            </Select>
          </Field>
        </div>

        {plan.error ? <Notice tone="warn">We could not work out your routes right now. {plan.error}</Notice> : null}
        {plan.loading ? <SkeletonLines count={3} /> : null}

        {!plan.loading && results.length > 0 ? (
          <>
            <p className="small" style={{ marginBottom: 12 }}>
              {counts.AlreadyLicensed > 0
                ? `You are licensed in ${counts.AlreadyLicensed} ${counts.AlreadyLicensed === 1 ? 'state' : 'states'}`
                : 'No active license on file for this credential'}
              {routes.length > 0
                ? `, and ${routes.length} more ${routes.length === 1 ? 'has' : 'have'} a compact route.`
                : '.'}
              {!home ? ' Add your home state to your profile to confirm compact routes.' : ''}
            </p>

            {routes.length === 0 ? (
              <p className="small muted">
                No compact route applies from your current licenses. Adding a state means applying to its board.
              </p>
            ) : (
              <ul className="stack" style={{ gap: 10, margin: 0, padding: 0, listStyle: 'none' }}>
                {PATH_ORDER.filter((p) => (ROUTE_PATHS as readonly string[]).includes(p)).flatMap((p) =>
                  routes
                    .filter((r) => r.path === p)
                    .map((r) => (
                      <li key={r.stateAbbr} className="lp-panel-row" style={{ marginBottom: 0 }}>
                        <LicensePathBadge path={r.path} />
                        <div style={{ flex: 1, minWidth: 220 }}>
                          <strong>{r.stateName}</strong>
                          <div className="tiny muted">{describePath(r).detail}</div>
                        </div>
                        {discipline ? (
                          <span className="row">
                            <Link to={licensingStatePath(discipline, { slug: r.stateSlug })} className="small">
                              Details
                            </Link>
                            <Link
                              to={addLicensePath(r.stateSlug, discipline.slug)}
                              className="btn btn-outline btn-sm"
                              aria-label={`Add this license: ${r.stateName}`}
                            >
                              Add this license
                            </Link>
                          </span>
                        ) : null}
                      </li>
                    )),
                )}
              </ul>
            )}
            <AsOfSources asOf={asOf} sources={[]} />
            <p className="tiny faint">A proof of concept, not legal advice. Confirm with the state board or compact.</p>
          </>
        ) : null}
      </div>
    </section>
  )
}
