import { useEffect, useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Breadcrumb } from '../../components/Breadcrumb'
import {
  AsOfSources,
  LicenseLegend,
  LicenseResultsTable,
  LicenseTileMap,
  LicensingDisclaimer,
} from '../../components/LicensingParts'
import { LicensePathBadge } from '../../components/StatusPills'
import { Checkbox, Field, Notice, Select, SkeletonLines } from '../../components/ui'
import { useLookups } from '../../lib/lookups'
import { useLicensePlan, useLicensingCompacts } from '../../lib/queries'
import { PATH_ORDER, countByPath, oldestAsOf } from '../../lib/licensing'
import { applyMeta, licensingDisciplinePath, licensingMeta, licensingStatePath } from '../../lib/seo'

type View = 'map' | 'table'

const DEFAULT_DISCIPLINE = 'nurse-practitioner'

/**
 * `/licensing` — the public License Planner. Pick a credential, tick the states you hold a
 * license in and say where you live; the page shows, for every location, whether you can
 * already work there, whether a compact gives you a route, or whether you would apply directly.
 *
 * Nothing is stored. The inputs live in the query string (`?discipline=…&held=TX,CA&home=TX`) so
 * a result can be linked, and the API evaluates and forgets. The map is a tile grid with a table
 * beside it as the accessible alternative; see components/LicensingParts.tsx.
 */
