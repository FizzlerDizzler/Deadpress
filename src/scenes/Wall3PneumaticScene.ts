import { Container, Graphics } from 'pixi.js';
import type {
  DeadpressEngine,
  DispatchNodeType,
  GameState,
  JamRunSnapshot,
  ShopItemKind,
} from '../contracts';
import { FONT_STACK, HEX } from '../ui/palette';
import {
  computeWallBounds,
  drawBrassPanel,
  drawBunkerBackdrop,
  makeBrassButton,
  makeText,
  type BunkerWallScene,
  type StageJuiceHooks,
} from './wallUtils';

const NODE_TYPE_TAG: Readonly<Record<DispatchNodeType, string>> = {
  standard_press: 'FOUNDRY',
  smelter_crucible: 'SMELTER',
  shady_slug: 'SLUG LEAD',
  editor_directive: 'DIRECTIVE',
  supply_cache: 'CACHE',
  overtime_gauntlet: 'OVERTIME',
  final_override: 'OVERRIDE',
};

interface OfferBadgeStyle {
  readonly label: string;
  readonly fill: number;
  readonly border: number;
  readonly textColor: number;
  readonly widthRatio: number;
}

function getOfferBadgeStyle(kind: ShopItemKind): OfferBadgeStyle {
  if (kind === 'cylinder_upgrade') {
    return {
      label: 'CYLINDER RELIC',
      fill: HEX.amberDim,
      border: HEX.amber,
      textColor: HEX.newsprint,
      widthRatio: 108,
    };
  }
  if (kind === 'extra_pulls') {
    return {
      label: 'INK RATION',
      fill: HEX.censorRedDark,
      border: HEX.amber,
      textColor: HEX.lampHot,
      widthRatio: 84,
    };
  }
  if (kind === 'bypass_fuse') {
    return {
      label: 'SPECIAL',
      fill: HEX.censorRedDark,
      border: HEX.censorRed,
      textColor: HEX.newsprint,
      widthRatio: 66,
    };
  }
  return {
    label: 'TYPE-DIE',
    fill: HEX.brassDark,
    border: HEX.brassLight,
    textColor: HEX.newsprint,
    widthRatio: 72,
  };
}

function formatClampReadoutLines(
  snap: JamRunSnapshot | undefined,
  compactWidth: boolean,
): { readonly primary: string; readonly secondary: string | null; readonly hot: boolean } {
  if (!snap) {
    return { primary: 'CLAMPS: STANDBY', secondary: null, hot: false };
  }
  const primaryParts: string[] = [];
  if (typeof snap.clampsOwned === 'number' && typeof snap.clampsMax === 'number') {
    primaryParts.push(`CLAMPS ${snap.clampsOwned}/${snap.clampsMax}`);
  }
  if (typeof snap.holdHeatPerClamp === 'number') {
    primaryParts.push(`HEAT/CLAMP +${Math.round(snap.holdHeatPerClamp * 100)}%`);
  }
  if (typeof snap.holdJamChance === 'number') {
    primaryParts.push(`HOLD JAM ${Math.round(snap.holdJamChance * 100)}%`);
  }
  const rawReadout =
    typeof snap.clampReadout === 'string' && snap.clampReadout.trim().length > 0
      ? snap.clampReadout.trim()
      : null;

  const hot = typeof snap.holdJamChance === 'number' && snap.holdJamChance >= 0.2;

  if (primaryParts.length === 0 && !rawReadout) {
    return { primary: 'CLAMPS: STANDBY', secondary: null, hot: false };
  }
  if (primaryParts.length === 0 && rawReadout) {
    return { primary: rawReadout, secondary: null, hot };
  }
  if (!rawReadout) {
    return { primary: primaryParts.join('  |  '), secondary: null, hot };
  }
  if (compactWidth) {
    return {
      primary: primaryParts.join('  |  '),
      secondary: rawReadout,
      hot,
    };
  }
  return {
    primary: `${primaryParts.join('  |  ')}  |  ${rawReadout}`,
    secondary: null,
    hot,
  };
}

export class Wall3PneumaticScene implements BunkerWallScene {
  public readonly view = new Container();
  private readonly engine: DeadpressEngine;
  private readonly juice: StageJuiceHooks;
  private capsuleMarker: Graphics | null = null;
  private capsulePath = { x: 0, topY: 0, bottomY: 0, active: false };
  private pulseClock = 0;
  private reducedFlashing = false;

  public constructor(engine: DeadpressEngine, juice: StageJuiceHooks) {
    this.engine = engine;
    this.juice = juice;
  }

