import { useEffect, useRef } from 'react'
import type { InputHTMLAttributes, ReactNode, SelectHTMLAttributes, TextareaHTMLAttributes } from 'react'
import { Link } from 'react-router-dom'
import { Icon } from './Icons'
import type { IconName } from './Icons'

/* ------------------------------------------------------------------- fields */

export function Field({
  label,
  hint,
  error,
  className,
  disabled,
  children,
}: {
  label: string
  hint?: string
  error?: string | null
  className?: string
  /** Grays out the label along with whatever control is disabled inside. */
  disabled?: boolean
  children: ReactNode
}) {
  return (
    <label className={`field ${disabled ? 'field-disabled' : ''} ${className ?? ''}`}>
      <span className="field-label">{label}</span>
      {children}
      {hint && !error ? <span className="field-hint">{hint}</span> : null}
      {error ? <span className="field-error">{error}</span> : null}
    </label>
  )
}

export function TextInput(props: InputHTMLAttributes<HTMLInputElement>) {
  const { className, ...rest } = props
  return <input {...rest} className={`input ${className ?? ''}`} />
}

export function TextArea(props: TextareaHTMLAttributes<HTMLTextAreaElement>) {
  const { className, ...rest } = props
  return <textarea {...rest} className={`textarea ${className ?? ''}`} />
}

export function Select(props: SelectHTMLAttributes<HTMLSelectElement>) {
  const { className, ...rest } = props
  return (
    <span className="select-wrap">
      <select {...rest} className={`select ${className ?? ''}`} />
      <Icon name="chevronDown" size={15} className="select-chevron" />
    </span>
  )
}

export function Checkbox({
  label,
  checked,
  onChange,
}: {
  label: string
  checked: boolean
  onChange: (next: boolean) => void
}) {
  return (
    <label className="checkbox">
      <input type="checkbox" checked={checked} onChange={(e) => onChange(e.target.checked)} />
      <span>{label}</span>
    </label>
  )
}

/* -------------------------------------------------------------------- chips */

export type ChipTone = 'neutral' | 'blue' | 'green' | 'amber' | 'red' | 'plum'

export function Chip({
  children,
  tone = 'neutral',
  icon,
  onRemove,
  title,
}: {
  children: ReactNode
  tone?: ChipTone
  icon?: IconName
  onRemove?: () => void
  title?: string
}) {
  return (
    <span className={`chip chip-${tone}${onRemove ? ' chip-removable' : ''}`} title={title}>
      {icon ? <Icon name={icon} size={12} /> : null}
      {children}
      {onRemove ? (
        <button type="button" className="chip-x" onClick={onRemove} aria-label="Remove filter">
          <Icon name="x" size={11} />
        </button>
      ) : null}
    </span>
  )
}

export function StateBadge({ abbr, title }: { abbr: string; title?: string }) {
  return (
    <span className="state-badge" title={title ?? abbr}>
      {abbr}
    </span>
  )
}

/* ------------------------------------------------------------------ notices */

export function Notice({
  tone = 'info',
  children,
}: {
  tone?: 'info' | 'success' | 'error' | 'warn'
  children: ReactNode
}) {
  const icon: IconName = tone === 'success' ? 'checkCircle' : tone === 'error' || tone === 'warn' ? 'alert' : 'info'
  const cls = tone === 'info' ? 'notice' : `notice notice-${tone}`
  return (
    <div className={cls} role={tone === 'error' ? 'alert' : undefined}>
      <Icon name={icon} size={16} />
      <div>{children}</div>
    </div>
  )
}

export function EmptyState({
  icon = 'search',
  title,
  children,
  action,
}: {
  icon?: IconName
  title: string
  children?: ReactNode
  action?: ReactNode
}) {
  return (
    <div className="empty">
      <span className="empty-icon">
        <Icon name={icon} size={20} />
      </span>
      <h3>{title}</h3>
      {children ? <p>{children}</p> : null}
      {action ? <div style={{ marginTop: 16 }}>{action}</div> : null}
    </div>
  )
}

/* --------------------------------------------------------------- skeletons */

export function SkeletonLines({ count = 3, width = '100%' }: { count?: number; width?: string }) {
  return (
    <>
      {Array.from({ length: count }, (_, i) => (
        <div key={i} className="sk sk-line" style={{ width: i === count - 1 ? '68%' : width }} />
      ))}
    </>
  )
}

