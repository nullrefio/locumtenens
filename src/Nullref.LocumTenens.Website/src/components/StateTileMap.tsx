import { Link } from 'react-router-dom'
import { GRID_COLUMNS, layoutTiles } from '../lib/tileGrid'
import { NOT_PUBLISHED } from '../lib/market'
import type { Bin } from '../lib/market'

/**
 * A tile-grid map of the states for any one measure: one equal square per state, shaded by the bin its
 * value falls in, with the value printed on the tile.
 *
 * Generalised from the License Planner's tile map (`LicensingParts.tsx`, which still draws its own because
 * its tiles carry a path mark rather than a value). The rules are the same, and the chart rules in
 * `Charts.tsx` apply:
 * - colour comes from the `--map-seq-*` / `--map-div-*` tokens, declared for both themes in `index.css`;
 * - text is the card's own ink, never the data colour;
 * - every value is readable without hovering (it is on the tile), and colour is never the only signal;
 * - a state with no published value is a dashed, empty tile with a dash — never a shade, never a zero;
 * - a table of the same numbers sits under it (`StateValueTable`), reachable by keyboard and screen reader.
 */

const TILE = 50
const GAP = 4
const STEP = TILE + GAP

export interface TileCell {
  abbr: string
  name: string
  /** 1-based bin, or null when the value is not published. */
  bin: number | null
  /** What is printed on the tile ("83%", "110.7") or a dash. */
  text: string
  /** The full reading for the tooltip and the screen reader: "Idaho: 28%". */
  reading: string
  /** Where a click goes; none renders a plain tile. */
  href?: string
}

export function StateTileMap({
  cells,
  kind,
  label,
}: {
  cells: TileCell[]
  kind: 'seq' | 'div'
  /** Names the map for a screen reader. */
  label: string
}) {
  const { tiles, rows } = layoutTiles(cells.map((c) => c.abbr))
  const byAbbr = new Map(cells.map((c) => [c.abbr.toUpperCase(), c]))
  const width = GRID_COLUMNS * STEP - GAP
  const height = rows * STEP - GAP

  return (
    <svg
      className="mk-map"
      viewBox={`0 0 ${width} ${height}`}
      role="group"
      aria-label={label}
      preserveAspectRatio="xMidYMin meet"
    >
      {tiles.map((tile) => {
        const cell = byAbbr.get(tile.abbr)
        if (!cell) return null
        const x = tile.col * STEP
        const y = tile.row * STEP
        const cls = `mk-tile ${cell.bin == null ? 'mk-none' : `mk-${kind}-${cell.bin}`}`
        const body = (
          <>
            <title>{cell.reading}</title>
            <rect x={x} y={y} width={TILE} height={TILE} rx={6} />
            <text x={x + TILE / 2} y={y + 22} className="mk-tile-abbr" textAnchor="middle">
              {cell.abbr}
            </text>
            <text x={x + TILE / 2} y={y + 38} className="mk-tile-value" textAnchor="middle">
              {cell.text}
            </text>
          </>
        )
        return cell.href ? (
          <Link key={cell.abbr} to={cell.href} className={cls} aria-label={cell.reading}>
            {body}
          </Link>
        ) : (
          <g key={cell.abbr} className={cls} role="img" aria-label={cell.reading}>
            {body}
          </g>
        )
      })}
    </svg>
  )
}

/** The legend: each bin's swatch and range, then the "not published" tile. */
export function MapLegend({ bins, kind, hasMissing }: { bins: Bin[]; kind: 'seq' | 'div'; hasMissing: boolean }) {
  return (
    <ul className="mk-legend" aria-label="Map key">
      {bins.map((bin) => (
        <li key={bin.index}>
          <span className={`mk-swatch mk-swatch-${kind}-${bin.index}`} aria-hidden="true" />
          {bin.label}
        </li>
      ))}
      {hasMissing ? (
        <li>
          <span className="mk-swatch mk-swatch-none" aria-hidden="true" />
          {NOT_PUBLISHED} not published
        </li>
      ) : null}
    </ul>
  )
}

export interface ValueRow {
  key: string
  name: string
  text: string
  note?: string | null
}

/** The table twin of a map: every state's value in words, one row each. */
export function StateValueTable({
  rows,
  valueLabel,
  caption,
}: {
  rows: ValueRow[]
  valueLabel: string
  caption: string
}) {
  return (
    <details className="chart-table">
      <summary className="tiny faint">See the numbers</summary>
      <div className="table-wrap mk-table-scroll">
        <table className="table mk-table">
          <caption className="sr-only">{caption}</caption>
          <thead>
            <tr>
              <th scope="col">State</th>
              <th scope="col" className="num">
                {valueLabel}
              </th>
              <th scope="col">Note</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.key}>
                <th scope="row">{r.name}</th>
                <td className="num">{r.text}</td>
                <td className="tiny faint">{r.note ?? ''}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </details>
  )
}
