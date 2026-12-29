import { useCallback, useEffect, useState } from 'react'
import { Icon } from '../../components/Icons'
import { SeatRoleBadge, roleLabel } from '../../components/StatusPills'
import { Chip, ConfirmDialog, Field, Notice, Select, SkeletonLines, TextInput } from '../../components/ui'
import { useToken } from '../../auth/auth'
import {
  deactivateFacilitySeat,
  fetchFacilitySeats,
  inviteFacilitySeat,
  updateFacilitySeatRole,
} from '../../lib/api'
import { formatRelative } from '../../lib/format'
import { FACILITY_ROLES } from '../../lib/types'
import type { FacilitySeat, FacilityUserRole, InviteSeatWrite } from '../../lib/types'

/**
 * Who else at this facility has an account, and what they can do.
 *
 * Every role can read this list — knowing who your colleagues are is not a
 * privilege — and only an Admin can change it. The controls a non-Admin cannot
 * use are hidden rather than disabled, because a row of grayed buttons is a row of
 * questions. **That hiding is a courtesy, not the rule**: the API checks the
 * caller's own seat on every write and answers 403 regardless of what this page
 * rendered, which is the only reason hiding is safe to do at all.
 *
 * Removing a seat deactivates it. The row stays, so the postings and notes and
 * offers that person created stay attributed to a name rather than becoming
 * anonymous the day they leave.
 */

const BLANK_INVITE: InviteSeatWrite = {
  firstName: '',
  lastName: '',
  email: '',
  role: 'Recruiter',
  jobTitle: null,
  phoneOffice: null,
}

