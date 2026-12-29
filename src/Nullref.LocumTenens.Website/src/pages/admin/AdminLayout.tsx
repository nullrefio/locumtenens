import { Outlet } from 'react-router-dom'
import { SectionLayout } from '../../components/SectionLayout'
import { Notice } from '../../components/ui'
import { useAuth } from '../../auth/auth'
import { canAccessAdmin } from '../../lib/api'
import { ADMIN_TABS } from './nav'

/**
 * The Admin section: a site admin's own area, separate from the facility portal. Everything under
 * `/admin` renders inside this layout, which owns the guard and the section bar.
 *
 * The guard is a courtesy. The API refuses every Admin request from a seat that is not a site
 * admin (403), so a person who types the URL sees this notice and nothing else, and one whose flag
 * was revoked after sign-in gets the same refusal from the first call. The route itself is already
 * behind `Protected user="facility"` in `App.tsx`.
 */
export function AdminLayout() {
  const { session } = useAuth()
  if (!session) return null

  if (!canAccessAdmin(session)) {
    return (
      <SectionLayout title="Admin" nav={[]}>
        <div className="container dash">
          <Notice tone="error">
            The Admin section is for site administrators, and your seat is not one. If you need
            access, ask a site administrator to grant it, then sign in again.
          </Notice>
        </div>
      </SectionLayout>
    )
  }

  return (
    <SectionLayout title="Admin" nav={ADMIN_TABS}>
      <Outlet />
    </SectionLayout>
  )
}