export function LicensingPage() {
  const lookups = useLookups()
  const [params, setParams] = useSearchParams()
  const [view, setView] = useState<View>('map')

  useEffect(() => {
    applyMeta(licensingMeta())
  }, [])

  const disciplines = useMemo(
    () => [...lookups.disciplines].sort((a, b) => a.sortOrder - b.sortOrder || a.name.localeCompare(b.name)),
    [lookups.disciplines],
  )
  const requested = params.get('discipline')
  const discipline =
    (requested ? lookups.disciplineBySlug(requested) : undefined) ??
    disciplines.find((d) => d.slug === DEFAULT_DISCIPLINE) ??
    disciplines[0]

  const held = useMemo(
    () =>
      (params.get('held') ?? '')
        .split(',')
        .map((x) => x.trim().toUpperCase())
        .filter(Boolean),
    [params],
  )
  const home = (params.get('home') ?? '').toUpperCase()

  function update(next: { discipline?: string; held?: string[]; home?: string }) {
    const sp = new URLSearchParams(params)
    if (next.discipline !== undefined) sp.set('discipline', next.discipline)
    if (next.held !== undefined) {
      if (next.held.length > 0) sp.set('held', next.held.join(','))
      else sp.delete('held')
    }
    if (next.home !== undefined) {
      if (next.home) sp.set('home', next.home)
      else sp.delete('home')
    }
    setParams(sp, { replace: true })
  }

  function toggleHeld(abbr: string, on: boolean) {
    const set = new Set(held)
    if (on) set.add(abbr)
    else set.delete(abbr)
    update({ held: [...set].sort() })
  }

  const plan = useLicensePlan(
    discipline ? { disciplineSlug: discipline.slug, heldStateAbbrs: held, homeStateAbbr: home || null } : null,
  )
  const compacts = useLicensingCompacts(discipline?.slug)

  const results = plan.data?.results ?? []
  const counts = countByPath(results)
  const asOf = oldestAsOf(results.map((r) => r.asOfDate))
  const sources = (compacts.data ?? []).flatMap((c) => [
    { label: `${c.code} official site`, url: c.officialUrl },
    { label: `${c.code} source`, url: c.sourceUrl },
  ])

  if (lookups.loading) {
    return (
      <main className="container" style={{ padding: '48px 24px' }}>
        <div className="sk sk-title" style={{ width: 240, height: 26 }} />
      </main>
    )
  }

  const linkFor = (r: { stateSlug: string }) =>
    discipline ? licensingStatePath(discipline, { slug: r.stateSlug }) : '/licensing'

  return (
    <main>
      <div className="page-banner">
        <div className="container">
          <Breadcrumb items={[{ label: 'Home', to: '/' }, { label: 'License Planner' }]} />
          <h1>License Planner</h1>
          <p className="lede">
            Where can you work next? Pick your credential and the states you are licensed in. We show where you can
            already practise, where an interstate compact gives you a route, and what it takes to add a state. No
            account needed and nothing is saved.
          </p>
        </div>
      </div>

      <div className="container" style={{ padding: '24px 0 48px' }}>
        <div className="lp-layout">
          <section className="card card-pad lp-controls" aria-label="Your licenses">
            <div className="stack" style={{ gap: 16 }}>
              <Field label="Credential">
                <Select
                  value={discipline?.slug ?? ''}
                  onChange={(e) => update({ discipline: e.target.value })}
                >
                  {disciplines.map((d) => (
                    <option key={d.id} value={d.slug}>
                      {d.longName}
                    </option>
                  ))}
                </Select>
              </Field>

              <Field label="Home state" hint="Your primary state of residence. Compact routes depend on it.">
                <Select value={home} onChange={(e) => update({ home: e.target.value })}>
                  <option value="">Not sure / not set</option>
                  {lookups.states.map((s) => (
                    <option key={s.id} value={s.abbr}>
                      {s.name}
                    </option>
                  ))}
                </Select>
              </Field>

              <fieldset className="stack" style={{ gap: 8, border: 0, padding: 0, margin: 0 }}>
                <legend className="field-label" style={{ marginBottom: 6 }}>
                  States where you hold a current license
                </legend>
                <div className="lp-state-picker">
                  {lookups.states.map((s) => (
                    <Checkbox
                      key={s.id}
                      label={s.abbr}
                      checked={held.includes(s.abbr.toUpperCase())}
                      onChange={(on) => toggleHeld(s.abbr.toUpperCase(), on)}
                    />
                  ))}
                </div>
                <div className="row">
                  <span className="tiny faint">{held.length} selected</span>
                  {held.length > 0 ? (
                    <button type="button" className="btn btn-ghost btn-sm" onClick={() => update({ held: [] })}>
                      Clear
                    </button>
                  ) : null}
                </div>
              </fieldset>
            </div>
          </section>

          <div className="stack" style={{ gap: 16, minWidth: 0 }}>
            {plan.error ? <Notice tone="error">{plan.error}</Notice> : null}
            {!home && !plan.error ? (
              <Notice tone="info">
                Choose your home state to confirm compact routes. Without it they are only shown as possible.
              </Notice>
            ) : null}

            <section className="card card-pad" aria-label="Results" aria-busy={plan.loading}>
              <div className="row row-wrap" style={{ justifyContent: 'space-between' }}>
                <h2 style={{ fontSize: 16 }}>{discipline ? `${discipline.longName}: where you can work` : 'Results'}</h2>
                <div className="lp-view-toggle" role="group" aria-label="Result view">
                  <button
                    type="button"
                    className={`btn btn-sm ${view === 'map' ? 'btn-primary' : 'btn-outline'}`}
                    aria-pressed={view === 'map'}
                    onClick={() => setView('map')}
                  >
                    Map
                  </button>
                  <button
                    type="button"
                    className={`btn btn-sm ${view === 'table' ? 'btn-primary' : 'btn-outline'}`}
                    aria-pressed={view === 'table'}
                    onClick={() => setView('table')}
                  >
                    Table
                  </button>
                </div>
              </div>

              {plan.loading && results.length === 0 ? (
                <div style={{ marginTop: 16 }}>
                  <SkeletonLines count={6} />
                </div>
              ) : results.length > 0 ? (
                <>
                  <div className="lp-summary" aria-label="Summary">
                    {PATH_ORDER.filter((p) => counts[p] > 0).map((p) => (
                      <span key={p} className="row" style={{ gap: 6 }}>
                        <LicensePathBadge path={p} />
                        <span className="num small">{counts[p]}</span>
                      </span>
                    ))}
                  </div>
                  {view === 'map' ? (
                    <LicenseTileMap
                      results={results}
                      linkFor={linkFor}
                      label={`Licensing path for each state, ${discipline?.longName ?? ''}. A table view is available.`}
                    />
                  ) : (
                    <LicenseResultsTable results={results} linkFor={linkFor} />
                  )}
                  <AsOfSources asOf={asOf} sources={sources} />
                </>
              ) : null}
            </section>

            <section className="card card-pad" aria-label="Legend">
              <h2 style={{ fontSize: 15, marginBottom: 12 }}>What the colours and marks mean</h2>
              <LicenseLegend />
            </section>

            {discipline && (compacts.data ?? []).length > 0 ? (
              <section className="card card-pad" aria-label="Compacts">
                <h2 style={{ fontSize: 15, marginBottom: 12 }}>Compacts for this credential</h2>
                <ul className="stack" style={{ gap: 8, margin: 0, paddingLeft: 18 }}>
                  {(compacts.data ?? []).map((c) => (
                    <li key={c.code}>
                      <a href={c.officialUrl} target="_blank" rel="noopener noreferrer">
                        {c.name}
                      </a>
                    </li>
                  ))}
                </ul>
                <p className="small" style={{ marginTop: 12 }}>
                  <Link to={licensingDisciplinePath(discipline)}>
                    See member states and their status for {discipline.longName}
                  </Link>
                </p>
              </section>
            ) : null}

            <LicensingDisclaimer />
          </div>
        </div>
      </div>
    </main>
  )
}
