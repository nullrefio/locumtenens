import { Icon } from './Icons'
import { formatNumber } from '../lib/format'

/**
 * Page numbers with an ellipsis, plus the "1 - 25 of 1,482" line the live site
 * shows. The window is deliberately narrow: with 20,000 jobs a specialty page can
 * run to hundreds of pages, and rendering all of them is both useless and slow.
 */
function pageWindow(current: number, total: number): (number | 'gap')[] {
  if (total <= 7) return Array.from({ length: total }, (_, i) => i + 1)

  const pages = new Set<number>([1, total, current])
  for (let offset = 1; offset <= 1; offset++) {
    if (current - offset > 1) pages.add(current - offset)
    if (current + offset < total) pages.add(current + offset)
  }
  if (current <= 3) [2, 3, 4].forEach((p) => p < total && pages.add(p))
  if (current >= total - 2) [total - 3, total - 2, total - 1].forEach((p) => p > 1 && pages.add(p))

  const sorted = [...pages].sort((a, b) => a - b)
  const out: (number | 'gap')[] = []
  let previous = 0
  for (const page of sorted) {
    if (previous && page - previous > 1) out.push('gap')
    out.push(page)
    previous = page
  }
  return out
}

export function Pager({
  page,
  pageSize,
  totalItems,
  totalPages,
  onChange,
}: {
  page: number
  pageSize: number
  totalItems: number
  totalPages: number
  onChange: (page: number) => void
}) {
  if (totalPages <= 1) return null

  const first = (page - 1) * pageSize + 1
  const last = Math.min(page * pageSize, totalItems)

  return (
    <nav className="pager" aria-label="Pagination">
      <span className="small muted num">
        {formatNumber(first)} – {formatNumber(last)} of {formatNumber(totalItems)}
      </span>
      <div className="pager-pages">
        <button
          type="button"
          className="pager-btn"
          disabled={page <= 1}
          onClick={() => onChange(page - 1)}
          aria-label="Previous page"
        >
          <Icon name="chevronLeft" size={15} />
        </button>
        {pageWindow(page, totalPages).map((entry, index) =>
          entry === 'gap' ? (
            <span key={`gap-${index}`} className="pager-gap">
              …
            </span>
          ) : (
            <button
              key={entry}
              type="button"
              className={`pager-btn${entry === page ? ' current' : ''}`}
              aria-current={entry === page ? 'page' : undefined}
              onClick={() => onChange(entry)}
            >
              {entry}
            </button>
          ),
        )}
        <button
          type="button"
          className="pager-btn"
          disabled={page >= totalPages}
          onClick={() => onChange(page + 1)}
          aria-label="Next page"
        >
          <Icon name="chevronRight" size={15} />
        </button>
      </div>
    </nav>
  )
}
