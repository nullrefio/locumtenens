import { useEffect } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Breadcrumb } from '../../components/Breadcrumb'
import { AsOfSources, LicensingDisclaimer } from '../../components/LicensingParts'
import { CompactMemberStatusBadge } from '../../components/StatusPills'
import { Chip, EmptyState, Notice, SkeletonLines } from '../../components/ui'
import { NotFoundPage } from '../NotFoundPage'
import { useLookups } from '../../lib/lookups'
import { useLicensingCompacts } from '../../lib/queries'
import { compactKindExplainer, compactKindLabel, memberStatusNote, splitMembers } from '../../lib/licensing'
import { applyMeta, licensingDisciplineMeta, licensingPath, licensingStatePath } from '../../lib/seo'

/**
 * `/licensing/:discipline` — the compact(s) that cover one credential and each member state's
 * status. Only an Issuing state is a route; Enacted and Implementing states are shown as
 * "coming" and never as something a clinician can use today.
 */
export function LicensingDisciplinePage() {
  const { discipline: segment = '' } = useParams()
  const lookups = useLookups()
  const discipline = lookups.disciplineBySlug(segment)
  const compacts = useLicensingCompacts(discipline?.slug)

  useEffect(() => {
    if (discipline) applyMeta(licensingDisciplineMeta(discipline))
  }, [discipline])

  if (lookups.loading) {
    return (
      <main className="container" style={{ padding: '48px 24px' }}>
        <div className="sk sk-title" style={{ width: 240, height: 26 }} />
      </main>
    )
  }
  if (!discipline) return <NotFoundPage />

  const list = compacts.data ?? []

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb
            items={[
              { label: 'Home', to: '/' },
              { label: 'License Planner', to: licensingPath() },
              { label: discipline.longName },
            ]}
          />
          <h1>{discipline.longName} licensing and compacts</h1>
          <p className="lede">
            Interstate compacts that cover {discipline.longName.toLowerCase()}s, and which states are members. A
            state only counts as a route once it is issuing.
          </p>
        </div>
      </div>

      <div className="container container-narrow" style={{ padding: '24px 0 48px' }}>
        <div className="stack" style={{ gap: 16 }}>
          {compacts.error ? <Notice tone="error">{compacts.error}</Notice> : null}
          {compacts.loading ? (
            <div className="card card-pad">
              <SkeletonLines count={5} />
            </div>
          ) : null}

          {!compacts.loading && !compacts.error && list.length === 0 ? (
            <div className="card">
              <EmptyState icon="shield" title="No compact on file for this credential">
                Each state licenses {discipline.longName.toLowerCase()}s on its own, so adding a state means a
                separate application to that board. Try the{' '}
                <Link to={`${licensingPath()}?discipline=${discipline.slug}`}>License Planner</Link> to see the
                state-by-state picture.
              </EmptyState>
            </div>
          ) : null}

          {list.map((compact) => {
            const { issuing, coming, withdrawn } = splitMembers(compact)
            return (
              <section key={compact.code} className="card card-pad" aria-labelledby={`compact-${compact.code}`}>
                <div className="row row-wrap" style={{ justifyContent: 'space-between' }}>
                  <h2 id={`compact-${compact.code}`} style={{ fontSize: 17 }}>
                    {compact.name}
                  </h2>
                  <Chip tone="blue">{compactKindLabel(compact.kind)}</Chip>
                </div>
                <p className="small" style={{ marginTop: 8 }}>
                  {compactKindExplainer(compact.kind)}
                </p>
                {compact.description ? <p className="small muted">{compact.description}</p> : null}
                <p className="small">
                  <a href={compact.officialUrl} target="_blank" rel="noopener noreferrer">
                    Official {compact.code} site
                  </a>
                </p>

                <h3 style={{ fontSize: 14, margin: '16px 0 8px' }}>Issuing now ({issuing.length})</h3>
                {issuing.length === 0 ? (
                  <p className="small muted">No state is issuing under this compact yet.</p>
                ) : (
                  <ul className="lp-member-list">
                    {issuing.map((m) => {
                      const state = lookups.stateBySlug(m.stateAbbr)
                      return (
                        <li key={m.stateAbbr}>
                          {state ? (
                            <Link to={licensingStatePath(discipline, state)}>{m.stateName}</Link>
                          ) : (
                            m.stateName
                          )}
                        </li>
                      )
                    })}
                  </ul>
                )}

                {coming.length > 0 ? (
                  <>
                    <h3 style={{ fontSize: 14, margin: '16px 0 8px' }}>Coming ({coming.length})</h3>
                    <p className="small muted" style={{ marginBottom: 8 }}>
                      {memberStatusNote('Enacted')}
                    </p>
                    <ul className="stack" style={{ gap: 6, margin: 0, padding: 0, listStyle: 'none' }}>
                      {coming.map((m) => (
                        <li key={m.stateAbbr} className="row row-wrap">
                          <span>{m.stateName}</span>
                          <CompactMemberStatusBadge status={m.status} />
                        </li>
                      ))}
                    </ul>
                  </>
                ) : null}

                {withdrawn.length > 0 ? (
                  <p className="small muted" style={{ marginTop: 12 }}>
                    No longer a member: {withdrawn.map((m) => m.stateName).join(', ')}.
                  </p>
                ) : null}

                <AsOfSources
                  asOf={compact.asOfDate}
                  sources={[{ label: `${compact.code} source`, url: compact.sourceUrl }]}
                />
              </section>
            )
          })}

          <p className="small">
            <Link to={`${licensingPath()}?discipline=${discipline.slug}`}>
              Work out your own routes with the License Planner
            </Link>
          </p>
          <LicensingDisclaimer />
        </div>
      </div>
    </main>
  )
}
