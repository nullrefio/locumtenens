import { useEffect, useMemo } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Breadcrumb } from '../../components/Breadcrumb'
import { Icon } from '../../components/Icons'
import { AsOfSources, JsonLd, LicensingDisclaimer } from '../../components/LicensingParts'
import { CompactMemberStatusBadge } from '../../components/StatusPills'
import { Chip, Notice, SkeletonLines } from '../../components/ui'
import { NotFoundPage } from '../NotFoundPage'
import { useAuth } from '../../auth/auth'
import { useLookups } from '../../lib/lookups'
import { useLicensingRequirement } from '../../lib/queries'
import {
  compactKindExplainer,
  compactKindLabel,
  formatFee,
  formatTypicalDays,
  isUsableRoute,
  memberStatusNote,
  oldestAsOf,
  requirementJsonLd,
} from '../../lib/licensing'
import {
  addLicensePath,
  applyMeta,
  disciplineStatePath,
  licensingDisciplinePath,
  licensingPath,
  licensingStateMeta,
  licensingStatePath,
} from '../../lib/seo'

/**
 * `/licensing/:discipline/:state` — how to get one credential's license in one state: the board,
 * fee and typical time, the flags that add steps, the compact routes into the state and a link to
 * the open jobs there. A field the API did not send is left out, never shown as zero or guessed.
 */
