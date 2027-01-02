import { Container, Graphics, Text, type TextStyleOptions } from 'pixi.js';
import { FONT_STACK, HEX } from '../ui/palette';

export interface WallLayoutBounds {
  readonly width: number;
  readonly height: number;
  readonly safeLeft: number;
  readonly safeRight: number;
  readonly safeTop: number;
  readonly safeBottom: number;
  readonly safeWidth: number;
  readonly safeHeight: number;
  readonly centerX: number;
  readonly centerY: number;
}

/** Computes responsive safe bounds clearing top bar, bottom ticker, and edge arrows. */
export function computeWallBounds(width: number, height: number): WallLayoutBounds {
  const compact = width <= 1320 || height <= 760;
  const safeLeft = compact ? 72 : Math.max(88, Math.round(width * 0.07));
  const safeRight = width - safeLeft;
  const safeTop = compact ? 64 : 74;
  const safeBottom = height - (compact ? 46 : 58);
  const safeWidth = Math.max(320, safeRight - safeLeft);
  const safeHeight = Math.max(240, safeBottom - safeTop);
  return {
    width,
    height,
    safeLeft,
    safeRight,
    safeTop,
    safeBottom,
    safeWidth,
    safeHeight,
    centerX: safeLeft + safeWidth / 2,
    centerY: safeTop + safeHeight / 2,
  };
}

/** Draws the shared 1920s subterranean riveted iron bunker wall backdrop. */
export function drawBunkerBackdrop(
  target: Container,
  width: number,
  height: number,
  accentColor: number = HEX.amber,
  reducedFlashing = false,
): void {
  const g = new Graphics();

  // Base deep iron wall
  g.rect(0, 0, width, height).fill({ color: HEX.charcoal });

  // Vertical recessed iron wall panels
  const panelCount = 6;
  const panelW = width / panelCount;
  for (let i = 0; i < panelCount; i += 1) {
    const px = i * panelW;
    g.rect(px + 3, 0, panelW - 6, height).fill({
      color: i % 2 === 0 ? HEX.ironMid : HEX.charcoal,
      alpha: 0.72,
    });
    g.rect(px, 0, 3, height).fill({ color: HEX.ironDark, alpha: 0.9 });
  }

  // Lower industrial wainscot steel band
  const wainscotY = Math.round(height * 0.64);
  g.rect(0, wainscotY, width, height - wainscotY).fill({ color: HEX.ironDark, alpha: 0.55 });
  g.rect(0, wainscotY, width, 4).fill({ color: HEX.brassDark, alpha: 0.85 });
  g.rect(0, wainscotY + 4, width, 2).fill({ color: HEX.brass, alpha: 0.4 });

  // Overhead conduit pipe & ceiling beam
  g.rect(0, 52, width, 10).fill({ color: HEX.ironDark });
  g.rect(0, 62, width, 2).fill({ color: HEX.brassDark, alpha: 0.75 });

  // Warm overhead tungsten light cone (soft concentric ellipses)
  const coneAlpha = reducedFlashing ? 0.035 : 0.055;
  g.ellipse(width * 0.5, height * 0.14, width * 0.36, height * 0.24).fill({
    color: accentColor,
    alpha: coneAlpha,
  });
  g.ellipse(width * 0.5, height * 0.34, width * 0.28, height * 0.38).fill({
    color: accentColor,
    alpha: coneAlpha * 0.65,
  });

  // Brass wall rivets along panel seams
  const rivetYs = [78, wainscotY - 16, wainscotY + 18, height - 66];
  for (let i = 1; i < panelCount; i += 1) {
    const rx = i * panelW;
    for (const ry of rivetYs) {
      g.circle(rx - 10, ry, 2.5).fill({ color: HEX.brassDark });
      g.circle(rx + 10, ry, 2.5).fill({ color: HEX.brassDark });
      g.circle(rx - 10.5, ry - 0.5, 1).fill({ color: HEX.brassLight, alpha: 0.45 });
      g.circle(rx + 10.5, ry - 0.5, 1).fill({ color: HEX.brassLight, alpha: 0.45 });
    }
  }

  // Deep floor vignette bar
  g.rect(0, height - 56, width, 56).fill({ color: HEX.ironDark, alpha: 0.8 });

  target.addChild(g);
}

