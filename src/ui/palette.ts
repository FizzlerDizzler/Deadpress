import type { BunkerWall } from '../contracts';

/**
 * 1920s Noir Industrial Print-Bunker Palette.
 * Strictly NO casino neon, fruit colors, or wooden cabin tones.
 */
export const PALETTE = {
  // Core 5 brand swatches
  amber: '#E09F3E',
  newsprint: '#E8DEC8',
  brass: '#B08D57',
  charcoal: '#161618',
  censorRed: '#C1121F',

  // Derived iron / tarnished-brass surface tones
  ironDark: '#0E0E10',
  ironMid: '#1F1E22',
  ironPanel: '#282624',
  ironPlate: '#32302E',
  brassDark: '#5D492C',
  brassLight: '#C7A670',
  amberDim: '#8A5F21',
  newsprintDim: '#A89F8D',
  censorRedDark: '#6A0A11',
} as const;

export const HEX = {
  amber: 0xe09f3e,
  newsprint: 0xe8dec8,
  brass: 0xb08d57,
  charcoal: 0x161618,
  censorRed: 0xc1121f,

  ironDark: 0x0e0e10,
  ironMid: 0x1f1e22,
  ironPlate: 0x32302e,
  ironPanel: 0x282624,
  brassDark: 0x5d492c,
  brassLight: 0xc7a670,
  amberDim: 0x8a5f21,
  newsprintDim: 0xa89f8d,
  censorRedDark: 0x6a0a11,

  // Wall 1 chiaroscuro & weathered material tones
  trueBlack: 0x000000,
  voidBlack: 0x040405,
  lampHot: 0xf4bc5e,
  deskDark: 0x120e0b,
  deskMid: 0x1e1610,
  skinLight: 0xd4be9c,
  skinMid: 0xaa9272,
  skinShadow: 0x5c4a38,
  gauzeDirty: 0xc9bfa8,

  // 1920s Linotype operator cockpit & molten lead pot tones
  moltenCore: 0xffa63d,
  moltenOrange: 0xe86a17,
  moltenDeep: 0x8f2808,
  keyBlack: 0x111114,
  keyBlackHi: 0x262529,
  keyBlue: 0x22384c,
  keyBlueHi: 0x35536e,
  keyIvory: 0xd4c8ae,
  keyIvoryShadow: 0x9b8e75,
  leadHot: 0xf49b38,
  leadCool: 0x6c6a66,
} as const;

export interface WallMetadata {
  readonly wall: BunkerWall;
  readonly index: number;
  readonly code: string;
  readonly shortName: string;
  readonly title: string;
  readonly subtitle: string;
}

export const WALL_META: Readonly<Record<BunkerWall, WallMetadata>> = {
  press: {
    wall: 'press',
    index: 1,
    code: 'WALL 1',
    shortName: 'PRESS',
    title: 'LINOTYPE PRESS',
    subtitle: '5×3 Cylinder Matrix & Impression Lever',
  },
  crucible: {
    wall: 'crucible',
    index: 2,
    code: 'WALL 2',
    shortName: 'CRUCIBLE',
    title: 'LEAD CRUCIBLE',
    subtitle: 'Smelting Pot, Die Rack & Loose Plate',
  },
  pneumatic: {
    wall: 'pneumatic',
    index: 3,
    code: 'WALL 3',
    shortName: 'PNEUMATIC',
    title: 'PNEUMATIC WALL',
    subtitle: 'Dumbwaiter Shaft & Dispatch Board',
  },
  breaker: {
    wall: 'breaker',
    index: 4,
    code: 'WALL 4',
    shortName: 'BREAKER',
    title: 'BREAKER PANEL',
    subtitle: 'Fuse Conduit & Archive Cabinet',
  },
};

export const FONT_STACK = {
  mono: '"Courier New", Courier, monospace',
  serif: 'Georgia, "Times New Roman", serif',
  glyph:
    'Georgia, "Times New Roman", "Segoe UI Symbol", "Cambria Math", "Apple Symbols", "Noto Serif", "DejaVu Serif", serif',
} as const;
