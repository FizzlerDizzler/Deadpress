import type { GlyphId, PressGrid } from '../src/contracts/types';
import { toPressGrid } from '../src/engine/pressResolver';

export function gridFromRows(rows: [GlyphId[], GlyphId[], GlyphId[]]): PressGrid {
  const cols: GlyphId[][] = [];
  for (let col = 0; col < 5; col += 1) {
    cols.push([rows[0][col], rows[1][col], rows[2][col]]);
  }
  return toPressGrid(cols);
}

export function countMatching(grid: PressGrid, glyphId: GlyphId): number {
  let n = 0;
  for (let col = 0; col < 5; col += 1) {
    for (let row = 0; row < 3; row += 1) {
      if (grid[col][row] === glyphId) n += 1;
    }
  }
  return n;
}
