import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from '../../components/Icons'
import { OfferStatusBadge } from '../../components/StatusPills'
import { ConfirmDialog, EmptyState, Notice, SkeletonLines, TextArea } from '../../components/ui'
import { useToken } from '../../auth/auth'
import { acceptOffer, declineOffer, fetchClinicianOffers } from '../../lib/api'
import { formatDate, formatPay, formatRelative, parseApiDate } from '../../lib/format'
import type { ClinicianOffer } from '../../lib/types'

/**
 * Offers made to this clinician.
 *
 * Two things this page has to get right. An offer that expires is the only thing
 * on the platform with a deadline attached, so the expiry is stated in days
 * remaining rather than as a date the reader has to subtract today from. And
 * accepting one pulls every other live offer the clinician holds on the same
 * application, which the API does and the confirmation says out loud — finding
 * that out afterwards would be a genuinely bad surprise.
 *
 * A draft offer never appears here. The clinician's own read excludes drafts
 * entirely, so a facility can work on the numbers without anybody seeing a figure
 * that is not an offer yet.
 */

/** Whole days until the offer lapses, or null when nothing is due. Negative is already gone. */
function daysUntil(iso: string | null | undefined): number | null {
  const date = parseApiDate(iso)
  if (!date) return null
  return Math.ceil((date.getTime() - Date.now()) / 86_400_000)
}

function expiryLine(offer: ClinicianOffer): string | null {
  if (offer.status !== 'Extended') return null
  const days = daysUntil(offer.expiresOn)
  if (days === null) return 'No expiry date on this one.'
  if (days <= 0) return 'This expires today.'
  if (days === 1) return 'Expires tomorrow.'
  return `Expires in ${days} days — ${formatDate(offer.expiresOn, '')}.`
}

