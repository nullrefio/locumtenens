import { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { Pager } from '../../components/Pager'
import { JobStatusBadge, jobStatusLabel } from '../../components/StatusPills'
import { Checkbox, Chip, ConfirmDialog, EmptyState, Field, Notice, Select, SkeletonLines, TextInput } from '../../components/ui'
import { useToken } from '../../auth/auth'
import { deleteJob, duplicateJob, fetchMyJobs, setBulkJobStatus, setJobStatus } from '../../lib/api'
import type { JobQuery } from '../../lib/api'
import { COMP_UNITS } from '../../lib/jobSearch'
import { useLookups } from '../../lib/lookups'
import { formatDate, formatNumber, formatPay, formatRelative } from '../../lib/format'
import { jobPath } from '../../lib/seo'
import { JOB_STATUSES } from '../../lib/types'
import type { JobListItem, JobStatus, Paged } from '../../lib/types'

/**
 * The facility's own postings, and the lifecycle controls for them.
 *
 * Unlike the public search this includes every status, because a recruiter needs
 * to see the draft they have not finished and the role they filled last month as
 * well as what is live right now. Status is the first column for the same reason:
 * it is the question being asked when this page is opened.
 *
 * Which moves are legal is the API's decision, not this page's — `SetStatus`
 * refuses what it refuses, and the row shows the moves that make sense from where
 * a posting is rather than reimplementing the state machine here. The one thing
 * this page does decide is what to *call* them: "Publish", "Pause", "Mark filled"
 * and "Close" are verbs; `Published` and `Filled` are not.
 *
 * Selection is per posting and survives paging only within the page it was made
 * on — a bulk action that silently reaches rows the recruiter can no longer see
 * is a bulk action nobody will trust twice. The result says how many actually
 * changed, because the API skips what it cannot move.
 *
 * A lone keyword box does not scale to a couple thousand postings, so the plain
 * text filter this page used to have is gone. In its place is a left-hand REFINE
 * panel — the same "Refine" pattern `FilterPanel` (components/Results.tsx) gives
 * the public clinician search, rebuilt here against `/jobs/mine` instead of
 * `/jobs/search` because the two need different lookups (`statusFilter` is
 * facility-only, and there is no radius/telehealth angle on a facility's own
 * list). `Setting` and `Shift` are shown on every row but are stored as free
 * text on `Job` with no matching query filter on `JobListQueryModel` — see
 * `WebsiteApi/AGENTS.md` — so they are not offered as filters here either; a
 * facet on either would need a server-side change first.
 */

/** The moves worth offering from each status. The API is what actually allows or refuses them. */
const MOVES: Record<JobStatus, JobStatus[]> = {
  Draft: ['Published'],
  Published: ['Paused', 'Filled', 'Closed'],
  Paused: ['Published', 'Closed'],
  Filled: ['Published', 'Closed'],
  Closed: ['Published'],
}

const MOVE_LABEL: Record<JobStatus, string> = {
  Draft: 'Back to draft',
  Published: 'Publish',
  Paused: 'Pause',
  Filled: 'Mark filled',
  Closed: 'Close',
}

export function FacilityJobsPage() {
  const token = useToken()
  const navigate = useNavigate()
  const [searchParams, setSearchParams] = useSearchParams()
  const { disciplines, specialties, states, regions, jobTypes } = useLookups()

  const [data, setData] = useState<Paged<JobListItem> | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [deleting, setDeleting] = useState<JobListItem | null>(null)
  const [busy, setBusy] = useState(false)
  const [selected, setSelected] = useState<string[]>([])
  const [bulkStatus, setBulkStatus] = useState<JobStatus | ''>('')
  const [mobileFiltersOpen, setMobileFiltersOpen] = useState(false)

  const search = searchParams.get('q') ?? ''
  const statusFilter = (searchParams.get('status') ?? '') as JobStatus | ''
  const disciplineId = searchParams.get('discipline') ?? ''
  const specialtyId = searchParams.get('specialty') ?? ''
  const stateId = searchParams.get('state') ?? ''
  const regionId = searchParams.get('region') ?? ''
  const jobTypeIds = searchParams.getAll('type')
  // A stable string for the load callback's dependency list; the array itself is new every render.
  const jobTypeKey = jobTypeIds.join(',')
  const compUnit = searchParams.get('unit') ?? ''
  const compMin = searchParams.get('payMin')
  const compMax = searchParams.get('payMax')
  const durationMin = searchParams.get('durMin')
  const durationMax = searchParams.get('durMax')
  const startFrom = searchParams.get('startFrom') ?? ''
  const startTo = searchParams.get('startTo') ?? ''
  const page = Number(searchParams.get('page') ?? '1')

  const hasActiveFilters = Boolean(
    search ||
      statusFilter ||
      disciplineId ||
      specialtyId ||
      stateId ||
      regionId ||
      jobTypeIds.length ||
      compUnit ||
      durationMin ||
      durationMax ||
      startFrom ||
      startTo,
  )

  // The specialty box only ever offers what belongs to the discipline already
  // chosen — same rule the public `FilterPanel` uses, so a recruiter never sees
  // a specialty from an unrelated credential in their own list either.
  const availableSpecialties = useMemo(
    () =>
      disciplineId
        ? specialties.filter((specialty) => specialty.disciplineId === disciplineId).sort((a, b) => a.name.localeCompare(b.name))
        : [...specialties].sort((a, b) => a.name.localeCompare(b.name)),
    [specialties, disciplineId],
  )

  const unit = COMP_UNITS.find((u) => u.value === compUnit)

  const load = useCallback(() => {
    if (!token) return
    setLoading(true)
    const query: JobQuery = {
      search: search || undefined,
      statusFilter: statusFilter ? [statusFilter] : undefined,
      disciplineFilter: disciplineId ? [disciplineId] : undefined,
      specialtyFilter: specialtyId ? [specialtyId] : undefined,
      stateFilter: stateId ? [stateId] : undefined,
      regionFilter: regionId ? [regionId] : undefined,
      jobTypeFilter: jobTypeIds.length ? jobTypeIds : undefined,
      pageNumber: page,
      pageSize: 25,
      order: 'postedDate,desc',
    }
    if (compUnit) {
      query.compUnitFilter = compUnit
      if (compMin) query.compValueMin = Number(compMin)
      if (compMax) query.compValueMax = Number(compMax)
    }
    if (durationMin) query.durationWeeksMin = Number(durationMin)
    if (durationMax) query.durationWeeksMax = Number(durationMax)
    if (startFrom) query.startDateFrom = startFrom
    if (startTo) query.startDateTo = startTo

    fetchMyJobs(token, query)
      .then((result) => {
        setData(result)
        setLoading(false)
        // Anything no longer on screen drops out of the selection with it.
        setSelected((current) => current.filter((id) => result.items.some((job) => job.jobId === id)))
      })
      .catch((err: Error) => {
        setError(err.message)
        setLoading(false)
      })
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [
    token,
    search,
    statusFilter,
    disciplineId,
    specialtyId,
    stateId,
    regionId,
    jobTypeKey,
    compUnit,
    compMin,
    compMax,
    durationMin,
    durationMax,
    startFrom,
    startTo,
    page,
  ])

  useEffect(load, [load])

  function update(next: Record<string, string | null>) {
    const sp = new URLSearchParams(searchParams)
    for (const [key, value] of Object.entries(next)) {
      if (!value) sp.delete(key)
      else sp.set(key, value)
    }
    if (!('page' in next)) sp.delete('page')
    setSearchParams(sp)
  }

  function toggleJobType(jobTypeId: string) {
    const sp = new URLSearchParams(searchParams)
    const current = sp.getAll('type')
    sp.delete('type')
    const next = current.includes(jobTypeId) ? current.filter((id) => id !== jobTypeId) : [...current, jobTypeId]
    next.forEach((id) => sp.append('type', id))
    sp.delete('page')
    setSearchParams(sp)
  }

  function clearFilters() {
    setSearchParams(new URLSearchParams())
  }

  async function run(work: () => Promise<string | void>) {
    if (!token) return
    setBusy(true)
    setError(null)
    setMessage(null)
    try {
      const note = await work()
      load()
      if (note) setMessage(note)
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  function toggle(jobId: string) {
    setSelected((current) =>
      current.includes(jobId) ? current.filter((id) => id !== jobId) : [...current, jobId],
    )
  }

  const allOnPageSelected = Boolean(data && data.items.length > 0 && selected.length === data.items.length)

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Your postings</h1>
          <p>
            {data
              ? `${formatNumber(data.totalItems)} ${statusFilter ? jobStatusLabel(statusFilter).toLowerCase() : ''} ${data.totalItems === 1 ? 'posting' : 'postings'}.`
              : 'Loading…'}
          </p>
        </div>
        <div className="row">
          <Link to="/facility/templates" className="btn btn-outline">
            <Icon name="archive" size={15} /> Templates
          </Link>
          <Link to="/facility/jobs/new" className="btn btn-go">
            <Icon name="plus" size={15} /> Post a job
          </Link>
        </div>
      </div>

      {error ? <Notice tone="error">{error}</Notice> : null}
      {message ? <Notice tone="success">{message}</Notice> : null}

      {selected.length > 0 ? (
        <div className="card card-pad-sm bulk-bar">
          <span className="small">
            <strong className="num">{selected.length}</strong> selected
          </span>
          <Select
            value={bulkStatus}
            onChange={(e) => setBulkStatus(e.target.value as JobStatus | '')}
            aria-label="Move the selected postings to"
          >
            <option value="">Move them to…</option>
            {JOB_STATUSES.map((status) => (
              <option key={status} value={status}>
                {jobStatusLabel(status)}
              </option>
            ))}
          </Select>
          <button
            type="button"
            className="btn btn-primary btn-sm"
            disabled={busy || !bulkStatus}
            onClick={() =>
              void run(async () => {
                const result = await setBulkJobStatus(token!, selected, bulkStatus as JobStatus)
                setSelected([])
                setBulkStatus('')
                return result.skippedJobIds.length > 0
                  ? `${result.changed} of ${result.requested} moved. ${result.skippedJobIds.length} could not go to ${jobStatusLabel(bulkStatus as JobStatus)} from where they were.`
                  : `${result.changed} ${result.changed === 1 ? 'posting' : 'postings'} moved.`
              })
            }
          >
            Apply
          </button>
          <button type="button" className="btn btn-ghost btn-sm" onClick={() => setSelected([])} disabled={busy}>
            Clear
          </button>
        </div>
      ) : null}

      <div className="jobs-layout">
        <button
          type="button"
          className="filters-toggle"
          onClick={() => setMobileFiltersOpen((v) => !v)}
          aria-expanded={mobileFiltersOpen}
          aria-controls="postings-filters"
        >
          <Icon name="sliders" size={15} />
          Refine{hasActiveFilters ? ' •' : ''}
          <Icon name="chevronDown" size={14} />
        </button>

        <aside id="postings-filters" className={`filters${mobileFiltersOpen ? ' open' : ''}`} aria-label="Refine postings">
          <div className="filters-head">
            <h2>Refine</h2>
            {hasActiveFilters ? (
              <button type="button" className="btn btn-ghost btn-sm" onClick={clearFilters}>
                Clear all
              </button>
            ) : null}
          </div>

          <div className="filter-group">
            <Field label="Keywords">
              <TextInput
                value={search}
                placeholder="Title, reference ID or city"
                onChange={(e) => update({ q: e.target.value })}
                aria-label="Search postings"
              />
            </Field>
          </div>

          <div className="filter-group">
            <Field label="Status">
              <Select value={statusFilter} onChange={(e) => update({ status: e.target.value })} aria-label="Filter by status">
                <option value="">All statuses</option>
                {JOB_STATUSES.map((status) => (
                  <option key={status} value={status}>
                    {jobStatusLabel(status)}
                  </option>
                ))}
              </Select>
            </Field>
          </div>

          <div className="filter-group">
            <Field label="Discipline">
              <Select
                value={disciplineId}
                onChange={(e) => {
                  const nextDisciplineId = e.target.value
                  const specialtyStillValid =
                    specialtyId && specialties.find((s) => s.id === specialtyId)?.disciplineId === nextDisciplineId
                  const sp = new URLSearchParams(searchParams)
                  if (nextDisciplineId) sp.set('discipline', nextDisciplineId)
                  else sp.delete('discipline')
                  if (!specialtyStillValid) sp.delete('specialty')
                  sp.delete('page')
                  setSearchParams(sp)
                }}
              >
                <option value="">All disciplines</option>
                {disciplines.map((discipline) => (
                  <option key={discipline.id} value={discipline.id}>
                    {discipline.longName}
                  </option>
                ))}
              </Select>
            </Field>
          </div>

          <div className="filter-group">
            <Field label="Specialty">
              <Select value={specialtyId} onChange={(e) => update({ specialty: e.target.value })}>
                <option value="">All specialties</option>
                {availableSpecialties.map((specialty) => (
                  <option key={specialty.id} value={specialty.id}>
                    {specialty.name}
                  </option>
                ))}
              </Select>
            </Field>
          </div>

          <div className="filter-group stack">
            <Field label="State">
              <Select value={stateId} onChange={(e) => update({ state: e.target.value })}>
                <option value="">All states</option>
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
              <Select value={regionId} onChange={(e) => update({ region: e.target.value })}>
                <option value="">All regions</option>
                {regions.map((region) => (
                  <option key={region.id} value={region.id}>
                    {region.name}
                  </option>
                ))}
              </Select>
            </Field>
          </div>

          <div className="filter-group stack">
            <span className="field-label">Job type</span>
            {jobTypes.map((jobType) => (
              <Checkbox
                key={jobType.id}
                label={jobType.name}
                checked={jobTypeIds.includes(jobType.id)}
                onChange={() => toggleJobType(jobType.id)}
              />
            ))}
          </div>

          <div className="filter-group stack">
            <Field
              label="Pay unit"
              hint={unit ? undefined : 'Choose a unit to filter on pay — rates and salaries are not comparable on one scale.'}
            >
              <Select
                value={compUnit}
                onChange={(e) => {
                  const sp = new URLSearchParams(searchParams)
                  if (e.target.value) sp.set('unit', e.target.value)
                  else sp.delete('unit')
                  sp.delete('payMin')
                  sp.delete('payMax')
                  sp.delete('page')
                  setSearchParams(sp)
                }}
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
                  value={compMin ?? ''}
                  onChange={(e) => update({ payMin: e.target.value || null })}
                />
                <TextInput
                  type="number"
                  inputMode="numeric"
                  min={0}
                  max={unit.max}
                  step={unit.step}
                  placeholder="Max"
                  value={compMax ?? ''}
                  onChange={(e) => update({ payMax: e.target.value || null })}
                />
              </div>
            ) : null}
          </div>

          <div className="filter-group stack">
            <span className="field-label">Duration (weeks)</span>
            <div className="filter-range">
              <TextInput
                type="number"
                inputMode="numeric"
                min={0}
                max={104}
                placeholder="Min"
                value={durationMin ?? ''}
                onChange={(e) => update({ durMin: e.target.value || null })}
              />
              <TextInput
                type="number"
                inputMode="numeric"
                min={0}
                max={104}
                placeholder="Max"
                value={durationMax ?? ''}
                onChange={(e) => update({ durMax: e.target.value || null })}
              />
            </div>
          </div>

          <div className="filter-group stack">
            <span className="field-label">Start date</span>
            <div className="filter-range filter-range--stacked">
              <TextInput
                type="date"
                aria-label="Starts on or after"
                value={startFrom}
                onChange={(e) => update({ startFrom: e.target.value || null })}
              />
              <TextInput
                type="date"
                aria-label="Starts on or before"
                value={startTo}
                onChange={(e) => update({ startTo: e.target.value || null })}
              />
            </div>
          </div>
        </aside>

        <div className="jobs-main">
          {loading && !data ? (
            <div className="card card-pad">
              <SkeletonLines count={4} />
            </div>
          ) : !data || data.items.length === 0 ? (
            <div className="card">
              <EmptyState
                icon="briefcase"
                title={hasActiveFilters ? 'No postings match those filters' : 'No postings yet'}
                action={
                  hasActiveFilters ? (
                    <button type="button" className="btn btn-primary" onClick={clearFilters}>
                      Clear filters
                    </button>
                  ) : (
                    <Link to="/facility/jobs/new" className="btn btn-primary">
                      Post your first job
                    </Link>
                  )
                }
              >
                A posting appears on its specialty and state pages the moment you publish it.
              </EmptyState>
            </div>
          ) : (
            <>
              <div className="posting-list-head">
                <label className="checkbox">
                  <input
                    type="checkbox"
                    checked={allOnPageSelected}
                    aria-label="Select every posting on this page"
                    onChange={(e) => setSelected(e.target.checked ? data.items.map((job) => job.jobId) : [])}
                  />
                  <span>
                    Select all {data.items.length} on this page
                  </span>
                </label>
              </div>

              {/* One posting per card rather than one row per table column: a
                  title, a job ID and a pay range don't share a natural width, so
                  forcing them into aligned columns is what produced the ragged,
                  hard-to-scan grid this replaced. Every fact still has a fixed
                  place — it just wraps to fit what it holds instead of a column
                  that has to fit the longest title on the page. */}
              <div className="job-list posting-list">
                {data.items.map((job) => (
                  <article
                    key={job.jobId}
                    className={`posting-card${selected.includes(job.jobId) ? ' row-selected' : ''}`}
                  >
                    <input
                      type="checkbox"
                      className="posting-card-check"
                      checked={selected.includes(job.jobId)}
                      aria-label={`Select ${job.title}`}
                      onChange={() => toggle(job.jobId)}
                    />

                    <div className="posting-card-body">
                      {/* The title goes to the public page. A draft has no public
                          page worth reading, so it links to the edit form instead. */}
                      {job.status === 'Draft' ? (
                        <Link to={`/facility/jobs/${job.jobId}`} className="job-row-title">
                          {job.title.split('—')[0].trim()}
                        </Link>
                      ) : (
                        <Link to={jobPath(job)} className="job-row-title">
                          {job.title.split('—')[0].trim()}
                        </Link>
                      )}

                      <div className="job-row-meta">
                        <span className="m">{job.discipline}</span>
                        <span className="m">{job.specialty}</span>
                        <span className="m">{job.jobType}</span>
                        <span className="m">
                          <Icon name="mapPin" size={14} />
                          {job.city}, {job.stateAbbr}
                        </span>
                      </div>

                      <div className="job-row-meta">
                        <span className="m num">{formatPay(job.compValue, job.compUnit, job.compValueMax)}</span>
                        {job.setting ? <span className="m">{job.setting}</span> : null}
                        {job.shift ? <span className="m">{job.shift}</span> : null}
                        <span className="m">{job.openPositions} {job.openPositions === 1 ? 'position' : 'positions'}</span>
                        <span className="m">
                          <Icon name="calendar" size={14} />
                          Starts {formatDate(job.startDate, 'Flexible')}
                        </span>
                      </div>

                      <div className="tiny faint num" style={{ marginTop: 7 }}>
                        {[
                          job.referenceId,
                          `Posted ${formatRelative(job.postedDate)}`,
                          job.applicationCount ? `${formatNumber(job.applicationCount)} applicants` : null,
                          job.viewCount ? `${formatNumber(job.viewCount)} views` : null,
                        ]
                          .filter(Boolean)
                          .join(' · ')}
                      </div>

                      <div className="posting-card-footer">
                        <div className="job-row-chips">
                          <JobStatusBadge status={job.status} />
                          {job.hot ? (
                            <Chip tone="red" icon="trendUp">
                              Urgent
                            </Chip>
                          ) : null}
                          {job.featured ? (
                            <Chip tone="amber" icon="star">
                              Featured
                            </Chip>
                          ) : null}
                        </div>

                        <div className="row row-wrap posting-card-actions">
                          {MOVES[job.status].map((next) => (
                            <button
                              key={next}
                              type="button"
                              className="btn btn-ghost btn-sm"
                              disabled={busy}
                              onClick={() =>
                                void run(async () => {
                                  await setJobStatus(token!, job.jobId, next)
                                  return `${job.referenceId} is now ${jobStatusLabel(next).toLowerCase()}.`
                                })
                              }
                            >
                              {MOVE_LABEL[next]}
                            </button>
                          ))}
                          <button
                            type="button"
                            className="btn btn-ghost btn-sm"
                            title="Duplicate as a new draft"
                            aria-label={`Duplicate ${job.title}`}
                            disabled={busy}
                            onClick={() =>
                              void run(async () => {
                                const copy = await duplicateJob(token!, job.jobId)
                                navigate(`/facility/jobs/${copy.jobId}`)
                              })
                            }
                          >
                            <Icon name="list" size={14} />
                          </button>
                          <Link
                            to={`/facility/applications?jobFilter=${job.jobId}`}
                            className="btn btn-ghost btn-sm"
                            title="Applicants for this posting"
                            aria-label={`Applicants for ${job.title}`}
                          >
                            <Icon name="users" size={14} />
                          </Link>
                          <Link
                            to={`/facility/jobs/${job.jobId}`}
                            className="btn btn-ghost btn-sm"
                            title="Edit"
                            aria-label={`Edit ${job.title}`}
                          >
                            <Icon name="edit" size={14} />
                          </Link>
                          <button
                            type="button"
                            className="btn btn-ghost btn-sm"
                            title="Take down"
                            aria-label={`Take down ${job.title}`}
                            onClick={() => setDeleting(job)}
                          >
                            <Icon name="trash" size={14} />
                          </button>
                        </div>
                      </div>
                    </div>
                  </article>
                ))}
              </div>

              <Pager
                page={data.pageNumber}
                pageSize={data.pageSize}
                totalItems={data.totalItems}
                totalPages={data.totalPages}
                onChange={(next) => update({ page: String(next) })}
              />
            </>
          )}
        </div>
      </div>

      <ConfirmDialog
        open={deleting !== null}
        title="Take this posting down?"
        text="It stops appearing in search immediately. Applications already made are kept, and so is their history. To stop it being found without removing it, close or pause it instead."
        confirmLabel="Take it down"
        busy={busy}
        onConfirm={() =>
          void run(async () => {
            await deleteJob(token!, deleting!.jobId)
            setDeleting(null)
            return 'Posting taken down.'
          })
        }
        onCancel={() => setDeleting(null)}
      />
    </div>
  )
}