export function LicensingStatePage() {
  const { discipline: disciplineSegment = '', state: stateSegment = '' } = useParams()
  const lookups = useLookups()
  const { session } = useAuth()
  const discipline = lookups.disciplineBySlug(disciplineSegment)
  const state = lookups.stateBySlug(stateSegment)
  const req = useLicensingRequirement(discipline?.slug ?? null, state?.slug ?? null)
  const r = req.data

  useEffect(() => {
    if (discipline && state) applyMeta(licensingStateMeta(discipline, state, r?.boardName))
  }, [discipline, state, r?.boardName])

  const jsonLd = useMemo(
    () =>
      discipline && state && r
        ? requirementJsonLd({
            url: `${window.location.origin}${licensingStatePath(discipline, state)}`,
            disciplineName: discipline.longName,
            stateName: state.name,
            requirement: r,
          })
        : null,
    [discipline, state, r],
  )

  if (lookups.loading) {
    return (
      <main className="container" style={{ padding: '48px 24px' }}>
        <div className="sk sk-title" style={{ width: 240, height: 26 }} />
      </main>
    )
  }
  if (!discipline || !state) return <NotFoundPage />

  const fee = r ? formatFee(r.applicationFeeUsd) : null
  const days = r ? formatTypicalDays(r.typicalProcessingDaysLow, r.typicalProcessingDaysHigh) : null
  const routes = r?.compactRoutes ?? []
  const asOf = r ? oldestAsOf([r.asOfDate, ...routes.map((c) => c.asOfDate)]) : null
  const isClinician = session?.userType === 'clinician'

  return (
    <main>
      <JsonLd data={jsonLd} />
      <div className="page-banner">
        <div className="container">
          <Breadcrumb
            items={[
              { label: 'Home', to: '/' },
              { label: 'License Planner', to: licensingPath() },
              { label: discipline.longName, to: licensingDisciplinePath(discipline) },
              { label: state.name },
            ]}
          />
          <h1>
            How to get a {state.name} {discipline.longName.toLowerCase()} license
          </h1>
          <p className="lede">
            What it takes to hold a {discipline.longName.toLowerCase()} license in {state.name}, and whether an
            interstate compact gives you a faster way in.
          </p>
        </div>
      </div>

      <div className="container container-narrow" style={{ padding: '24px 0 48px' }}>
        <div className="stack" style={{ gap: 16 }}>
          {req.loading ? (
            <div className="card card-pad">
              <SkeletonLines count={5} />
            </div>
          ) : null}

          {req.error ? (
            <Notice tone="warn">
              We have no licensing details recorded for {discipline.longName.toLowerCase()}s in {state.name} yet.
              Check with the state board before you apply.
            </Notice>
          ) : null}

          {r ? (
            <section className="card card-pad" aria-labelledby="req-heading">
              <h2 id="req-heading" style={{ fontSize: 17, marginBottom: 12 }}>
                Applying to the board
              </h2>
              <ul className="side-list">
                <li>
                  <span className="k">Board</span>
                  <span className="v">
                    <a href={r.boardUrl} target="_blank" rel="noopener noreferrer">
                      {r.boardName} <Icon name="externalLink" size={12} />
                    </a>
                  </span>
                </li>
                {fee ? (
                  <li>
                    <span className="k">Application fee</span>
                    <span className="v num">{fee}</span>
                  </li>
                ) : null}
                {days ? (
                  <li>
                    <span className="k">Typical time</span>
                    <span className="v">{days}</span>
                  </li>
                ) : null}
              </ul>

              <div className="lp-flags" style={{ marginTop: 12 }}>
                {r.temporaryLicenseAvailable ? <Chip tone="green">Temporary license available</Chip> : null}
                {r.requiresJurisprudenceExam ? <Chip tone="amber">Jurisprudence exam required</Chip> : null}
                {r.requiresFingerprints ? <Chip tone="amber">Fingerprints required</Chip> : null}
              </div>
              {r.temporaryLicenseAvailable ? (
                <p className="small muted" style={{ marginTop: 8 }}>
                  A temporary license can let you start sooner while the full application is processed. Ask the board
                  who qualifies.
                </p>
              ) : null}
              {r.notes ? <p className="small" style={{ marginTop: 12 }}>{r.notes}</p> : null}
              <p className="tiny faint" style={{ marginTop: 12 }}>
                Fees and times are typical published figures, not quotes. Real processing times vary.
              </p>
            </section>
          ) : null}

          {routes.length > 0 ? (
            <section className="card card-pad" aria-labelledby="routes-heading">
              <h2 id="routes-heading" style={{ fontSize: 17, marginBottom: 12 }}>
                Compact routes into {state.name}
              </h2>
              <div className="stack" style={{ gap: 14 }}>
                {routes.map((compact) => {
                  const member = compact.members.find((m) => m.stateAbbr.toUpperCase() === state.abbr.toUpperCase())
                  const usable = member ? isUsableRoute(member.status) : false
                  return (
                    <div key={compact.code}>
                      <div className="row row-wrap">
                        <strong>{compact.name}</strong>
                        <Chip tone="blue">{compactKindLabel(compact.kind)}</Chip>
                        {member ? <CompactMemberStatusBadge status={member.status} /> : null}
                      </div>
                      <p className="small" style={{ marginTop: 4 }}>
                        {usable
                          ? compactKindExplainer(compact.kind)
                          : (member ? memberStatusNote(member.status) : null) ?? 'Not a usable route today.'}
                      </p>
                      {usable && member?.notes ? <p className="small muted">Limits: {member.notes}</p> : null}
                      <p className="small">
                        <a href={compact.officialUrl} target="_blank" rel="noopener noreferrer">
                          Official {compact.code} site
                        </a>
                      </p>
                    </div>
                  )
                })}
              </div>
            </section>
          ) : null}

          {r ? (
            <AsOfSources
              asOf={asOf}
              sources={[
                { label: r.boardName, url: r.sourceUrl },
                ...routes.map((c) => ({ label: `${c.code} source`, url: c.sourceUrl })),
              ]}
            />
          ) : null}

          <section className="card card-pad">
            <h2 style={{ fontSize: 15, marginBottom: 12 }}>Next steps</h2>
            <div className="row row-wrap">
              <Link to={disciplineStatePath(discipline, state)} className="btn btn-primary btn-sm">
                {discipline.longName} jobs in {state.name} <Icon name="arrowRight" size={14} />
              </Link>
              <Link
                to={`${licensingPath()}?discipline=${discipline.slug}`}
                className="btn btn-outline btn-sm"
              >
                Check my routes
              </Link>
              {isClinician ? (
                <Link to={addLicensePath(state.slug, discipline.slug)} className="btn btn-outline btn-sm">
                  I already hold this license: add it
                </Link>
              ) : null}
            </div>
          </section>

          <LicensingDisclaimer />
        </div>
      </div>
    </main>
  )
}
