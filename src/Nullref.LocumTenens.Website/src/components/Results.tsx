import { useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from './Icons'
import { JobRow } from './JobRow'
import { Pager } from './Pager'
import { Chip, Checkbox, EmptyState, Field, JobListSkeleton, Notice, Select, TextInput } from './ui'
import { useLookups } from '../lib/lookups'
import { formatNumber } from '../lib/format'
import {
  COMP_UNITS,
  DEFAULT_RADIUS_MILES,
  PAGE_SIZES,
  POSTED_WINDOWS,
  RADIUS_OPTIONS,
  SORT_OPTIONS,
  hasActiveFilters,
  hasOrigin,
  hasRadiusSearch,
} from '../lib/jobSearch'
import type { Filters, JobSearchState, SortKey } from '../lib/jobSearch'
import { formatMiles, milesTo } from '../lib/geo'
import type { Point } from '../lib/geo'

/** Which filters a landing page has already applied and must not offer again. */
export interface LockedFilters {
  specialtyId?: string
  disciplineId?: string
  stateId?: string
}

/* ------------------------------------------------------------------ panel */

export function FilterPanel({
  search,
  locked,
}: {
  search: JobSearchState
  locked?: LockedFilters
}) {
  const { specialties, disciplines, states, regions, jobTypes, jobCountForSpecialty } = useLookups()
  const { filters, patch, reset } = search

  // Specialties are grouped by discipline in the database, so the specialty box
  // only ever offers what belongs to the discipline that's already chosen —
  // there is no discipline-less "all 257 specialties" list to browse.
  const effectiveDisciplineId = locked?.disciplineId ?? filters.disciplineIds[0] ?? ''

  // Ordering by live volume rather than alphabetically puts the ones a clinician
  // might plausibly want at the top, and the native select's type-ahead still
  // finds the rest by name.
  const orderedSpecialties = useMemo(
    () =>
      specialties
        .filter((specialty) => specialty.disciplineId === effectiveDisciplineId)
        .sort((a, b) => {
          const diff = jobCountForSpecialty(b.id) - jobCountForSpecialty(a.id)
          return diff !== 0 ? diff : a.name.localeCompare(b.name)
        }),
    [specialties, effectiveDisciplineId, jobCountForSpecialty],
  )

  const unit = COMP_UNITS.find((u) => u.value === filters.compUnit)

  // On mobile the panel is a drawer behind a "Refine" button rather than a block
  // that pushes the results down the page — every job-search screen shares this
  // component, so opening it here is what keeps that behavior consistent across
  // the plain search, the SEO landing pages, and the state hubs alike.
  const [mobileOpen, setMobileOpen] = useState(false)
  const active = hasActiveFilters(filters)

  return (
    <div className="filters-wrap">
      <button
        type="button"
        className="filters-toggle"
        onClick={() => setMobileOpen((v) => !v)}
        aria-expanded={mobileOpen}
        aria-controls="filters-panel"
      >
        <Icon name="sliders" size={15} />
        Refine{active ? ' •' : ''}
        <Icon name="chevronDown" size={14} />
      </button>
      <aside id="filters-panel" className={`filters${mobileOpen ? ' open' : ''}`} aria-label="Refine results">
        <div className="filters-head">
          <h2>Refine</h2>
          {active ? (
            <button type="button" className="btn btn-ghost btn-sm" onClick={reset}>
              Clear all
            </button>
          ) : null}
        </div>

      <div className="filter-group">
        <Field label="Keywords">
          <TextInput
            value={filters.keywords}
            placeholder="Title, facility, job ID"
            onChange={(e) => patch({ keywords: e.target.value })}
          />
        </Field>
      </div>

      {!locked?.disciplineId ? (
        <div className="filter-group">
          <Field label="Profession / title">
            <Select
              value={filters.disciplineIds[0] ?? ''}
              onChange={(e) => {
                const disciplineId = e.target.value
                // A specialty from the old discipline doesn't belong to the new
                // one, so it drops rather than lingering as a hidden, mismatched
                // filter the visitor can no longer see or clear from this box.
                const currentSpecialtyId = filters.specialtyIds[0]
                const specialtyStillValid =
                  currentSpecialtyId &&
                  specialties.find((s) => s.id === currentSpecialtyId)?.disciplineId === disciplineId
                patch({
                  disciplineIds: disciplineId ? [disciplineId] : [],
                  specialtyIds: specialtyStillValid ? filters.specialtyIds : [],
                })
              }}
            >
              <option value="">Any credential</option>
              {disciplines.map((discipline) => (
                <option key={discipline.id} value={discipline.id}>
                  {discipline.longName}
                </option>
              ))}
            </Select>
          </Field>
        </div>
      ) : null}

      {!locked?.specialtyId ? (
        <div className="filter-group">
          <Field label="Specialty" disabled={orderedSpecialties.length === 0}>
            <Select
              value={filters.specialtyIds[0] ?? ''}
              onChange={(e) => patch({ specialtyIds: e.target.value ? [e.target.value] : [] })}
              disabled={orderedSpecialties.length === 0}
              aria-label="Specialty"
            >
              <option value="">{effectiveDisciplineId ? 'All specialties' : 'Choose a profession / title first'}</option>
              {orderedSpecialties.map((specialty) => (
                <option key={specialty.id} value={specialty.id}>
                  {specialty.name} ({formatNumber(jobCountForSpecialty(specialty.id))})
                </option>
              ))}
            </Select>
          </Field>
        </div>
      ) : null}

      {!locked?.stateId ? (
        <div className="filter-group stack">
          <Field label="State">
            <Select
              value={filters.stateIds[0] ?? ''}
              onChange={(e) => patch({ stateIds: e.target.value ? [e.target.value] : [] })}
            >
              <option value="">Anywhere</option>
              {states
                .filter((x) => x.isJobLocation)
                .map((state) => (
                  <option key={state.id} value={state.id}>
                    {state.name}
                  </option>
                ))}
            </Select>
          </Field>
          <Field label="Region">
            <Select
              value={filters.regionIds[0] ?? ''}
              onChange={(e) => patch({ regionIds: e.target.value ? [e.target.value] : [] })}
            >
              <option value="">Any region</option>
              {regions.map((region) => (
                <option key={region.id} value={region.id}>
                  {region.name}
                </option>
              ))}
            </Select>
          </Field>
          {/* One box, three kinds of answer. The API geocodes whatever is typed —
              a city, a "city, state" pair or a ZIP — and turns it into a real mile
              radius, so a clinician can search where they are willing to drive
              rather than only where a posting happens to name its city. */}
          <Field
            label="Near"
            hint="A city, “city, state” or a ZIP code."
          >
            <TextInput
              value={filters.city}
              placeholder="e.g. Little Rock, AR or 72201"
              onChange={(e) =>
                patch({
                  city: e.target.value,
                  // Typing a new place abandons any coordinates the URL arrived
                  // with — they describe the old one, and the API would measure
                  // from them and ignore what was just typed.
                  latitude: null,
                  longitude: null,
                  radiusMiles: e.target.value.trim() ? (filters.radiusMiles ?? DEFAULT_RADIUS_MILES) : null,
                })
              }
            />
          </Field>
          <Field label="Within" disabled={!hasOrigin(filters)}>
            <Select
              value={filters.radiusMiles === null ? '' : String(filters.radiusMiles)}
              onChange={(e) => patch({ radiusMiles: e.target.value ? Number(e.target.value) : null })}
              disabled={!hasOrigin(filters)}
              aria-label="Search radius"
            >
              <option value="">Any distance</option>
              {RADIUS_OPTIONS.map((miles) => (
                <option key={miles} value={miles}>
                  {miles} miles
                </option>
              ))}
            </Select>
          </Field>
        </div>
      ) : null}

      <div className="filter-group">
        <Field label="Job duration">
          <Select
            value={filters.jobTypeIds[0] ?? ''}
            onChange={(e) => patch({ jobTypeIds: e.target.value ? [e.target.value] : [] })}
          >
            <option value="">Locum or permanent</option>
            {jobTypes.map((jobType) => (
              <option key={jobType.id} value={jobType.id}>
                {jobType.name}
              </option>
            ))}
          </Select>
        </Field>
      </div>

      <div className="filter-group stack">
        <Field
          label="Pay"
          hint={unit ? undefined : 'Choose a unit to filter on pay — rates and salaries are not comparable on one scale.'}
        >
          <Select
            value={filters.compUnit}
            onChange={(e) => patch({ compUnit: e.target.value, compMin: null, compMax: null })}
          >
            <option value="">Any pay</option>
            {COMP_UNITS.map((option) => (
              <option key={option.value} value={option.value}>
                {option.label}
              </option>
            ))}
          </Select>
        </Field>
        {unit ? (
          <div className="filter-range">
            <TextInput
              type="number"
              inputMode="numeric"
              min={0}
              max={unit.max}
              step={unit.step}
              placeholder="Min"
              value={filters.compMin ?? ''}
              onChange={(e) => patch({ compMin: e.target.value === '' ? null : Number(e.target.value) })}
            />
            <TextInput
              type="number"
              inputMode="numeric"
              min={0}
              max={unit.max}
              step={unit.step}
              placeholder="Max"
              value={filters.compMax ?? ''}
              onChange={(e) => patch({ compMax: e.target.value === '' ? null : Number(e.target.value) })}
            />
          </div>
        ) : null}
      </div>

      <div className="filter-group stack">
        <span className="field-label">Assignment length (weeks)</span>
        <div className="filter-range">
          <TextInput
            type="number"
            inputMode="numeric"
            min={0}
            max={104}
            placeholder="Min"
            value={filters.durationMin ?? ''}
            onChange={(e) => patch({ durationMin: e.target.value === '' ? null : Number(e.target.value) })}
          />
          <TextInput
            type="number"
            inputMode="numeric"
            min={0}
            max={104}
            placeholder="Max"
            value={filters.durationMax ?? ''}
            onChange={(e) => patch({ durationMax: e.target.value === '' ? null : Number(e.target.value) })}
          />
        </div>
      </div>

      <div className="filter-group stack">
        <Field label="Date posted">
          <Select value={filters.postedWithin} onChange={(e) => patch({ postedWithin: e.target.value })}>
            {POSTED_WINDOWS.map((option) => (
              <option key={option.value} value={option.value}>
                {option.label}
              </option>
            ))}
          </Select>
        </Field>
        <Checkbox
          label="Telehealth only"
          checked={filters.telehealthOnly}
          onChange={(next) => patch({ telehealthOnly: next })}
        />
        <Checkbox
          label="Shortage area"
          checked={filters.shortageOnly}
          onChange={(next) => patch({ shortageOnly: next })}
        />
        <p className="muted small">Counties with a geographic HRSA primary care shortage area, whole or in parts. Confirm a site's status with HRSA.</p>
        </div>
      </aside>
    </div>
  )
}

/* ------------------------------------------------------- active filter chips */

function ActiveChips({ search, locked }: { search: JobSearchState; locked?: LockedFilters }) {
  const { specialties, disciplines, states, regions, jobTypes } = useLookups()
  const { filters, patch } = search

  const chips: { key: string; label: string; clear: () => void }[] = []

  if (filters.keywords) chips.push({ key: 'q', label: `“${filters.keywords}”`, clear: () => patch({ keywords: '' }) })
  // The place and its radius clear together. Leaving a "within 50 miles" chip
  // behind after the place is gone leaves a chip that filters nothing.
  if (filters.city || (filters.latitude !== null && filters.longitude !== null)) {
    const where = filters.city || 'that location'
    chips.push({
      key: 'city',
      label: filters.radiusMiles !== null ? `Within ${filters.radiusMiles} mi of ${where}` : where,
      clear: () => patch({ city: '', radiusMiles: null, latitude: null, longitude: null }),
    })
  }

  if (!locked?.specialtyId) {
    for (const id of filters.specialtyIds) {
      const found = specialties.find((x) => x.id === id)
      if (found) chips.push({ key: `sp-${id}`, label: found.name, clear: () => patch({ specialtyIds: [] }) })
    }
  }
  if (!locked?.disciplineId) {
    for (const id of filters.disciplineIds) {
      const found = disciplines.find((x) => x.id === id)
      if (found) chips.push({ key: `di-${id}`, label: found.longName, clear: () => patch({ disciplineIds: [] }) })
    }
  }
  if (!locked?.stateId) {
    for (const id of filters.stateIds) {
      const found = states.find((x) => x.id === id)
      if (found) chips.push({ key: `st-${id}`, label: found.name, clear: () => patch({ stateIds: [] }) })
    }
  }
  for (const id of filters.regionIds) {
    const found = regions.find((x) => x.id === id)
    if (found) chips.push({ key: `rg-${id}`, label: found.name, clear: () => patch({ regionIds: [] }) })
  }
  for (const id of filters.jobTypeIds) {
    const found = jobTypes.find((x) => x.id === id)
    if (found) chips.push({ key: `jt-${id}`, label: found.name, clear: () => patch({ jobTypeIds: [] }) })
  }
  if (filters.compUnit) {
    const unit = COMP_UNITS.find((u) => u.value === filters.compUnit)
    const range =
      filters.compMin !== null || filters.compMax !== null
        ? ` $${formatNumber(filters.compMin ?? 0)}–${filters.compMax !== null ? `$${formatNumber(filters.compMax)}` : 'any'}`
        : ''
    chips.push({
      key: 'pay',
      label: `${unit?.label ?? filters.compUnit}${range}`,
      clear: () => patch({ compUnit: '', compMin: null, compMax: null }),
    })
  }
  if (filters.durationMin !== null || filters.durationMax !== null) {
    chips.push({
      key: 'dur',
      label: `${filters.durationMin ?? 0}–${filters.durationMax ?? '∞'} weeks`,
      clear: () => patch({ durationMin: null, durationMax: null }),
    })
  }
  if (filters.postedWithin) {
    const window = POSTED_WINDOWS.find((w) => w.value === filters.postedWithin)
    chips.push({ key: 'posted', label: window?.label ?? '', clear: () => patch({ postedWithin: '' }) })
  }
  if (filters.telehealthOnly) chips.push({ key: 'tele', label: 'Telehealth', clear: () => patch({ telehealthOnly: false }) })
  if (filters.shortageOnly) chips.push({ key: 'shortage', label: 'Shortage area', clear: () => patch({ shortageOnly: false }) })

  if (chips.length === 0) return null

  return (
    <div className="active-filters">
      {chips.map((chip) => (
        <Chip key={chip.key} tone="blue" onRemove={chip.clear}>
          {chip.label}
        </Chip>
      ))}
    </div>
  )
}

/* ---------------------------------------------------------------- results */

/**
 * The point a radius search is measured from, or null.
 *
 * Only a URL that already carries coordinates gives one: a city is geocoded
 * inside the API and the resolved point is never sent back, so for a typed place
 * there is nothing honest to measure against and the rows simply carry no
 * distance. That is the whole rule, kept in one function so no caller invents an
 * origin of its own.
 */
function searchOrigin(filters: Filters): Point | null {
  if (!hasRadiusSearch(filters)) return null
  if (filters.latitude === null || filters.longitude === null) return null
  return { latitude: filters.latitude, longitude: filters.longitude }
}

export function ResultsView({
  search,
  locked,
  emptyHint,
  saveSearch,
}: {
  search: JobSearchState
  locked?: LockedFilters
  emptyHint?: string
  /** Rendered alongside the job count and sort control, in the same toolbar row. */
  saveSearch?: ReactNode
}) {
  const { filters, patch, setPage, results, loading, error } = search
  const origin = searchOrigin(filters)

  return (
    <div>
      <div className="results-toolbar">
        <span className="results-count">
          {loading && !results ? (
            'Searching…'
          ) : (
            <>
              <b>{formatNumber(results?.totalItems ?? 0)}</b> {results?.totalItems === 1 ? 'job' : 'jobs'}
            </>
          )}
        </span>

        <div className="results-toolbar-actions">
          <label className="results-pagesize">
            <span>Show</span>
            <Select
              value={String(filters.pageSize)}
              onChange={(e) => patch({ pageSize: Number(e.target.value) })}
              aria-label="Results per page"
            >
              {PAGE_SIZES.map((size) => (
                <option key={size} value={size}>
                  {size}
                </option>
              ))}
            </Select>
          </label>

          <label className="results-sort">
            <Select
              value={filters.sort}
              onChange={(e) => patch({ sort: e.target.value as SortKey })}
              aria-label="Sort results"
            >
              {SORT_OPTIONS.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </Select>
          </label>

          {saveSearch}
        </div>
      </div>

      <ActiveChips search={search} locked={locked} />

      {error ? (
        <Notice tone="error">
          {error} — <button type="button" className="btn btn-ghost btn-sm" onClick={() => patch({})}>Try again</button>
        </Notice>
      ) : loading && !results ? (
        <JobListSkeleton rows={Math.min(6, filters.pageSize)} />
      ) : results && results.items.length > 0 ? (
        <>
          <div className="job-list" style={loading ? { opacity: 0.55, transition: 'opacity .15s' } : undefined}>
            {results.items.map((job) => {
              const miles = milesTo(origin, job)
              // The row itself is untouched when there is no distance to show, so
              // an ordinary search renders exactly the markup it always has. See
              // the note in AGENTS.md: when JobRow is next edited the distance
              // belongs inside it and this wrapper should go.
              if (miles === null) return <JobRow key={job.jobId} job={job} />
              return (
                <div key={job.jobId} className="job-hit">
                  <JobRow job={job} />
                  <p className="job-hit-distance tiny faint">
                    <Icon name="mapPin" size={12} /> {formatMiles(miles)}
                  </p>
                </div>
              )
            })}
          </div>
          <Pager
            page={results.pageNumber}
            pageSize={results.pageSize}
            totalItems={results.totalItems}
            totalPages={results.totalPages}
            onChange={setPage}
          />
        </>
      ) : (
        <div className="card">
          <EmptyState
            icon="search"
            title="No jobs match those filters"
            action={
              <div className="row" style={{ justifyContent: 'center' }}>
                <button type="button" className="btn btn-primary" onClick={search.reset}>
                  Clear filters
                </button>
                <Link to="/jobs" className="btn btn-outline">
                  Search everything <Icon name="arrowRight" size={14} />
                </Link>
              </div>
            }
          >
            {emptyHint ?? 'Try widening the pay range, the assignment length, or the location.'}
          </EmptyState>
        </div>
      )}
    </div>
  )
}
