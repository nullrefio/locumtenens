import { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { Pager } from '../../components/Pager'
import { StatusBadge } from '../../components/StatusBadge'
import { EmptyState, Notice, Select, SkeletonLines, TextInput } from '../../components/ui'
import { useToken } from '../../auth/auth'
import { fetchApplications, updateApplicationStatus } from '../../lib/api'
import { formatNumber, formatRelative, initials } from '../../lib/format'
import { PIPELINE } from '../../lib/types'
import type { ApplicationListItem, ApplicationStatus, Paged } from '../../lib/types'

type ViewMode = 'board' | 'list'

/**
 * The applicant inbox, as a pipeline board or a list.
 *
 * The board is the default because a recruiter's real question is "where is
 * everyone", not "who applied most recently". Five columns, and only five —
 * withdrawn and archived applications are exits rather than stages, so they are
 * filtered out of the board instead of occupying two dead columns at the end of it.
 *
 * Moving a card sends a status change with a **null** note, which means "leave the
 * note alone". Sending an empty string would clear whatever the recruiter had
 * written, which is the kind of data loss nobody notices until it matters.
 */
export function FacilityApplicationsPage() {
  const token = useToken()
  const [searchParams, setSearchParams] = useSearchParams()

  const [view, setView] = useState<ViewMode>('board')
  const [data, setData] = useState<Paged<ApplicationListItem> | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [moving, setMoving] = useState<string | null>(null)
  const [draggingId, setDraggingId] = useState<string | null>(null)

  const jobFilter = searchParams.get('jobFilter') ?? ''
  const search = searchParams.get('q') ?? ''
  const showArchived = searchParams.get('archived') === '1'
  const unreadOnly = searchParams.get('unread') === '1'
  const statusFilter = searchParams.get('status') as ApplicationStatus | null
  const page = Number(searchParams.get('page') ?? '1')

  const load = useCallback(() => {
    if (!token) return
    setLoading(true)
    // The board needs every live application at once; the list pages normally.
    fetchApplications(token, {
      jobFilter: jobFilter || undefined,
      search: search || undefined,
      isArchived: showArchived,
      isUnread: unreadOnly || undefined,
      statusFilter: view === 'list' && statusFilter ? [statusFilter] : undefined,
      pageNumber: view === 'board' ? 1 : page,
      pageSize: view === 'board' ? 200 : 25,
      order: 'appliedTimestamp,desc',
    })
      .then((result) => {
        setData(result)
        setLoading(false)
      })
      .catch((err: Error) => {
        setError(err.message)
        setLoading(false)
      })
  }, [token, jobFilter, search, showArchived, unreadOnly, statusFilter, page, view])

  useEffect(load, [load])

  function update(next: Record<string, string | null>) {
    const sp = new URLSearchParams(searchParams)
    for (const [key, value] of Object.entries(next)) {
      if (value === null || value === '') sp.delete(key)
      else sp.set(key, value)
    }
    if (!('page' in next)) sp.delete('page')
    setSearchParams(sp)
  }

  async function move(application: ApplicationListItem, status: ApplicationStatus) {
    if (!token || application.status === status) return

    setMoving(application.applicationId)
    // Optimistic: a board that waits on a round trip before the card moves feels
    // broken even when the request succeeds.
    setData((current) =>
      current
        ? {
            ...current,
            items: current.items.map((x) =>
              x.applicationId === application.applicationId ? { ...x, status, isUnread: false } : x,
            ),
          }
        : current,
    )

    try {
      // null note = leave it alone. See the file header.
      await updateApplicationStatus(token, application.applicationId, status, null)
    } catch (err) {
      setError((err as Error).message)
      load()
    } finally {
      setMoving(null)
    }
  }

  const live = useMemo(
    () => (data?.items ?? []).filter((x) => !x.isWithdrawn && !x.isArchived),
    [data],
  )

  const byStage = useMemo(() => {
    const map = new Map<ApplicationStatus, ApplicationListItem[]>()
    for (const stage of PIPELINE) map.set(stage, [])
    for (const application of live) map.get(application.status)?.push(application)
    return map
  }, [live])

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Applicants</h1>
          <p>
            {data ? `${formatNumber(data.totalItems)} ${showArchived ? 'archived' : 'live'} applications.` : 'Loading…'}{' '}
            Opening one marks it reviewed.
          </p>
        </div>
        <div className="row">
          <button
            type="button"
            className={`btn btn-sm ${view === 'board' ? 'btn-primary' : 'btn-outline'}`}
            onClick={() => setView('board')}
          >
            <Icon name="grid" size={14} /> Board
          </button>
          <button
            type="button"
            className={`btn btn-sm ${view === 'list' ? 'btn-primary' : 'btn-outline'}`}
            onClick={() => setView('list')}
          >
            <Icon name="list" size={14} /> List
          </button>
        </div>
      </div>

      <div className="card card-pad-sm" style={{ marginBottom: 16 }}>
        <div className="row row-wrap" style={{ gap: 10 }}>
          <TextInput
            value={search}
            onChange={(e) => update({ q: e.target.value })}
            placeholder="Search by name, email, job title or job ID"
            style={{ maxWidth: 340 }}
            aria-label="Search applicants"
          />
          <Select
            value={showArchived ? '1' : ''}
            onChange={(e) => update({ archived: e.target.value })}
            aria-label="Archived"
            style={{ width: 'auto', minWidth: 160 }}
          >
            <option value="">Live applications</option>
            <option value="1">Archived</option>
          </Select>
          {jobFilter ? (
            <button type="button" className="chip chip-blue chip-removable" style={{ cursor: 'pointer' }} onClick={() => update({ jobFilter: null })}>
              Filtered to one posting
              <span className="chip-x">
                <Icon name="x" size={11} />
              </span>
            </button>
          ) : null}
        </div>
      </div>

      {view === 'list' ? (
        <div className="status-filters" style={{ marginBottom: 14 }}>
          {PIPELINE.map((stage) => (
            <button
              key={stage}
              type="button"
              className={`status status-${stage.toLowerCase()} status-filter${statusFilter === stage ? ' active' : ''}`}
              onClick={() => update({ status: statusFilter === stage ? null : stage })}
              aria-pressed={statusFilter === stage}
            >
              {stage}
            </button>
          ))}
        </div>
      ) : null}

      {error ? <Notice tone="error">{error}</Notice> : null}

      {loading && !data ? (
        <div className="card card-pad">
          <SkeletonLines count={5} />
        </div>
      ) : !data || data.items.length === 0 ? (
        <div className="card">
          <EmptyState
            icon="users"
            title={showArchived ? 'Nothing archived' : 'No applications yet'}
            action={
              <Link to="/facility/jobs/new" className="btn btn-primary">
                Post a job
              </Link>
            }
          >
            {showArchived
              ? 'Applications you set aside will appear here, with the stage they had reached preserved.'
              : 'Applications arrive here the moment a clinician applies, and open a message thread at the same time.'}
          </EmptyState>
        </div>
      ) : view === 'board' ? (
        <div className="board">
          {PIPELINE.map((stage) => {
            const cards = byStage.get(stage) ?? []
            return (
              <div key={stage} className="board-col">
                <div className="board-col-head">
                  <span>{stage}</span>
                  <span className="n">{cards.length}</span>
                </div>
                <div
                  className="board-col-body"
                  onDragOver={(e) => {
                    if (draggingId) e.preventDefault()
                  }}
                  onDrop={(e) => {
                    e.preventDefault()
                    const id = e.dataTransfer.getData('text/plain') || draggingId
                    const application = live.find((x) => x.applicationId === id)
                    if (application) void move(application, stage)
                    setDraggingId(null)
                  }}
                >
                  {cards.map((application) => (
                    <div
                      key={application.applicationId}
                      className={`board-card${application.isUnread ? ' unread' : ''}${draggingId === application.applicationId ? ' dragging' : ''}`}
                      draggable={moving !== application.applicationId}
                      onDragStart={(e) => {
                        setDraggingId(application.applicationId)
                        e.dataTransfer.effectAllowed = 'move'
                        e.dataTransfer.setData('text/plain', application.applicationId)
                      }}
                      onDragEnd={() => setDraggingId(null)}
                      aria-roledescription="draggable card"
                    >
                      <Link to={`/facility/applications/${application.applicationId}`} style={{ color: 'inherit' }} draggable={false}>
                        <b>{application.clinicianName}</b>
                        {/* Who they are, then what they applied to. The "for" prefix is
                            what stops the two lines reading as the same fact twice when
                            an applicant's specialty matches the posting's. */}
                        <span>
                          {application.clinicianDiscipline ?? '—'}
                          {application.clinicianYearsExperience ? ` · ${application.clinicianYearsExperience} yrs` : ''}
                        </span>
                        <span className="tiny faint">for {application.jobTitle.split('—')[0].trim()}</span>
                      </Link>
                      <div className="row" style={{ marginTop: 8, gap: 5 }}>
                        {application.isLicensedInJobState ? (
                          <span className="chip chip-green">
                            <Icon name="check" size={11} /> Licensed
                          </span>
                        ) : null}
                        <span className="tiny faint">{formatRelative(application.appliedTimestamp)}</span>
                      </div>
                    </div>
                  ))}
                  {cards.length === 0 ? <p className="tiny faint" style={{ padding: 8 }}>Nothing here.</p> : null}
                </div>
              </div>
            )
          })}
        </div>
      ) : (
        <>
          <div className="card">
            {data.items.map((application) => (
              <Link
                key={application.applicationId}
                to={`/facility/applications/${application.applicationId}`}
                className={`applicant${application.isUnread ? ' unread' : ''}`}
                style={{ color: 'inherit' }}
              >
                <span className="applicant-avatar" aria-hidden="true">
                  {initials(application.clinicianName)}
                </span>
                <div>
                  <span className="applicant-name">{application.clinicianName}</span>
                  <div className="applicant-head">
                    {application.clinicianHeadline ?? application.clinicianSpecialty ?? 'Profile not completed'}
                  </div>
                  <div className="applicant-meta">
                    <span className="chip">{application.jobTitle.split('—')[0].trim()}</span>
                    {application.clinicianDiscipline ? <span className="chip">{application.clinicianDiscipline}</span> : null}
                    {application.clinicianYearsExperience ? (
                      <span className="chip">{application.clinicianYearsExperience} yrs</span>
                    ) : null}
                    {application.isLicensedInJobState ? (
                      <span className="chip chip-green">
                        <Icon name="check" size={11} /> Licensed in state
                      </span>
                    ) : (
                      <span className="chip chip-amber">Needs licensure</span>
                    )}
                  </div>
                  {application.textPreview ? (
                    <p className="job-row-summary" style={{ marginTop: 8 }}>
                      {application.textPreview}
                    </p>
                  ) : null}
                </div>
                <div className="applicant-aside">
                  <StatusBadge
                    status={application.status}
                    isWithdrawn={application.isWithdrawn}
                    isArchived={application.isArchived}
                  />
                  <span className="tiny faint">{formatRelative(application.appliedTimestamp)}</span>
                  {application.isUnread ? <span className="chip chip-blue">New</span> : null}
                </div>
              </Link>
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
  )
}