export function TeamSeatsSection({ selfId }: { selfId: string }) {
  const token = useToken()
  const [seats, setSeats] = useState<FacilitySeat[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [inviting, setInviting] = useState(false)
  const [invite, setInvite] = useState<InviteSeatWrite>(BLANK_INVITE)
  const [removing, setRemoving] = useState<FacilitySeat | null>(null)

  const load = useCallback(async () => {
    if (!token) return
    const list = await fetchFacilitySeats(token)
    setSeats(list.items)
  }, [token])

  useEffect(() => {
    let cancelled = false
    load().catch((err: Error) => {
      if (cancelled) return
      setError(err.message)
      setSeats((current) => current ?? [])
    })
    return () => {
      cancelled = true
    }
  }, [load])

  async function run(work: () => Promise<void>, success?: string) {
    if (!token) return
    setBusy(true)
    setError(null)
    setMessage(null)
    try {
      await work()
      await load()
      if (success) setMessage(success)
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  async function submitInvite(event: React.FormEvent) {
    event.preventDefault()
    if (!token) return
    await run(async () => {
      await inviteFacilitySeat(token, {
        ...invite,
        jobTitle: invite.jobTitle || null,
        phoneOffice: invite.phoneOffice || null,
      })
      setInvite(BLANK_INVITE)
      setInviting(false)
    }, 'Invitation sent. They set their own password from the link.')
  }

  if (!seats) {
    return (
      <section className="card card-pad">
        <SkeletonLines count={3} />
      </section>
    )
  }

  const self = seats.find((seat) => seat.facilityUserId === selfId)
  const canManage = self?.role === 'Admin' && self.isActive
  const activeAdmins = seats.filter((seat) => seat.isActive && seat.role === 'Admin').length

  return (
    <section className="card">
      <div className="card-head">
        <h2>Team</h2>
        {canManage && !inviting ? (
          <button type="button" className="btn btn-outline btn-sm" onClick={() => setInviting(true)}>
            <Icon name="plus" size={14} /> Invite someone
          </button>
        ) : null}
      </div>

      <div className="card-body">
        {error ? <Notice tone="error">{error}</Notice> : null}
        {message ? <Notice tone="success">{message}</Notice> : null}

        {!canManage ? (
          <p className="small muted" style={{ marginBottom: 14 }}>
            Your seat is a {self ? roleLabel(self.role).toLowerCase() : 'non-admin'} one, so you can see who is here but
            not change it. An Admin on the list below can.
          </p>
        ) : null}

        {inviting ? (
          <form className="scheduling-form" onSubmit={submitInvite}>
            <div className="form-grid">
              <Field label="First name">
                <TextInput
                  value={invite.firstName}
                  onChange={(e) => setInvite({ ...invite, firstName: e.target.value })}
                  maxLength={100}
                  required
                />
              </Field>
              <Field label="Last name">
                <TextInput
                  value={invite.lastName}
                  onChange={(e) => setInvite({ ...invite, lastName: e.target.value })}
                  maxLength={100}
                  required
                />
              </Field>
              <Field label="Work email" hint="The invitation goes here. They choose their own password.">
                <TextInput
                  type="email"
                  value={invite.email}
                  onChange={(e) => setInvite({ ...invite, email: e.target.value })}
                  maxLength={250}
                  required
                />
              </Field>
              <Field
                label="Role"
                hint={FACILITY_ROLES.find((role) => role.value === invite.role)?.description}
              >
                <Select
                  value={invite.role}
                  onChange={(e) => setInvite({ ...invite, role: e.target.value as FacilityUserRole })}
                >
                  {FACILITY_ROLES.map((role) => (
                    <option key={role.value} value={role.value}>
                      {role.label}
                    </option>
                  ))}
                </Select>
              </Field>
              <Field label="Job title">
                <TextInput
                  value={invite.jobTitle ?? ''}
                  onChange={(e) => setInvite({ ...invite, jobTitle: e.target.value })}
                  maxLength={150}
                />
              </Field>
              <Field label="Office phone">
                <TextInput
                  value={invite.phoneOffice ?? ''}
                  onChange={(e) => setInvite({ ...invite, phoneOffice: e.target.value })}
                  maxLength={50}
                />
              </Field>
            </div>
            <div className="form-actions">
              <button type="submit" className="btn btn-primary" disabled={busy}>
                {busy ? 'Sending…' : 'Send the invitation'}
              </button>
              <button
                type="button"
                className="btn btn-ghost"
                onClick={() => {
                  setInviting(false)
                  setInvite(BLANK_INVITE)
                }}
                disabled={busy}
              >
                Cancel
              </button>
            </div>
          </form>
        ) : null}

        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Name</th>
                <th>Role</th>
                <th>State</th>
                {canManage ? <th /> : null}
              </tr>
            </thead>
            <tbody>
              {seats.map((seat) => {
                const isSelf = seat.facilityUserId === selfId
                // An Admin cannot demote or remove the last active Admin, and cannot
                // remove themselves. The API enforces both; this stops the button
                // existing rather than letting it produce a 403.
                const lastAdmin = seat.isActive && seat.role === 'Admin' && activeAdmins <= 1
                return (
                  <tr key={seat.facilityUserId}>
                    <td>
                      <span className="strong">
                        {seat.firstName} {seat.lastName}
                        {isSelf ? <span className="tiny faint"> · you</span> : null}
                      </span>
                      <div className="tiny faint">
                        {seat.email}
                        {seat.jobTitle ? ` · ${seat.jobTitle}` : ''}
                      </div>
                    </td>
                    <td>
                      {canManage && !lastAdmin ? (
                        <Select
                          value={seat.role}
                          aria-label={`Role for ${seat.firstName} ${seat.lastName}`}
                          disabled={busy}
                          onChange={(e) =>
                            void run(
                              async () => {
                                await updateFacilitySeatRole(
                                  token!,
                                  seat.facilityUserId,
                                  e.target.value as FacilityUserRole,
                                )
                              },
                              `${seat.firstName} is now a ${roleLabel(e.target.value as FacilityUserRole).toLowerCase()}.`,
                            )
                          }
                        >
                          {FACILITY_ROLES.map((role) => (
                            <option key={role.value} value={role.value}>
                              {role.label}
                            </option>
                          ))}
                        </Select>
                      ) : (
                        <SeatRoleBadge role={seat.role} />
                      )}
                      {lastAdmin ? (
                        <div className="tiny faint" style={{ marginTop: 4 }}>
                          The last admin — promote someone else first.
                        </div>
                      ) : null}
                    </td>
                    <td>
                      {seat.isActive ? (
                        seat.acceptedTimestamp ? (
                          <Chip tone="green">Active</Chip>
                        ) : (
                          <Chip tone="amber">Invited</Chip>
                        )
                      ) : (
                        <Chip>Deactivated</Chip>
                      )}
                      <div className="tiny faint" style={{ marginTop: 4 }}>
                        {seat.acceptedTimestamp
                          ? `Joined ${formatRelative(seat.acceptedTimestamp)}`
                          : seat.invitedTimestamp
                            ? `Invited ${formatRelative(seat.invitedTimestamp)}`
                            : 'Founding seat'}
                      </div>
                    </td>
                    {canManage ? (
                      <td>
                        <div className="row" style={{ justifyContent: 'flex-end' }}>
                          {seat.isActive && !isSelf && !lastAdmin ? (
                            <button
                              type="button"
                              className="btn btn-ghost btn-sm"
                              title="Remove this seat"
                              aria-label={`Remove ${seat.firstName} ${seat.lastName}`}
                              onClick={() => setRemoving(seat)}
                            >
                              <Icon name="trash" size={14} />
                            </button>
                          ) : null}
                        </div>
                      </td>
                    ) : null}
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      </div>

      <ConfirmDialog
        open={removing !== null}
        title="Remove this seat?"
        text={`${removing?.firstName ?? 'They'} loses access straight away. Everything they posted, noted or offered stays on the record with their name on it.`}
        confirmLabel="Remove"
        busy={busy}
        onConfirm={() =>
          void run(async () => {
            await deactivateFacilitySeat(token!, removing!.facilityUserId)
            setRemoving(null)
          }, 'Seat removed.')
        }
        onCancel={() => setRemoving(null)}
      />
    </section>
  )
}
