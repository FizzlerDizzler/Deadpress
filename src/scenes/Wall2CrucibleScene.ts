import { Container, Graphics } from 'pixi.js';
import type { DeadpressEngine, GameState } from '../contracts';
import { FONT_STACK, HEX } from '../ui/palette';
import {
  computeWallBounds,
  drawBrassPanel,
  drawBunkerBackdrop,
  makeBrassButton,
  makeText,
  type BunkerWallScene,
} from './wallUtils';

export class Wall2CrucibleScene implements BunkerWallScene {
  public readonly view = new Container();
  private readonly engine: DeadpressEngine;
  private moltenSurface: Graphics | null = null;
  private pulseClock = 0;
  private reducedFlashing = false;

  public constructor(engine: DeadpressEngine) {
    this.engine = engine;
  }

  public update(state: GameState, width: number, height: number): void {
    this.reducedFlashing = state.settings.reducedFlashing;
    this.view.removeChildren().forEach((child) => child.destroy({ children: true }));
    this.moltenSurface = null;

    drawBunkerBackdrop(this.view, width, height, HEX.amber, this.reducedFlashing);
    const b = computeWallBounds(width, height);

    this.view.addChild(
      makeText(
        'WALL 2 — LEAD CRUCIBLE & WORKBENCH',
        {
          fontFamily: FONT_STACK.serif,
          fontSize: 18,
          fontWeight: 'bold',
          letterSpacing: 3,
          fill: HEX.amber,
        },
        b.centerX,
        b.safeTop + 14,
      ),
    );

    const colGap = 24;
    const leftW = Math.round((b.safeWidth - colGap) * 0.43);
    const rightW = b.safeWidth - colGap - leftW;
    const topY = b.safeTop + 42;
    const panelH = Math.min(b.safeHeight - 54, 520);

    // 1. Cast-iron Lead Crucible smelting pot (left column)
    drawBrassPanel(this.view, b.safeLeft, topY, leftW, panelH, {
      fill: HEX.ironPanel,
      border: HEX.brass,
      borderWidth: 2.5,
    });
    this.view.addChild(
      makeText(
        'SMELTING POT · MOLTEN LEAD',
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        b.safeLeft + leftW / 2,
        topY + 26,
      ),
    );

    const potCx = b.safeLeft + leftW / 2;
    const potCy = topY + 196;
    const potR = Math.min(110, Math.round(leftW * 0.25));

    const pot = new Graphics();
    // Cast-iron flange & furnace collar
    pot.circle(potCx, potCy, potR + 18)
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brassDark, width: 4 });
    pot.circle(potCx, potCy, potR + 6).fill({ color: HEX.ironPlate });
    // Angled iron pouring ladle handle (clearly below header title)
    pot
      .poly([
        potCx + potR * 0.65,
        potCy - potR * 0.45,
        potCx + potR * 1.18,
        potCy - potR * 0.92,
        potCx + potR * 1.24,
        potCy - potR * 0.82,
        potCx + potR * 0.71,
        potCy - potR * 0.35,
      ])
      .fill({ color: HEX.brassDark })
      .stroke({ color: HEX.brass, width: 1 });
    this.view.addChild(pot);

    // Molten glowing amber/red surface with soft layered heat gradient
    const molten = new Graphics();
    molten.circle(potCx, potCy, potR - 4).fill({ color: HEX.censorRedDark, alpha: 0.95 });
    molten.circle(potCx, potCy, potR * 0.88).fill({ color: HEX.amberDim, alpha: 0.55 });
    molten.circle(potCx, potCy, potR * 0.72).fill({ color: HEX.amberDim, alpha: 0.78 });
    molten.circle(potCx, potCy, potR * 0.54).fill({ color: HEX.amber, alpha: 0.65 });
    molten.circle(potCx - 8, potCy - 6, potR * 0.32).fill({ color: HEX.amber, alpha: 0.8 });
    molten.ellipse(potCx - 16, potCy - 14, potR * 0.22, potR * 0.1).fill({
      color: HEX.newsprint,
      alpha: 0.35,
    });
    // Floating slag crust flecks
    molten.ellipse(potCx + 28, potCy + 24, 16, 7).fill({ color: HEX.ironDark, alpha: 0.55 });
    molten.ellipse(potCx - 34, potCy + 18, 12, 5).fill({ color: HEX.ironDark, alpha: 0.48 });
    this.view.addChild(molten);
    this.moltenSurface = molten;

    // Severed Digit Tray beneath crucible
    const trayX = b.safeLeft + 24;
    const trayY = topY + panelH - 164;
    const trayW = leftW - 48;
    const trayH = 138;
    drawBrassPanel(this.view, trayX, trayY, trayW, trayH, {
      fill: HEX.ironDark,
      border: HEX.brassDark,
      rivets: false,
    });
    this.view.addChild(
      makeText(
        `SEVERED DIGIT TRAY (${state.hands.severedDigits.filter((d) => !d.smelted).length})`,
        { fontSize: 10.5, fontWeight: 'bold', letterSpacing: 1, fill: HEX.brassLight },
        trayX + trayW / 2,
        trayY + 20,
      ),
    );

    const unsmelted = state.hands.severedDigits.filter((d) => !d.smelted);
    if (unsmelted.length === 0) {
      this.view.addChild(
        makeText(
          'NO SEVERED DIGITS RECOVERED',
          { fontSize: 10, fill: HEX.newsprintDim },
          trayX + trayW / 2,
          trayY + 72,
        ),
      );
      this.view.addChild(
        makeText(
          'Smelt severed fingers here to cast Brass Splints',
          { fontSize: 9.5, fill: HEX.brassLight },
          trayX + trayW / 2,
          trayY + 94,
        ),
      );
    } else {
      const target = unsmelted[0];
      this.view.addChild(
        makeText(
          `${target.hand.toUpperCase()} DIGIT #${target.fingerIndex + 1} READY`,
          { fontSize: 11, fontWeight: 'bold', fill: HEX.censorRed },
          trayX + trayW / 2,
          trayY + 52,
        ),
      );
      this.view.addChild(
        makeBrassButton(
          'SMELT → BRASS SPLINT',
          trayX + 24,
          trayY + 76,
          trayW - 48,
          34,
          {
            active: true,
            fontSize: 10.5,
            onClick: () => this.engine.smeltSeveredDigit(target.id, target.hand),
          },
        ),
      );
    }

    // 2. Workbench 6-Slot Type-Die Rack (right column upper)
    const rightX = b.safeLeft + leftW + colGap;
    const rackH = Math.round(panelH * 0.64);
    drawBrassPanel(this.view, rightX, topY, rightW, rackH, {
      fill: HEX.ironPanel,
      border: HEX.brass,
      borderWidth: 2,
    });
    const activeMax = state.hands.penalties.activeDieSlotsMax;
    this.view.addChild(
      makeText(
        `TYPE-DIE RACK · ${activeMax}/6 SLOTS OPEN`,
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        rightX + rightW / 2,
        topY + 26,
      ),
    );

    const gridCols = 3;
    const slotGap = 14;
    const slotW = (rightW - 48 - slotGap * (gridCols - 1)) / gridCols;
    const slotH = Math.max(92, (rackH - 92) / 2);

    for (let i = 0; i < 6; i += 1) {
      const col = i % gridCols;
      const row = Math.floor(i / gridCols);
      const sx = rightX + 24 + col * (slotW + slotGap);
      const sy = topY + 52 + row * (slotH + 14);
      const locked = i >= activeMax;
      const die = state.equippedDies[i];

      const sg = new Graphics();
      sg.roundRect(sx, sy, slotW, slotH, 3)
        .fill({
          color: locked ? HEX.ironDark : die ? HEX.ironMid : HEX.charcoal,
        })
        .stroke({
          color: locked ? HEX.censorRedDark : die ? HEX.amber : HEX.brassDark,
          width: die && !locked ? 2 : 1.5,
        });
      this.view.addChild(sg);

      this.view.addChild(
        makeText(
          `SLOT ${i + 1}`,
          { fontSize: 9.5, fill: locked ? HEX.censorRed : HEX.brassLight },
          sx + 10,
          sy + 14,
          0,
          0.5,
        ),
      );

      if (locked) {
        this.view.addChild(
          makeText(
            'CLAMPED',
            { fontSize: 11, fontWeight: 'bold', fill: HEX.censorRed },
            sx + slotW / 2,
            sy + slotH / 2,
          ),
        );
        this.view.addChild(
          makeText(
            'LOST LEFT FINGER',
            { fontSize: 8.5, fill: HEX.newsprintDim },
            sx + slotW / 2,
            sy + slotH / 2 + 18,
          ),
        );
      } else if (die) {
        this.view.addChild(
          makeText(
            die.name.toUpperCase(),
            { fontSize: 11, fontWeight: 'bold', fill: HEX.amber },
            sx + slotW / 2,
            sy + slotH * 0.44,
          ),
        );
        this.view.addChild(
          makeText(
            die.description,
            {
              fontSize: 9.5,
              fill: HEX.newsprint,
              wordWrap: true,
              wordWrapWidth: slotW - 18,
              align: 'center',
            },
            sx + slotW / 2,
            sy + slotH * 0.72,
          ),
        );
      } else {
        this.view.addChild(
          makeText(
            'EMPTY',
            { fontSize: 10.5, fill: HEX.newsprintDim },
            sx + slotW / 2,
            sy + slotH / 2,
          ),
        );
      }
    }

    // 3. Loose Brass Plate hiding cipher (right column lower)
    const plateY = topY + rackH + 18;
    const plateH = panelH - rackH - 18;
    const opened = state.bunkerPuzzle.brassPlateOpened;
    drawBrassPanel(this.view, rightX, plateY, rightW, plateH, {
      fill: HEX.ironDark,
      border: opened ? HEX.amber : HEX.brassDark,
      borderWidth: 2,
    });
    this.view.addChild(
      makeText(
        'LOOSE BRASS FLOOR PLATE',
        { fontSize: 11.5, fontWeight: 'bold', letterSpacing: 1.5, fill: HEX.brassLight },
        rightX + 24,
        plateY + 26,
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeText(
        opened
          ? (state.bunkerPuzzle.cipherClueText ?? 'SCRATCHED INSCRIPTION REVEALED.')
          : 'Rivet #3 looks loose. Pry the brass plate aside to inspect underneath.',
        {
          fontSize: 11,
          fill: opened ? HEX.amber : HEX.newsprintDim,
          wordWrap: true,
          wordWrapWidth: rightW - 210,
        },
        rightX + 24,
        plateY + plateH * 0.56,
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeBrassButton(
        opened ? 'CLOSE PLATE' : 'PRY PLATE',
        rightX + rightW - 156,
        plateY + plateH / 2 - 18,
        132,
        36,
        {
          active: opened,
          fontSize: 11,
          onClick: () => this.engine.inspectBrassPlate(),
        },
      ),
    );
  }

  public tick(deltaSec: number): void {
    this.pulseClock += deltaSec;
    if (!this.moltenSurface) return;
    if (this.reducedFlashing) {
      this.moltenSurface.alpha = 0.92;
      return;
    }
    this.moltenSurface.alpha = 0.84 + Math.sin(this.pulseClock * 2.4) * 0.14;
  }

  public destroy(): void {
    this.view.destroy({ children: true });
  }
}