  public update(state: GameState, width: number, height: number): void {
    this.reducedFlashing = state.settings.reducedFlashing;
    this.view.removeChildren().forEach((child) => child.destroy({ children: true }));
    this.capsuleMarker = null;
    this.capsulePath = { x: 0, topY: 0, bottomY: 0, active: false };

    const jamSnap = this.engine.getJamSnapshot?.();
    const isJam = Boolean(jamSnap?.jamRuleset ?? state.jamRuleset);
    const isStubDispatch =
      !state.dispatchBoard.visible ||
      state.dispatchBoard.nodes.length === 0 ||
      state.dispatchBoard.nodes.every((n) =>
        /sprint\s*3|stub/i.test(`${n.description} ${n.rewardSummary}`),
      );

    const b = computeWallBounds(width, height);
    const uiScale = Math.max(0.68, Math.min(1.08, Math.min(width / 1920, height / 1080)));
    const fs = (px1080: number): number => Math.max(10, Math.round(px1080 * uiScale));

    if (isJam && isStubDispatch) {
      this.renderCenteredJamShaft(state, jamSnap, width, height, b, uiScale, fs);
      return;
    }

    if (isJam) {
      this.drawJamChiaroscuroBackdrop(width, height, b.safeLeft, b.safeWidth);
    } else {
      drawBunkerBackdrop(this.view, width, height, HEX.brass, this.reducedFlashing);
    }

    this.view.addChild(
      makeText(
        isJam
          ? 'WALL 3 -- PNEUMATIC DISPATCH & DUMBWAITER'
          : 'WALL 3 -- PNEUMATIC WALL & DISPATCH BOARD',
        {
          fontFamily: FONT_STACK.serif,
          fontSize: fs(20),
          fontWeight: 'bold',
          letterSpacing: 2.5,
          fill: isJam ? HEX.lampHot : HEX.amber,
        },
        b.centerX,
        b.safeTop + 13,
      ),
    );

    const topY = b.safeTop + 36;
    const panelH = Math.min(Math.max(460, b.safeHeight - 40), 620);
    const gap = width <= 1320 ? 18 : 24;
    const leftW = Math.round((b.safeWidth - gap) * 0.45);
    const rightW = b.safeWidth - gap - leftW;

    if (!isJam) {
      const pipes = new Graphics();
      const pipeXs = [
        b.safeLeft + leftW * 0.25,
        b.safeLeft + leftW * 0.75,
        b.safeLeft + leftW + gap + rightW * 0.2,
        b.safeLeft + leftW + gap + rightW * 0.5,
        b.safeLeft + leftW + gap + rightW * 0.8,
      ];
      for (const px of pipeXs) {
        pipes.rect(px - 10, 62, 20, height - 118).fill({ color: HEX.brassDark, alpha: 0.42 });
        pipes.rect(px - 4, 62, 5, height - 118).fill({ color: HEX.brassLight, alpha: 0.14 });
      }
      this.view.addChild(pipes);
    }

    // -----------------------------------------------------------------------
    // 1. Edition Quota Pneumatic Capsule Chute (Left Upper)
    // -----------------------------------------------------------------------
    const chuteH = Math.max(126, Math.round(panelH * 0.25));
    drawBrassPanel(this.view, b.safeLeft, topY, leftW, chuteH, {
      fill: HEX.ironDark,
      border: HEX.brass,
      borderWidth: 2,
    });
    this.view.addChild(
      makeText(
        state.quota.editionTitle,
        { fontSize: fs(15), fontWeight: 'bold', letterSpacing: 1.4, fill: HEX.amber },
        b.safeLeft + leftW / 2,
        topY + Math.round(chuteH * 0.17),
      ),
    );
    this.view.addChild(
      makeText(
        `FINAL QUOTA: ${state.quota.finalQuota} IMPRESSIONS`,
        { fontSize: fs(13), fontWeight: 'bold', fill: HEX.newsprint },
        b.safeLeft + leftW / 2,
        topY + Math.round(chuteH * 0.34),
      ),
    );

    const checkCount = state.quota.proofChecks.length;
    const ckGap = 10;
    const ckW = (leftW - 36 - ckGap * Math.max(0, checkCount - 1)) / Math.max(1, checkCount);
    const ckY = topY + Math.round(chuteH * 0.46);
    const ckH = chuteH - Math.round(chuteH * 0.46) - 12;
    state.quota.proofChecks.forEach((pc, idx) => {
      const cx = b.safeLeft + 18 + idx * (ckW + ckGap);
      const statusText = pc.passed ? 'PASSED' : pc.failed ? 'MISSED' : 'PENDING';
      const border = pc.passed ? HEX.amber : pc.failed ? HEX.censorRed : HEX.brassDark;

      const cg = new Graphics();
      cg.roundRect(cx, ckY, ckW, ckH, 3)
        .fill({ color: pc.failed ? HEX.censorRedDark : HEX.ironMid })
        .stroke({ color: border, width: 1.5 });
      this.view.addChild(cg);

      this.view.addChild(
        makeText(
          `CYCLE ${pc.cycleNumber} | ${Math.round(pc.ratio * 100)}%`,
          { fontSize: fs(11), fontWeight: 'bold', fill: HEX.brassLight },
          cx + ckW / 2,
          ckY + Math.round(ckH * 0.24),
        ),
      );
      this.view.addChild(
        makeText(
          `${pc.targetImpressions} IMP`,
          { fontSize: fs(13), fontWeight: 'bold', fill: HEX.newsprint },
          cx + ckW / 2,
          ckY + Math.round(ckH * 0.54),
        ),
      );
      this.view.addChild(
        makeText(
          statusText,
          {
            fontSize: fs(10),
            fontWeight: 'bold',
            fill: pc.passed ? HEX.amber : pc.failed ? HEX.censorRed : HEX.newsprintDim,
          },
          cx + ckW / 2,
          ckY + Math.round(ckH * 0.82),
        ),
      );
    });

    // -----------------------------------------------------------------------
    // 2. Pneumatic Dumbwaiter Service Shaft (Left Lower)
    // -----------------------------------------------------------------------
    const shopLockedByHand = state.hands.penalties.dumbwaiterPurchaseDisabled;
    const shopClosed = !state.dumbwaiter.canPurchase;
    const shopDisabled = shopLockedByHand || shopClosed;

    const shopY = topY + chuteH + 14;
    const shopH = panelH - chuteH - 14;
    drawBrassPanel(this.view, b.safeLeft, shopY, leftW, shopH, {
      fill: HEX.ironPanel,
      border: shopLockedByHand ? HEX.censorRedDark : shopClosed ? HEX.brassDark : HEX.brass,
      borderWidth: 2,
    });

    const rails = new Graphics();
    rails.rect(b.safeLeft + 10, shopY + 80, 4, Math.max(40, shopH - 96)).fill({ color: HEX.brassDark });
    rails.rect(b.safeLeft + leftW - 14, shopY + 80, 4, Math.max(40, shopH - 96)).fill({ color: HEX.brassDark });
    this.view.addChild(rails);

    const fumble = state.hands.penalties.restockStampFumble;
    const restockLabel =
      fumble > 0
        ? `RESTOCK (${state.dumbwaiter.restockInkCost} INK | -${fumble} STAMPS)`
        : `RESTOCK (${state.dumbwaiter.restockInkCost} INK)`;
    const restockW =
      fumble > 0
        ? Math.min(248, Math.max(204, Math.round(leftW * 0.46)))
        : Math.min(220, Math.max(158, Math.round(leftW * 0.36)));
    const restockX = b.safeLeft + leftW - restockW - 18;
    const headerMaxW = restockX - (b.safeLeft + 20) - 10;
    const totalInk = state.cycle.bankedImpressions + state.cycle.unbankedImpressions;

    this.view.addChild(
      makeText(
        `STAMPS ${state.economy.brassStamps}  |  INK ${totalInk}  |  x${state.economy.editionMult.toFixed(2)}`,
        {
          fontSize: fs(13),
          fontWeight: 'bold',
          letterSpacing: 0.7,
          fill: HEX.lampHot,
          wordWrap: true,
          wordWrapWidth: Math.max(120, headerMaxW),
        },
        b.safeLeft + 20,
        shopY + 25,
        0,
        0.5,
      ),
    );
    const canAffordRestock = state.economy.impressions >= state.dumbwaiter.restockInkCost;
    this.view.addChild(
      makeBrassButton(restockLabel, restockX, shopY + 11, restockW, 28, {
        disabled: shopDisabled || !canAffordRestock,
        danger: fumble > 0,
        fontSize: fs(10),
        onClick: () => {
          this.juice.triggerCameraJolt(2.5);
          this.engine.restockDumbwaiter();
        },
      }),
    );

    // Clamp jam-heat telemetry sub-strip (clears RESTOCK button completely)
    const compactStrip = leftW < 620;
    const clampInfo = formatClampReadoutLines(jamSnap, compactStrip);
    const stripH = clampInfo.secondary ? 34 : 24;
    const stripY = shopY + 44;
    const stripX = b.safeLeft + 20;
    const stripW = leftW - 40;
    const stripG = new Graphics();
    stripG
      .roundRect(stripX, stripY, stripW, stripH, 2)
      .fill({ color: HEX.ironDark })
      .stroke({ color: clampInfo.hot ? HEX.censorRed : HEX.brassDark, width: 1.2 });
    this.view.addChild(stripG);

    if (clampInfo.secondary) {
      this.view.addChild(
        makeText(
          clampInfo.primary,
          {
            fontSize: 9.5,
            fontWeight: 'bold',
            letterSpacing: 0.5,
            fill: clampInfo.hot ? HEX.censorRed : HEX.brassLight,
          },
          stripX + stripW / 2,
          stripY + 10,
        ),
      );
      this.view.addChild(
        makeText(
          clampInfo.secondary,
          {
            fontSize: 9,
            fill: clampInfo.hot ? HEX.newsprint : HEX.newsprintDim,
          },
          stripX + stripW / 2,
          stripY + 24,
        ),
      );
    } else {
      this.view.addChild(
        makeText(
          clampInfo.primary,
          {
            fontSize: fs(11),
            fontWeight: 'bold',
            letterSpacing: 0.6,
            fill: clampInfo.hot ? HEX.censorRed : HEX.brassLight,
          },
          stripX + stripW / 2,
          stripY + stripH / 2,
        ),
      );
    }

    const hasBottomBanner = shopLockedByHand || shopClosed;
    const offerAreaTop = stripY + stripH + 8;
    const bottomReserve = hasBottomBanner ? 44 : 12;
    const offerAreaH = Math.max(150, shopY + shopH - offerAreaTop - bottomReserve);
    this.renderOffersList(
      state,
      b.safeLeft + 20,
      offerAreaTop,
      leftW - 40,
      offerAreaH,
      shopDisabled,
      shopClosed,
      false,
      uiScale,
    );

    if (shopLockedByHand || shopClosed) {
      const bar = new Graphics();
      bar
        .roundRect(b.safeLeft + 20, shopY + shopH - 38, leftW - 40, 28, 3)
        .fill({ color: shopLockedByHand ? HEX.censorRedDark : HEX.ironDark, alpha: 0.95 })
        .stroke({ color: shopLockedByHand ? HEX.censorRed : HEX.brass, width: 1.6 });
      this.view.addChild(bar);
      this.view.addChild(
        makeText(
          shopLockedByHand
            ? 'SHOP LOCKED -- LEFT HAND CANNOT OPERATE CRANK'
            : 'SHAFT SEALED -- CLEAR A PROOF CHECK TO OPEN DUMBWAITER',
          { fontSize: fs(10.5), fontWeight: 'bold', letterSpacing: 0.5, fill: shopLockedByHand ? HEX.newsprint : HEX.amber },
          b.safeLeft + leftW / 2,
          shopY + shopH - 24,
        ),
      );
    }

    // -----------------------------------------------------------------------
    // 3. Branching 3-Lane Brass Pneumatic Tube Route Graph (Right Panel)
    // -----------------------------------------------------------------------
    const boardX = b.safeLeft + leftW + gap;
    drawBrassPanel(this.view, boardX, topY, rightW, panelH, {
      fill: HEX.ironPanel,
      border: HEX.brass,
      borderWidth: 2.5,
    });

    if (isStubDispatch) {
      this.renderShutteredDispatchPanel(boardX, topY, rightW, panelH);
      return;
    }

    this.view.addChild(
      makeText(
        'PNEUMATIC DISPATCH BOARD -- 3-LANE ROUTE GRAPH',
        { fontSize: fs(14), fontWeight: 'bold', letterSpacing: 1.6, fill: HEX.brassLight },
        boardX + rightW / 2,
        topY + 23,
      ),
    );
    this.view.addChild(
      makeText(
        'Select next Edition tube conduit | Branching paths route from Chief Editor intake',
        { fontSize: fs(11), fill: HEX.newsprintDim },
        boardX + rightW / 2,
        topY + 42,
      ),
    );

    const graphTop = topY + 68;
    const graphBottom = topY + panelH - 34;
    const nodes = state.dispatchBoard.nodes;
    const laneCount = 3;
    const lanePad = width <= 1320 ? 18 : 26;
    const laneW = (rightW - lanePad * 2) / laneCount;
    const laneCenters = [0, 1, 2].map((l) => boardX + lanePad + l * laneW + laneW / 2);

    const manifold = new Graphics();
    manifold
      .roundRect(boardX + 28, graphTop - 12, rightW - 56, 16, 4)
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brass, width: 2 });
    manifold
      .roundRect(boardX + 28, graphBottom - 4, rightW - 56, 16, 4)
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brass, width: 2 });

    laneCenters.forEach((lx, laneIdx) => {
      const nodeForLane = nodes.find((n) => n.lane === laneIdx);
      const isSelected = Boolean(
        nodeForLane && state.dispatchBoard.selectedNodeId === nodeForLane.id,
      );
      manifold
        .rect(lx - 8, graphTop + 4, 16, graphBottom - graphTop - 8)
        .fill({ color: isSelected ? HEX.amberDim : HEX.ironDark })
        .stroke({ color: isSelected ? HEX.amber : HEX.brassDark, width: isSelected ? 2 : 1.5 });
      if (isSelected) {
        this.capsulePath = {
          x: lx,
          topY: graphTop + 14,
          bottomY: graphBottom - 14,
          active: true,
        };
      }
      if (laneIdx < 2) {
        const nextLx = laneCenters[laneIdx + 1];
        const midY = graphTop + 42;
        manifold
          .moveTo(lx + 8, midY)
          .lineTo(nextLx - 8, midY)
          .stroke({ color: HEX.brassDark, width: 4 });
        const lowY = graphBottom - 42;
        manifold
          .moveTo(lx + 8, lowY)
          .lineTo(nextLx - 8, lowY)
          .stroke({ color: HEX.brassDark, width: 4 });
      }
    });
    this.view.addChild(manifold);

    this.view.addChild(
      makeText(
        'CHIEF EDITOR INTAKE',
        { fontSize: fs(10), fontWeight: 'bold', letterSpacing: 1.4, fill: HEX.amber },
        boardX + rightW / 2,
        graphTop - 4,
      ),
    );
    this.view.addChild(
      makeText(
        `EDITION ${state.editionNumber + 1} COLLECTOR`,
        { fontSize: fs(10), fontWeight: 'bold', letterSpacing: 1.4, fill: HEX.brassLight },
        boardX + rightW / 2,
        graphBottom + 4,
      ),
    );

    const capsule = new Graphics();
    capsule
      .roundRect(-10, -16, 20, 32, 8)
      .fill({ color: HEX.amber })
      .stroke({ color: HEX.newsprint, width: 1.5 });
    capsule.visible = this.capsulePath.active;
    if (this.capsulePath.active) {
      capsule.position.set(
        this.capsulePath.x,
        (this.capsulePath.topY + this.capsulePath.bottomY) * 0.5,
      );
    }
    this.capsuleMarker = capsule;
    this.view.addChild(capsule);

    const cardH = Math.min(410, Math.max(300, graphBottom - graphTop - 52));
    const cardY = Math.round((graphTop + graphBottom - cardH) / 2);

    nodes.forEach((node) => {
      const lx = laneCenters[node.lane] ?? laneCenters[0];
      const cw = Math.max(150, laneW - 14);
      const cx = lx - cw / 2;
      const compactCard = cw < 205;
      const selected = state.dispatchBoard.selectedNodeId === node.id;

      const card = new Graphics();
      card
        .roundRect(cx, cardY, cw, cardH, 4)
        .fill({ color: selected ? HEX.ironMid : HEX.ironDark, alpha: 0.96 })
        .stroke({ color: selected ? HEX.amber : HEX.brass, width: selected ? 2.5 : 1.5 });
      card.roundRect(cx + cw / 2 - 22, cardY - 6, 44, 10, 2).fill({
        color: selected ? HEX.amber : HEX.brassDark,
      });
      card.roundRect(cx + cw / 2 - 22, cardY + cardH - 4, 44, 10, 2).fill({
        color: selected ? HEX.amber : HEX.brassDark,
      });
      // Hairline brass dividers inside card separating description and reward/risk
      card.rect(cx + 12, cardY + 98, cw - 24, 1).fill({ color: HEX.brassDark, alpha: 0.7 });
      card.rect(cx + 12, cardY + cardH - 158, cw - 24, 1).fill({ color: HEX.brassDark, alpha: 0.7 });
      this.view.addChild(card);

      const tagBg = new Graphics();
      tagBg
        .roundRect(cx + 10, cardY + 14, cw - 20, 22, 2)
        .fill({ color: node.type === 'shady_slug' ? HEX.censorRedDark : HEX.brassDark });
      this.view.addChild(tagBg);
      this.view.addChild(
        makeText(
          `LANE ${node.lane + 1} | ${NODE_TYPE_TAG[node.type]}`,
          { fontSize: compactCard ? 9 : 10, fontWeight: 'bold', letterSpacing: 0.8, fill: HEX.newsprint },
          cx + cw / 2,
          cardY + 25,
        ),
      );

      this.view.addChild(
        makeText(
          node.title,
          {
            fontFamily: FONT_STACK.serif,
            fontSize: compactCard ? 12.5 : 14.5,
            fontWeight: 'bold',
            fill: selected ? HEX.amber : HEX.newsprint,
            wordWrap: true,
            wordWrapWidth: cw - 18,
            align: 'center',
          },
          cx + cw / 2,
          cardY + 67,
        ),
      );

      const descCenterY = Math.round((cardY + 106 + (cardY + cardH - 166)) * 0.5);
      this.view.addChild(
        makeText(
          node.description,
          {
            fontSize: compactCard ? 9.5 : 11,
            fill: HEX.newsprintDim,
            wordWrap: true,
            wordWrapWidth: cw - 20,
            align: 'center',
          },
          cx + cw / 2,
          descCenterY,
        ),
      );

      this.view.addChild(
        makeText(
          `REWARD\n${node.rewardSummary}`,
          {
            fontSize: compactCard ? 9.5 : 10.5,
            fontWeight: 'bold',
            fill: HEX.amber,
            align: 'center',
            wordWrap: true,
            wordWrapWidth: cw - 18,
          },
          cx + cw / 2,
          cardY + cardH - (node.riskSummary ? 126 : 94),
        ),
      );

      if (node.riskSummary) {
        this.view.addChild(
          makeText(
            `RISK\n${node.riskSummary}`,
            {
              fontSize: compactCard ? 9 : 10,
              fontWeight: 'bold',
              fill: HEX.censorRed,
              align: 'center',
              wordWrap: true,
              wordWrapWidth: cw - 18,
            },
            cx + cw / 2,
            cardY + cardH - 76,
          ),
        );
      }

      this.view.addChild(
        makeBrassButton(
          selected ? 'ROUTE LOCKED' : 'SELECT ROUTE',
          cx + 12,
          cardY + cardH - 46,
          cw - 24,
          34,
          {
            active: selected,
            disabled: !node.available,
            fontSize: compactCard ? 9.5 : 10.5,
            onClick: () => {
              this.juice.triggerCameraJolt(3.5);
              this.engine.selectDispatchNode(node.id);
            },
          },
        ),
      );
    });
  }

  private drawJamChiaroscuroBackdrop(
    width: number,
    height: number,
    frameX: number,
    frameW: number,
  ): void {
    const bg = new Graphics();
    bg.rect(0, 0, width, height).fill({ color: HEX.trueBlack });

    const topY = Math.round(Math.max(48, Math.min(64, height * 0.068)));
    for (const frac of [0.16, 0.36, 0.64, 0.84]) {
      const px = frameX + frameW * frac;
      for (let s = 0; s < 6; s += 1) {
        const yBot = topY + 6 - s * (topY / 6);
        const segH = topY / 6 + 2;
        const alpha = Math.max(0, 0.42 - s * 0.084);
        if (alpha > 0.01) {
          bg.rect(px - 14, yBot - segH, 28, segH).fill({ color: HEX.brassDark, alpha });
          bg.rect(px - 4, yBot - segH, 7, segH).fill({ color: HEX.amber, alpha: alpha * 0.32 });
        }
      }
      bg.rect(px - 12, topY, 24, height - topY).fill({ color: HEX.brassDark, alpha: 0.24 });
    }
    bg.ellipse(width * 0.5, height * 0.44, frameW * 0.56, height * 0.48).fill({
      color: HEX.moltenOrange,
      alpha: 0.055,
    });
    this.view.addChild(bg);
  }

  private renderCenteredJamShaft(
    state: GameState,
    jamSnap: JamRunSnapshot | undefined,
    width: number,
    height: number,
    b: ReturnType<typeof computeWallBounds>,
    uiScale: number,
    fs: (px1080: number) => number,
  ): void {
    const shopW = Math.min(980, Math.round(b.safeWidth * 0.78));
    const shopX = Math.round(width * 0.5 - shopW * 0.5);
    const topY = Math.round(Math.max(48, Math.min(64, height * 0.068)));

    this.drawJamChiaroscuroBackdrop(width, height, shopX, shopW);

    this.view.addChild(
      makeText(
        'DUMBWAITER SERVICE SHAFT',
        {
          fontFamily: FONT_STACK.serif,
          fontSize: fs(26),
          fontWeight: 'bold',
          letterSpacing: 3,
          fill: HEX.lampHot,
        },
        width * 0.5,
        topY + 12,
      ),
    );

    const chuteY = topY + Math.round(36 * uiScale);
    const chuteH = Math.round(Math.max(114, 158 * uiScale));
    drawBrassPanel(this.view, shopX, chuteY, shopW, chuteH, {
      fill: HEX.ironDark,
      border: HEX.brass,
      borderWidth: 2,
    });
    this.view.addChild(
      makeText(
        `${state.quota.editionTitle}  |  FINAL QUOTA: ${state.quota.finalQuota} IMP`,
        { fontSize: fs(21), fontWeight: 'bold', letterSpacing: 1.4, fill: HEX.lampHot },
        width * 0.5,
        chuteY + Math.round(25 * uiScale),
      ),
    );

    const ckCount = state.quota.proofChecks.length;
    const ckGap = 14;
    const ckW = (shopW - 48 - ckGap * Math.max(0, ckCount - 1)) / Math.max(1, ckCount);
    state.quota.proofChecks.forEach((pc, idx) => {
      const cx = shopX + 24 + idx * (ckW + ckGap);
      const cy = chuteY + Math.round(48 * uiScale);
      const ch = chuteH - Math.round(62 * uiScale);
      const statusText = pc.passed ? 'PASSED' : pc.failed ? 'MISSED' : 'PENDING';
      const border = pc.passed ? HEX.amber : pc.failed ? HEX.censorRed : HEX.brassDark;
      const cg = new Graphics();
      cg.roundRect(cx, cy, ckW, ch, 3)
        .fill({ color: pc.failed ? HEX.censorRedDark : HEX.ironMid })
        .stroke({ color: border, width: 1.6 });
      this.view.addChild(cg);
      this.view.addChild(
        makeText(
          `CYCLE ${pc.cycleNumber} | ${Math.round(pc.ratio * 100)}%`,
          { fontSize: fs(14), fontWeight: 'bold', fill: HEX.brassLight },
          cx + ckW / 2,
          cy + Math.round(ch * 0.24),
        ),
      );
      this.view.addChild(
        makeText(
          `${pc.targetImpressions} IMP`,
          { fontSize: fs(20), fontWeight: 'bold', fill: HEX.newsprint },
          cx + ckW / 2,
          cy + Math.round(ch * 0.54),
        ),
      );
      this.view.addChild(
        makeText(
          statusText,
          {
            fontSize: fs(13),
            fontWeight: 'bold',
            fill: pc.passed ? HEX.amber : pc.failed ? HEX.censorRed : HEX.newsprintDim,
          },
          cx + ckW / 2,
          cy + Math.round(ch * 0.82),
        ),
      );
    });

    const shopLockedByHand = state.hands.penalties.dumbwaiterPurchaseDisabled;
    const shopClosed = !state.dumbwaiter.canPurchase;
    const shopDisabled = shopLockedByHand || shopClosed;

    const shaftY = chuteY + chuteH + 16;
    const shaftH = Math.min(Math.max(300, height - shaftY - 94), 536);
    drawBrassPanel(this.view, shopX, shaftY, shopW, shaftH, {
      fill: HEX.ironPanel,
      border: shopLockedByHand ? HEX.censorRedDark : shopClosed ? HEX.brassDark : HEX.brass,
      borderWidth: 2.5,
    });

    const rails = new Graphics();
    rails.rect(shopX + 10, shaftY + 86, 4, Math.max(60, shaftH - 102)).fill({ color: HEX.brassDark });
    rails.rect(shopX + shopW - 14, shaftY + 86, 4, Math.max(60, shaftH - 102)).fill({ color: HEX.brassDark });
    this.view.addChild(rails);

    const totalInk = state.cycle.bankedImpressions + state.cycle.unbankedImpressions;
    const fumble = state.hands.penalties.restockStampFumble;
    const restockLabel =
      fumble > 0
        ? `RESTOCK (${state.dumbwaiter.restockInkCost} INK | -${fumble} STAMPS)`
        : `RESTOCK (${state.dumbwaiter.restockInkCost} INK)`;
    const restockW = Math.round(
      Math.max(fumble > 0 ? 248 : 198, (fumble > 0 ? 310 : 256) * uiScale),
    );
    const restockX = shopX + shopW - restockW - 22;

    this.view.addChild(
      makeText(
        `STAMPS ${state.economy.brassStamps}  |  INK ${totalInk}  |  MULT x${state.economy.editionMult.toFixed(2)}`,
        {
          fontSize: fs(17),
          fontWeight: 'bold',
          letterSpacing: 0.8,
          fill: HEX.lampHot,
          wordWrap: true,
          wordWrapWidth: restockX - (shopX + 26) - 12,
        },
        shopX + 26,
        shaftY + 28,
        0,
        0.5,
      ),
    );
    const canAffordRestock = state.economy.impressions >= state.dumbwaiter.restockInkCost;
    this.view.addChild(
      makeBrassButton(restockLabel, restockX, shaftY + 11, restockW, 34, {
        disabled: shopDisabled || !canAffordRestock,
        danger: fumble > 0,
        fontSize: fs(14),
        onClick: () => {
          this.juice.triggerCameraJolt(2.5);
          this.engine.restockDumbwaiter();
        },
      }),
    );

    // Live clamp jam-heat readout sub-strip directly under the header row
    const clampInfo = formatClampReadoutLines(jamSnap, false);
    const stripX = shopX + 26;
    const stripY = shaftY + 51;
    const stripW = shopW - 52;
    const stripH = 26;
    const stripG = new Graphics();
    stripG
      .roundRect(stripX, stripY, stripW, stripH, 2)
      .fill({ color: HEX.ironDark })
      .stroke({ color: clampInfo.hot ? HEX.censorRed : HEX.brassDark, width: 1.4 });
    this.view.addChild(stripG);
    this.view.addChild(
      makeText(
        clampInfo.primary,
        {
          fontSize: fs(13),
          fontWeight: 'bold',
          letterSpacing: 0.8,
          fill: clampInfo.hot ? HEX.censorRed : HEX.brassLight,
        },
        stripX + stripW / 2,
        stripY + stripH / 2,
      ),
    );

    const hasBanner = shopLockedByHand || shopClosed;
    const areaTop = stripY + stripH + 9;
    const areaH = Math.max(176, shaftY + shaftH - areaTop - (hasBanner ? 50 : 14));
    this.renderOffersList(
      state,
      shopX + 26,
      areaTop,
      shopW - 52,
      areaH,
      shopDisabled,
      shopClosed,
      true,
      uiScale,
    );

    if (shopLockedByHand || shopClosed) {
      const bar = new Graphics();
      bar
        .roundRect(shopX + 26, shaftY + shaftH - 44, shopW - 52, 32, 3)
        .fill({ color: shopLockedByHand ? HEX.censorRedDark : HEX.ironDark, alpha: 0.95 })
        .stroke({ color: shopLockedByHand ? HEX.censorRed : HEX.brass, width: 1.8 });
      this.view.addChild(bar);
      this.view.addChild(
        makeText(
          shopLockedByHand
            ? 'SHOP LOCKED -- LEFT HAND CANNOT OPERATE CRANK'
            : 'SHAFT SEALED -- CLEAR A PROOF CHECK TO OPEN DUMBWAITER',
          { fontSize: fs(15), fontWeight: 'bold', letterSpacing: 0.8, fill: shopLockedByHand ? HEX.newsprint : HEX.amber },
          width * 0.5,
          shaftY + shaftH - 28,
        ),
      );
    }

    // Compact iron-louvered sealed route manifold bar beneath the shaft
    const louverY = shaftY + shaftH + 10;
    const louverH = 30;
    const louverG = new Graphics();
    louverG
      .roundRect(shopX, louverY, shopW, louverH, 3)
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brassDark, width: 1.5 });
    for (let sx = shopX + 10; sx < shopX + shopW - 10; sx += 26) {
      louverG.rect(sx, louverY + 4, 14, louverH - 8).fill({ color: HEX.ironMid, alpha: 0.5 });
    }
    this.view.addChild(louverG);
    this.view.addChild(
      makeText(
        'ROUTE MANIFOLD SEALED  --  [A] RETURN TO PRESS',
        { fontSize: fs(13), fontWeight: 'bold', letterSpacing: 1.4, fill: HEX.brass },
        width * 0.5,
        louverY + louverH / 2,
      ),
    );
  }

  private renderOffersList(
    state: GameState,
    x: number,
    topY: number,
    w: number,
    areaH: number,
    shopDisabled: boolean,
    shopClosed: boolean,
    centeredJam: boolean,
    uiScale: number,
  ): void {
    const allOffers = state.dumbwaiter.extraPullOffer
      ? [...state.dumbwaiter.offers, state.dumbwaiter.extraPullOffer]
      : state.dumbwaiter.offers;
    const count = Math.max(1, allOffers.length);
    const oGap = centeredJam ? (count >= 4 ? 7 : 9) : count >= 4 ? 6 : 8;
    const oH = Math.floor((areaH - oGap * (count - 1)) / count);
    const fs = (px1080: number): number => Math.max(9.5, Math.round(px1080 * uiScale));

    allOffers.forEach((offer, idx) => {
      const oy = topY + idx * (oH + oGap);
      const canAfford =
        offer.currency === 'stamps'
          ? state.economy.brassStamps >= offer.cost
          : state.economy.impressions >= offer.cost;

      const og = new Graphics();
      og.roundRect(x, oy, w, oH, 3)
        .fill({ color: offer.sold || shopClosed ? HEX.ironDark : HEX.ironMid })
        .stroke({
          color:
            offer.sold || shopClosed
              ? HEX.brassDark
              : offer.kind === 'extra_pulls'
                ? HEX.amber
                : HEX.brass,
          width: 1.5,
        });
      this.view.addChild(og);

      const buyW = centeredJam
        ? Math.round(Math.max(134, 174 * uiScale))
        : Math.min(120, Math.max(98, Math.round(w * 0.24)));
      const buyH = Math.min(centeredJam ? 40 : 34, Math.max(24, oH - 12));

      // Diegetic category badge distinguishing CYLINDER RELIC / INK RATION / SPECIAL / TYPE-DIE
      const badge = getOfferBadgeStyle(offer.kind);
      const badgeH = oH < 66 ? 16 : oH >= 90 ? 21 : 18;
      const badgeW = Math.round(
        badge.widthRatio * (centeredJam ? Math.max(0.95, uiScale) : 0.92),
      );
      const topRowY = oy + Math.round(oH * (oH <= 72 ? 0.27 : 0.29));
      const badgeG = new Graphics();
      badgeG
        .roundRect(x + 12, topRowY - Math.round(badgeH / 2), badgeW, badgeH, 2)
        .fill({ color: offer.sold || shopClosed ? HEX.ironDark : badge.fill })
        .stroke({ color: offer.sold || shopClosed ? HEX.brassDark : badge.border, width: 1.2 });
      this.view.addChild(badgeG);
      this.view.addChild(
        makeText(
          badge.label,
          {
            fontSize: centeredJam ? fs(11) : 8.5,
            fontWeight: 'bold',
            letterSpacing: 0.5,
            fill: offer.sold || shopClosed ? HEX.newsprintDim : badge.textColor,
          },
          x + 12 + badgeW / 2,
          topRowY,
        ),
      );

      const titleMaxW = Math.max(90, w - buyW - badgeW - 44);
      const baseTitleSize = centeredJam ? fs(18) : oH < 66 ? 10 : 11;
      const upperName = offer.name.toUpperCase();
      const approxTitleW = upperName.length * baseTitleSize * 0.62;
      const titleFontSize =
        approxTitleW > titleMaxW
          ? Math.max(8.5, Math.floor((baseTitleSize * titleMaxW) / approxTitleW))
          : baseTitleSize;

      this.view.addChild(
        makeText(
          upperName,
          {
            fontSize: titleFontSize,
            fontWeight: 'bold',
            fill: offer.sold || shopClosed ? HEX.newsprintDim : HEX.lampHot,
          },
          x + 20 + badgeW,
          topRowY,
          0,
          0.5,
        ),
      );

      this.view.addChild(
        makeText(
          offer.description,
          {
            fontSize: centeredJam ? fs(14.5) : oH < 68 ? 8.5 : 9.5,
            fill: offer.sold || shopClosed ? HEX.newsprintDim : HEX.newsprint,
            wordWrap: true,
            wordWrapWidth: Math.max(120, w - buyW - 40),
          },
          x + 14,
          oy + Math.round(oH * (oH <= 72 ? 0.66 : 0.68)),
          0,
          0.5,
        ),
      );

      const priceLabel = offer.sold
        ? 'CLAIMED'
        : offer.cost === 1 && offer.currency === 'stamps'
          ? '1 STAMP'
          : `${offer.cost} ${offer.currency === 'stamps' ? 'STAMPS' : 'INK'}`;
      this.view.addChild(
        makeBrassButton(priceLabel, x + w - buyW - 12, oy + Math.round((oH - buyH) / 2), buyW, buyH, {
          disabled: offer.sold || shopDisabled || !canAfford,
          active: !offer.sold && !shopDisabled && canAfford,
          fontSize: centeredJam ? fs(14) : 9.5,
          onClick: () => {
            this.juice.triggerCameraJolt(3);
            this.engine.purchaseDumbwaiterOffer(offer.offerId);
          },
        }),
      );
    });
  }

  private renderShutteredDispatchPanel(
    boardX: number,
    topY: number,
    rightW: number,
    panelH: number,
  ): void {
    this.view.addChild(
      makeText(
        'PNEUMATIC DISPATCH BOARD | STANDBY',
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        boardX + rightW / 2,
        topY + 24,
      ),
    );
    this.view.addChild(
      makeText(
        'Directives route here after an Edition clears',
        { fontSize: 9.5, fill: HEX.newsprintDim },
        boardX + rightW / 2,
        topY + 44,
      ),
    );

    const shutterX = boardX + 26;
    const shutterY = topY + 68;
    const shutterW = rightW - 52;
    const shutterH = panelH - 96;
    const shutterBg = new Graphics();
    shutterBg
      .roundRect(shutterX, shutterY, shutterW, shutterH, 4)
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brassDark, width: 2 });

    const stubLaneW = shutterW / 3;
    for (let l = 0; l < 3; l += 1) {
      const lx = shutterX + l * stubLaneW + stubLaneW / 2;
      shutterBg
        .rect(lx - 9, shutterY + 8, 18, shutterH - 16)
        .fill({ color: HEX.brassDark, alpha: 0.25 })
        .stroke({ color: HEX.brassDark, width: 1, alpha: 0.4 });
    }

    for (let sy = shutterY + 14; sy < shutterY + shutterH - 10; sy += 22) {
      shutterBg
        .rect(shutterX + 6, sy, shutterW - 12, 13)
        .fill({ color: HEX.ironMid, alpha: 0.86 })
        .stroke({ color: HEX.charcoal, width: 1 });
      shutterBg
        .rect(shutterX + 8, sy + 1, shutterW - 16, 2)
        .fill({ color: HEX.brassDark, alpha: 0.26 });
    }

    const barY = shutterY + shutterH / 2;
    shutterBg
      .rect(shutterX + 10, barY - 46, shutterW - 20, 92)
      .fill({ color: HEX.ironDark, alpha: 0.94 })
      .stroke({ color: HEX.brass, width: 2 });
    shutterBg.rect(shutterX + 14, barY - 40, shutterW - 28, 3).fill({
      color: HEX.brassDark,
    });
    shutterBg.rect(shutterX + 14, barY + 37, shutterW - 28, 3).fill({
      color: HEX.brassDark,
    });
    this.view.addChild(shutterBg);

    this.view.addChild(
      makeText(
        'ROUTE MANIFOLD SEALED',
        {
          fontFamily: FONT_STACK.serif,
          fontSize: 16,
          fontWeight: 'bold',
          letterSpacing: 2.2,
          fill: HEX.amber,
        },
        shutterX + shutterW / 2,
        barY - 12,
      ),
    );
    this.view.addChild(
      makeText(
        'Awaiting Chief Editor route orders -- Dumbwaiter shaft operates at left.',
        {
          fontSize: 10,
          fill: HEX.newsprintDim,
          wordWrap: true,
          wordWrapWidth: shutterW - 60,
          align: 'center',
        },
        shutterX + shutterW / 2,
        barY + 18,
      ),
    );
  }

  public tick(deltaSec: number): void {
    this.pulseClock += deltaSec;
    if (!this.capsuleMarker || !this.capsulePath.active) return;
    if (this.reducedFlashing) {
      this.capsuleMarker.y = this.capsulePath.topY + 20;
      return;
    }
    const t = (this.pulseClock * 0.42) % 1;
    this.capsuleMarker.y =
      this.capsulePath.topY + t * (this.capsulePath.bottomY - this.capsulePath.topY);
  }

  public destroy(): void {
    this.view.destroy({ children: true });
  }
}
