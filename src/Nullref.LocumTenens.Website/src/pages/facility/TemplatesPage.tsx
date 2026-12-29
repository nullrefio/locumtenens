import { useCallback, useEffect, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { Pager } from '../../components/Pager'
import { Chip, ConfirmDialog, EmptyState, Notice, SkeletonLines, TextInput } from '../../components/ui'
import { useToken } from '../../auth/auth'
import { deleteJobTemplate, fetchJobTemplates } from '../../lib/api'
import { formatNumber, formatPay, formatRelative } from '../../lib/format'
import type { JobTemplateListItem, Paged } from '../../lib/types'

/**
 * The facility's reusable posting skeletons.
 *
 * A template is not a posting: it carries no start date and no coordinates, and
 * nothing links a posting back to the template it came from — editing a template
 * next month does not rewrite a job published from it last month. That is the
 * whole point of the feature. A department that opens the same locum cover four
 * times a year should type it once.
 *
 * "Use" hands off to the ordinary new-posting form with the template's id in the
 * query string, so there is one place a posting gets written and reviewed rather
 * than a second, quieter one behind the template list.
 */
export function FacilityTemplatesPage() {
  const token = useToken()
  const [searchParams, setSearchParams] = useSearchParams()

  const [data, setData] = useState<Paged<JobTemplateListItem> | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [deleting, setDeleting] = useState<JobTemplateListItem | null>(null)
  const [busy, setBusy] = useState(false)

  const search = searchParams.get('q') ?? ''
  const page = Number(searchParams.get('page') ?? '1')

  const load = useCallback(() => {
    if (!token) return
    setLoading(true)
    fetchJobTemplates(token, {
      search: search || undefined,
      pageNumber: page,
      pageSize: 25,
      order: 'createdTimestamp,desc',
    })
      .then((result) => {
        setData(result)
        setLoading(false)
      })
      .catch((err: Error) => {
        setError(err.message)
        setLoading(false)
      })
  }, [token, search, page])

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

  async function confirmDelete() {
    if (!token || !deleting) return
    setBusy(true)
    try {
      await deleteJobTemplate(token, deleting.jobTemplateId)
      setDeleting(null)
      load()
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Posting templates</h1>
          <p>{data ? `${formatNumber(data.totalItems)} templates.` : 'Loading…'}</p>
        </div>
        <Link to="/facility/templates/new" className="btn btn-go">
          <Icon name="plus" size={15} /> New template
        </Link>
      </div>

      <div className="card card-pad-sm" style={{ marginBottom: 16 }}>
        <TextInput
          value={search}
          onChange={(e) => update({ q: e.target.value })}
          placeholder="Search templates by name or title"
          style={{ maxWidth: 360 }}
          aria-label="Search templates"
        />
      </div>

      {error ? <Notice tone="error">{error}</Notice> : null}

      {loading && !data ? (
        <div className="card card-pad">
          <SkeletonLines count={4} />
        </div>
      ) : !data || data.items.length === 0 ? (
        <div className="card">
          <EmptyState
            icon="archive"
            title="No templates yet"
            action={
              <Link to="/facility/templates/new" className="btn btn-primary">
                Create your first template
              </Link>
            }
          >
            Save the shape of a posting you run more than once — the specialty, the requirements, the rate — and a new
            one becomes a start date and a click.
          </EmptyState>
        </div>
      ) : (
        <>
          <div className="card table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Template</th>
                  <th>Specialty</th>
                  <th>Where</th>
                  <th>Rate</th>
                  <th>Used</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {data.items.map((template) => (
                  <tr key={template.jobTemplateId}>
                    <td style={{ maxWidth: 300 }}>
                      <Link to={`/facility/templates/${template.jobTemplateId}`} className="strong">
                        {template.name}
                      </Link>
                      <div className="tiny faint">{template.title}</div>
                    </td>
                    <td>
                      <Chip tone="blue">{template.specialty}</Chip>
                      <div className="tiny faint" style={{ marginTop: 4 }}>
                        {template.discipline}
                      </div>
                    </td>
                    <td>
                      {template.city ? `${template.city}, ` : ''}
                      {template.stateAbbr ?? <span className="tiny faint">Set per posting</span>}
                    </td>
                    <td className="num">
                      {template.compValue != null ? (
                        formatPay(template.compValue, template.compUnit, template.compValueMax)
                      ) : (
                        <span className="tiny faint">Set per posting</span>
                      )}
                    </td>
                    <td className="tiny faint num">
                      {template.useCount === 0
                        ? 'Never'
                        : `${formatNumber(template.useCount)}× · last ${formatRelative(template.lastUsedTimestamp)}`}
                    </td>
                    <td>
                      <div className="row" style={{ gap: 4, justifyContent: 'flex-end' }}>
                        <Link
                          to={`/facility/jobs/new?template=${template.jobTemplateId}`}
                          className="btn btn-outline btn-sm"
                        >
                          Use
                        </Link>
                        <Link
                          to={`/facility/templates/${template.jobTemplateId}`}
                          className="btn btn-ghost btn-sm"
                          title="Edit"
                          aria-label={`Edit ${template.name}`}
                        >
                          <Icon name="edit" size={14} />
                        </Link>
                        <button
                          type="button"
                          className="btn btn-ghost btn-sm"
                          title="Delete"
                          aria-label={`Delete ${template.name}`}
                          onClick={() => setDeleting(template)}
                        >
                          <Icon name="trash" size={14} />
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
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

      <ConfirmDialog
        open={deleting !== null}
        title="Delete this template?"
        text={`"${deleting?.name ?? ''}" is removed. Postings already created from it are untouched — nothing links them back to it.`}
        confirmLabel="Delete"
        busy={busy}
        onConfirm={() => void confirmDelete()}
        onCancel={() => setDeleting(null)}
      />
    </div>
  )
}