/** Draws a riveted brass/iron housing plaque with corner screws. */
export function drawBrassPanel(
  target: Container,
  x: number,
  y: number,
  w: number,
  h: number,
  options?: {
    fill?: number;
    border?: number;
    borderWidth?: number;
    fillAlpha?: number;
    rivets?: boolean;
  },
): Graphics {
  const g = new Graphics();
  const fill = options?.fill ?? HEX.ironPanel;
  const border = options?.border ?? HEX.brass;
  const borderWidth = options?.borderWidth ?? 2;
  const fillAlpha = options?.fillAlpha ?? 0.96;

  // Drop shadow
  g.roundRect(x + 4, y + 6, w, h, 4).fill({ color: HEX.ironDark, alpha: 0.65 });
  // Main plate
  g.roundRect(x, y, w, h, 4)
    .fill({ color: fill, alpha: fillAlpha })
    .stroke({ color: border, width: borderWidth });
  // Inner recessed hairline
  if (w > 18 && h > 18) {
    g.roundRect(x + 5, y + 5, w - 10, h - 10, 2).stroke({
      color: HEX.brassDark,
      width: 1,
      alpha: 0.7,
    });
  }
  // Corner rivets
  if (options?.rivets !== false && w > 28 && h > 28) {
    const pad = 11;
    const corners = [
      [x + pad, y + pad],
      [x + w - pad, y + pad],
      [x + pad, y + h - pad],
      [x + w - pad, y + h - pad],
    ];
    for (const [cx, cy] of corners) {
      g.circle(cx, cy, 2.5).fill({ color: HEX.brassDark });
      g.circle(cx - 0.6, cy - 0.6, 1).fill({ color: HEX.brassLight, alpha: 0.65 });
    }
  }
  target.addChild(g);
  return g;
}

/** Creates a styled PixiJS v8 Text label anchored predictably. */
export function makeText(
  text: string,
  style: Partial<TextStyleOptions>,
  x: number,
  y: number,
  anchorX = 0.5,
  anchorY = 0.5,
): Text {
  const t = new Text({
    text,
    style: {
      fontFamily: FONT_STACK.mono,
      fill: HEX.newsprint,
      ...style,
    },
  });
  t.anchor.set(anchorX, anchorY);
  t.position.set(x, y);
  return t;
}

/** Creates a clickable industrial brass/iron button inside a PixiJS scene. */
export function makeBrassButton(
  label: string,
  x: number,
  y: number,
  w: number,
  h: number,
  options: {
    active?: boolean;
    disabled?: boolean;
    danger?: boolean;
    fontSize?: number;
    onClick: () => void;
  },
): Container {
  const container = new Container();
  container.position.set(x, y);

  const bg = new Graphics();
  const drawBg = (hovered: boolean): void => {
    bg.clear();
    let fillColor: number = HEX.ironPlate;
    let strokeColor: number = HEX.brass;
    let alpha = 1;
    if (options.disabled) {
      fillColor = HEX.ironDark;
      strokeColor = HEX.brassDark;
      alpha = 0.6;
    } else if (options.danger) {
      fillColor = hovered ? HEX.censorRed : HEX.censorRedDark;
      strokeColor = HEX.newsprint;
    } else if (options.active) {
      fillColor = hovered ? HEX.amber : HEX.amberDim;
      strokeColor = HEX.amber;
    } else if (hovered) {
      fillColor = HEX.brassDark;
      strokeColor = HEX.amber;
    }
    bg.roundRect(0, 0, w, h, 3)
      .fill({ color: fillColor, alpha })
      .stroke({ color: strokeColor, width: options.active ? 2 : 1.5 });
  };
  drawBg(false);
  container.addChild(bg);

  const text = makeText(
    label,
    {
      fontSize: options.fontSize ?? 12,
      fontWeight: 'bold',
      letterSpacing: 1,
      fill: options.disabled
        ? HEX.newsprintDim
        : options.active && !options.danger
          ? HEX.ironDark
          : HEX.newsprint,
    },
    w / 2,
    h / 2,
  );
  container.addChild(text);

  if (!options.disabled) {
    container.eventMode = 'static';
    container.cursor = 'pointer';
    container.on('pointerover', () => drawBg(true));
    container.on('pointerout', () => drawBg(false));
    container.on('pointertap', () => options.onClick());
  }

  return container;
}

import type { AudioBus } from '../audio/audioBus';

/** Juice & post-process callbacks provided by `BunkerStage` to active scenes. */
export interface StageJuiceHooks {
  readonly audio: AudioBus;
  triggerCameraJolt(pixels: number): void;
  setCameraPitchOffset(offsetY: number): void;
  triggerRedFlash(intensity: number): void;
}

/** Shared interface implemented by each of the 4 bunker wall scenes. */
export interface BunkerWallScene {
  readonly view: Container;
  update(state: import('../contracts').GameState, width: number, height: number): void;
  tick(deltaSec: number): void;
  destroy(): void;
}