export function ClinicianOffersPage() {
  const token = useToken()
  const [offers, setOffers] = useState<ClinicianOffer[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [notes, setNotes] = useState<Record<string, string>>({})
  const [pending, setPending] = useState<{ offer: ClinicianOffer; action: 'accept' | 'decline' } | null>(null)

  const load = useCallback(async () => {
    if (!token) return
    const list = await fetchClinicianOffers(token)
    setOffers(list.items)
  }, [token])

  useEffect(() => {
    let cancelled = false
    load().catch((err: Error) => {
      if (cancelled) return
      setError(err.message)
      setOffers((current) => current ?? [])
    })
    return () => {
      cancelled = true
    }
  }, [load])

  async function respond() {
    if (!token || !pending) return
    const { offer, action } = pending
    const note = notes[offer.offerId]?.trim() || null
    setBusy(true)
    setError(null)
    setMessage(null)
    try {
      if (action === 'accept') await acceptOffer(token, offer.offerId, note)
      else await declineOffer(token, offer.offerId, note)
      setPending(null)
      await load()
      setMessage(action === 'accept' ? 'Offer accepted. Congratulations.' : 'Offer declined.')
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  if (!offers) {
    return (
      <div className="container dash">
        <div className="card card-pad">
          <SkeletonLines count={4} />
        </div>
      </div>
    )
  }

  const live = offers.filter((x) => x.awaitingResponse)
  const rest = offers.filter((x) => !x.awaitingResponse)

  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Offers</h1>
          <p>
            {live.length > 0
              ? `${live.length} ${live.length === 1 ? 'offer is' : 'offers are'} waiting on your answer.`
              : 'Nothing is waiting on your answer.'}
          </p>
        </div>
      </div>

      {error ? <Notice tone="error">{error}</Notice> : null}
      {message ? <Notice tone="success">{message}</Notice> : null}

      {offers.length === 0 ? (
        <div className="card">
          <EmptyState
            icon="checkCircle"
            title="No offers yet"
            action={
              <Link to="/clinician/applications" className="btn btn-primary">
                See your applications
              </Link>
            }
          >
            An offer shows up here the moment a facility extends one, with what it pays and when it starts.
          </EmptyState>
        </div>
      ) : (
        <div className="stack" style={{ gap: 16, marginTop: 16 }}>
          {[...live, ...rest].map((offer) => {
            const expiry = expiryLine(offer)
            const urgent = offer.awaitingResponse && (daysUntil(offer.expiresOn) ?? 99) <= 3
            return (
              <section key={offer.offerId} className="card">
                <div className="card-head">
                  <div>
                    <h2 style={{ fontSize: 16 }}>{offer.jobTitle}</h2>
                    <p className="tiny faint" style={{ marginTop: 2 }}>
                      {offer.facility} · job {offer.jobReferenceId}
                      {offer.extendedTimestamp ? ` · offered ${formatRelative(offer.extendedTimestamp)}` : ''}
                    </p>
                  </div>
                  <OfferStatusBadge status={offer.status} />
                </div>

                <div className="card-body">
                  <ul className="side-list">
                    <li>
                      <span className="k">Rate</span>
                      <span className="v num">{formatPay(offer.compValue, offer.compUnit)}</span>
                    </li>
                    <li>
                      <span className="k">Starts</span>
                      <span className="v">{formatDate(offer.startDate, 'Flexible')}</span>
                    </li>
                    <li>
                      <span className="k">Length</span>
                      <span className="v">
                        {offer.durationWeeks ? `${offer.durationWeeks} weeks` : 'Open-ended'}
                        {offer.hoursPerWeek ? ` · ${offer.hoursPerWeek} hrs/wk` : ''}
                      </span>
                    </li>
                  </ul>

                  {offer.terms ? (
                    <p style={{ whiteSpace: 'pre-wrap', fontSize: 14.5, marginTop: 14 }}>{offer.terms}</p>
                  ) : null}

                  {expiry ? (
                    <div style={{ marginTop: 14 }}>
                      <Notice tone={urgent ? 'warn' : 'info'}>{expiry}</Notice>
                    </div>
                  ) : null}

                  {offer.awaitingResponse ? (
                    <>
                      <div style={{ marginTop: 14 }}>
                        <span className="field-label">A note with your answer (optional)</span>
                        <TextArea
                          value={notes[offer.offerId] ?? ''}
                          onChange={(e) => setNotes({ ...notes, [offer.offerId]: e.target.value })}
                          rows={3}
                          maxLength={2000}
                          placeholder="Delighted — I can start a week earlier if that helps."
                        />
                      </div>
                      <div className="form-actions">
                        <button
                          type="button"
                          className="btn btn-go"
                          disabled={busy}
                          onClick={() => setPending({ offer, action: 'accept' })}
                        >
                          <Icon name="check" size={14} /> Accept
                        </button>
                        <button
                          type="button"
                          className="btn btn-ghost"
                          disabled={busy}
                          onClick={() => setPending({ offer, action: 'decline' })}
                        >
                          Decline
                        </button>
                      </div>
                    </>
                  ) : offer.clinicianResponseNote ? (
                    <p className="tiny faint" style={{ marginTop: 12 }}>
                      You said: “{offer.clinicianResponseNote}”
                    </p>
                  ) : null}
                </div>
              </section>
            )
          })}
        </div>
      )}

      <ConfirmDialog
        open={pending !== null}
        title={pending?.action === 'accept' ? 'Accept this offer?' : 'Decline this offer?'}
        text={
          pending?.action === 'accept'
            ? 'Accepting moves your application to Hired and withdraws every other live offer you hold on it. The facility is told straight away.'
            : 'The facility is told. Your application keeps the stage it had reached, so they can still come back to you.'
        }
        confirmLabel={pending?.action === 'accept' ? 'Accept' : 'Decline'}
        tone={pending?.action === 'accept' ? 'primary' : 'danger'}
        busy={busy}
        onConfirm={() => void respond()}
        onCancel={() => setPending(null)}
      />
    </div>
  )
}
