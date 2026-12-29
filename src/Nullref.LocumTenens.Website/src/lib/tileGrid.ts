/**
 * A tile-grid map of the United States: one equal square per state, placed roughly where the
 * state sits. Chosen over a geographic map because every location is equally easy to see and to
 * hit (Rhode Island is as large as Texas), and because it needs no map library, no GeoJSON and no
 * basemap, so it stays tiny and works offline. Coordinates are [column, row], zero-based.
 */
const GRID: Record<string, [number, number]> = {
  AK: [0, 0],
  ME: [10, 0],
  WI: [5, 1],
  VT: [9, 1],
  NH: [10, 1],
  WA: [0, 2],
  ID: [1, 2],
  MT: [2, 2],
  ND: [3, 2],
  MN: [4, 2],
  IL: [5, 2],
  MI: [7, 2],
  NY: [8, 2],
  MA: [9, 2],
  OR: [0, 3],
  NV: [1, 3],
  WY: [2, 3],
  SD: [3, 3],
  IA: [4, 3],
  IN: [5, 3],
  OH: [6, 3],
  PA: [7, 3],
  NJ: [8, 3],
  CT: [9, 3],
  RI: [10, 3],
  CA: [0, 4],
  UT: [1, 4],
  CO: [2, 4],
  NE: [3, 4],
  MO: [4, 4],
  KY: [5, 4],
  WV: [6, 4],
  VA: [7, 4],
  MD: [8, 4],
  DE: [9, 4],
  AZ: [1, 5],
  NM: [2, 5],
  KS: [3, 5],
  AR: [4, 5],
  TN: [5, 5],
  NC: [6, 5],
  SC: [7, 5],
  DC: [8, 5],
  OK: [3, 6],
  LA: [4, 6],
  MS: [5, 6],
  AL: [6, 6],
  GA: [7, 6],
  HI: [0, 7],
  TX: [3, 7],
  FL: [8, 7],
}

export const GRID_COLUMNS = 11
export const GRID_MAIN_ROWS = 8

export interface Tile {
  abbr: string
  col: number
  row: number
}

/**
 * Places every abbreviation. Those on the map keep their grid cell; anything else (territories,
 * armed-forces designations) wraps into extra rows underneath, in the order given, so a location
 * the grid does not know about is still shown and never silently dropped.
 */
export function layoutTiles(abbrs: string[]): { tiles: Tile[]; rows: number } {
  const tiles: Tile[] = []
  const extras: string[] = []
  const seen = new Set<string>()
  for (const raw of abbrs) {
    const abbr = raw.toUpperCase()
    if (seen.has(abbr)) continue
    seen.add(abbr)
    const cell = GRID[abbr]
    if (cell) tiles.push({ abbr, col: cell[0], row: cell[1] })
    else extras.push(abbr)
  }
  extras.forEach((abbr, i) => {
    tiles.push({ abbr, col: i % GRID_COLUMNS, row: GRID_MAIN_ROWS + 1 + Math.floor(i / GRID_COLUMNS) })
  })
  const rows = extras.length === 0 ? GRID_MAIN_ROWS : GRID_MAIN_ROWS + 1 + Math.ceil(extras.length / GRID_COLUMNS)
  return { tiles, rows }
}