/** Placeholder rows shaped like the job list they replace, so nothing jumps on load. */
export function JobListSkeleton({ rows = 6 }: { rows?: number }) {
  return (
    <div className="job-list" aria-busy="true" aria-label="Loading jobs">
      {Array.from({ length: rows }, (_, i) => (
        <div key={i} className="job-row">
          <div>
            <div className="sk sk-title" />
            <div className="sk sk-line" style={{ width: '44%' }} />
            <div className="sk sk-line" style={{ width: '90%' }} />
          </div>
          <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', gap: 10 }}>
            <div className="sk" style={{ width: 92, height: 18 }} />
            <div className="sk" style={{ width: 120, height: 30 }} />
          </div>
        </div>
      ))}
    </div>
  )
}

/* ----------------------------------------------------------------- dialog */

/**
 * A generic modal shell for anything more than a confirm/cancel prompt — a
 * short form, a set of options. ConfirmDialog below covers the common
 * "are you sure" case; reach for this one when the content itself needs to
 * be arbitrary (e.g. the change-password form, which used to sit as
 * always-visible fields on the account page and is now tucked behind a
 * button so the page isn't asking for a password every time someone glances
 * at their profile).
 */
export function Modal({
  open,
  title,
  onClose,
  children,
}: {
  open: boolean
  title: string
  onClose: () => void
  children: ReactNode
}) {
  const closeRef = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    if (!open) return
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') onClose()
    }
    window.addEventListener('keydown', onKey)
    closeRef.current?.focus()
    return () => window.removeEventListener('keydown', onKey)
  }, [open, onClose])

  if (!open) return null

  return (
    <div className="overlay" onClick={onClose}>
      <div className="dialog" role="dialog" aria-modal="true" aria-label={title} onClick={(e) => e.stopPropagation()}>
        <div style={{ display: 'flex', alignItems: 'flex-start', justifyContent: 'space-between', gap: 12 }}>
          <h3>{title}</h3>
          <button
            ref={closeRef}
            type="button"
            className="btn-icon"
            onClick={onClose}
            aria-label="Close"
            style={{ marginTop: -4 }}
          >
            <Icon name="x" size={15} />
          </button>
        </div>
        {children}
      </div>
    </div>
  )
}

export function ConfirmDialog({
  open,
  title,
  text,
  confirmLabel = 'Confirm',
  busyLabel = 'Working…',
  tone = 'danger',
  busy = false,
  onConfirm,
  onCancel,
  children,
}: {
  open: boolean
  title: string
  text: string
  confirmLabel?: string
  /** What the confirm button says while `busy`. */
  busyLabel?: string
  tone?: 'danger' | 'primary'
  busy?: boolean
  onConfirm: () => void
  /** Keep this identity stable (`useCallback`): the dialog re-focuses Cancel whenever it changes. */
  onCancel: () => void
  /** Extra content under the text, such as an option the confirmation carries. */
  children?: ReactNode
}) {
  const cancelRef = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    if (!open) return
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') onCancel()
    }
    window.addEventListener('keydown', onKey)
    cancelRef.current?.focus()
    return () => window.removeEventListener('keydown', onKey)
  }, [open, onCancel])

  if (!open) return null

  return (
    <div className="overlay" onClick={onCancel}>
      <div className="dialog" role="dialog" aria-modal="true" onClick={(e) => e.stopPropagation()}>
        <h3>{title}</h3>
        <p>{text}</p>
        {children}
        <div className="dialog-actions">
          <button
            type="button"
            className={`btn btn-${tone}`}
            onClick={onConfirm}
            disabled={busy}
          >
            {busy ? busyLabel : confirmLabel}
          </button>
          <button ref={cancelRef} type="button" className="btn btn-ghost" onClick={onCancel} disabled={busy}>
            Cancel
          </button>
        </div>
      </div>
    </div>
  )
}

/* ------------------------------------------------------------------ meters */

export function Meter({ value, label }: { value: number; label?: string }) {
  const pct = Math.max(0, Math.min(100, value))
  return (
    <div>
      <div className={`meter${pct < 60 ? ' low' : ''}`} role="progressbar" aria-valuenow={pct} aria-valuemin={0} aria-valuemax={100}>
        <span style={{ width: `${pct}%` }} />
      </div>
      {label ? (
        <div className="tiny muted" style={{ marginTop: 5 }}>
          {label}
        </div>
      ) : null}
    </div>
  )
}

export function Stat({
  value,
  label,
  tone,
  to,
}: {
  value: ReactNode
  label: string
  tone?: 'accent' | 'good' | 'warn'
  /** When set, the whole card becomes a link to this route instead of a static tile. */
  to?: string
}) {
  const className = `stat${tone ? ` ${tone}` : ''}`
  const content = (
    <>
      <b>{value}</b>
      <span>{label}</span>
    </>
  )
  if (to) {
    return (
      <Link to={to} className={className}>
        {content}
      </Link>
    )
  }
  return <div className={className}>{content}</div>
}
