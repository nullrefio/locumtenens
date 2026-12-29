import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { JobRow } from '../../components/JobRow'
import { EmptyState, JobListSkeleton, Notice } from '../../components/ui'
import { useToken } from '../../auth/auth'
import { useJobActions } from '../../lib/jobActions'
import { fetchSavedJobs } from '../../lib/api'
import { formatNumber } from '../../lib/format'
import type { JobListItem } from '../../lib/types'

export function ClinicianSavedJobsPage() {
  const token = useToken()
  const { savedJobIds } = useJobActions()
  const [jobs, setJobs] = useState<JobListItem[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  // Re-fetching when the id set changes keeps this list in step with a bookmark
  // removed from the row itself — otherwise an unsaved job sits here until reload.
  useEffect(() => {
    if (!token) return
    let cancelled = false
    fetchSavedJobs(token)
      .then((res) => !cancelled && setJobs(res.items))
      .catch((err: Error) => !cancelled && setError(err.message))
    return () => {
      cancelled = true
    }
  }, [token, savedJobIds.size])

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Saved jobs</h1>
          <p>{jobs ? `${formatNumber(jobs.length)} saved.` : 'Loading…'} Saved postings disappear once they are filled.</p>
        </div>
        <Link to="/jobs" className="btn btn-outline btn-sm">
          Find more jobs
        </Link>
      </div>

      {error ? <Notice tone="error">{error}</Notice> : null}

      {jobs === null && error ? null : jobs === null ? (
        <JobListSkeleton rows={4} />
      ) : jobs.length === 0 ? (
        <div className="card">
          <EmptyState
            icon="bookmark"
            title="Nothing saved yet"
            action={
              <Link to="/jobs" className="btn btn-primary">
                Search jobs
              </Link>
            }
          >
            Use the bookmark on any posting to keep it here while you decide.
          </EmptyState>
        </div>
      ) : (
        <div className="job-list">
          {jobs.map((job) => (
            <JobRow key={job.jobId} job={job} />
          ))}
        </div>
      )}
    </div>
  )
}
