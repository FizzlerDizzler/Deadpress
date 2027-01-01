import { Container, Graphics } from 'pixi.js';
import type { DeadpressEngine, DispatchNodeType, GameState } from '../contracts';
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

    const isJam = Boolean(this.engine.getJamSnapshot?.().jamRuleset ?? state.jamRuleset);
    const b = computeWallBounds(width, height);
    const uiScale = Math.max(0.68, Math.min(1.08, Math.min(width / 1920, height / 1080)));
    const fs = (px1080: number): number => Math.max(11, Math.round(px1080 * uiScale));

    if (isJam) {
      // Pitch-black void + pneumatic brass pipes rising straight into #000000 + warm overhead cone
      const bg = new Graphics();
      bg.rect(0, 0, width, height).fill({ color: HEX.trueBlack });

      const shopW = Math.min(980, Math.round(b.safeWidth * 0.78));
      const shopX = Math.round(width * 0.5 - shopW * 0.5);
      const topY = Math.round(Math.max(48, Math.min(64, height * 0.068)));

      // Background brass pneumatic pipes vanishing straight into true black above & below
      for (const px of [shopX + shopW * 0.2, shopX + shopW * 0.5, shopX + shopW * 0.8]) {
        for (let s = 0; s < 6; s += 1) {
          const yBot = topY + 6 - s * (topY / 6);
          const segH = topY / 6 + 2;
          const alpha = Math.max(0, 0.44 - s * 0.088);
          if (alpha > 0.01) {
            bg.rect(px - 14, yBot - segH, 28, segH).fill({ color: HEX.brassDark, alpha });
            bg.rect(px - 4, yBot - segH, 7, segH).fill({ color: HEX.amber, alpha: alpha * 0.34 });
          }
        }
        bg.rect(px - 12, topY, 24, height - topY).fill({ color: HEX.brassDark, alpha: 0.26 });
      }
      // Subtle overhead amber cone centered over Dumbwaiter shaft
      bg.ellipse(width * 0.5, height * 0.44, shopW * 0.62, height * 0.48).fill({
        color: HEX.moltenOrange,
        alpha: 0.055,
      });
      this.view.addChild(bg);

      this.view.addChild(
        makeText(
          'DUMBWAITER SERVICE SHAFT',
          {
            fontFamily: FONT_STACK.serif,
            fontSize: fs(28),
            fontWeight: 'bold',
            letterSpacing: 3,
            fill: HEX.lampHot,
          },
          width * 0.5,
          topY + 12,
        ),
      );

      // 1. Centered Edition Quota & Proof-Check Capsule Chute
      const chuteY = topY + Math.round(38 * uiScale);
      const chuteH = Math.round(Math.max(122, 168 * uiScale));
      drawBrassPanel(this.view, shopX, chuteY, shopW, chuteH, {
        fill: HEX.ironDark,
        border: HEX.brass,
        borderWidth: 2,
      });
      this.view.addChild(
        makeText(
          `${state.quota.editionTitle}  ·  FINAL QUOTA: ${state.quota.finalQuota} IMP`,
          { fontSize: fs(22), fontWeight: 'bold', letterSpacing: 1.4, fill: HEX.lampHot },
          width * 0.5,
          chuteY + Math.round(28 * uiScale),
        ),
      );

      const ckCount = state.quota.proofChecks.length;
      const ckGap = 14;
      const ckW = (shopW - 48 - ckGap * Math.max(0, ckCount - 1)) / Math.max(1, ckCount);
      state.quota.proofChecks.forEach((pc, idx) => {
        const cx = shopX + 24 + idx * (ckW + ckGap);
        const cy = chuteY + Math.round(52 * uiScale);
        const ch = chuteH - Math.round(68 * uiScale);
        const statusText = pc.passed ? 'PASSED' : pc.failed ? 'MISSED' : 'PENDING';
        const border = pc.passed ? HEX.amber : pc.failed ? HEX.censorRed : HEX.brassDark;
        const cg = new Graphics();
        cg.roundRect(cx, cy, ckW, ch, 3)
          .fill({ color: pc.failed ? HEX.censorRedDark : HEX.ironMid })
          .stroke({ color: border, width: 1.6 });
        this.view.addChild(cg);
        this.view.addChild(
          makeText(
            `CYCLE ${pc.cycleNumber} · ${Math.round(pc.ratio * 100)}%`,
            { fontSize: fs(15), fontWeight: 'bold', fill: HEX.brassLight },
            cx + ckW / 2,
            cy + Math.round(ch * 0.24),
          ),
        );
        this.view.addChild(
          makeText(
            `${pc.targetImpressions} IMP`,
            { fontSize: fs(22), fontWeight: 'bold', fill: HEX.newsprint },
            cx + ckW / 2,
            cy + Math.round(ch * 0.54),
          ),
        );
        this.view.addChild(
          makeText(
            statusText,
            {
              fontSize: fs(14),
              fontWeight: 'bold',
              fill: pc.passed ? HEX.amber : pc.failed ? HEX.censorRed : HEX.newsprintDim,
            },
            cx + ckW / 2,
            cy + Math.round(ch * 0.82),
          ),
        );
      });

      // 2. Centered Dumbwaiter Service Shaft (with live diegetic Stamps, Ink, Mult & Clamps readout)
      const shopLockedByHand = state.hands.penalties.dumbwaiterPurchaseDisabled;
      const shopClosed = !state.dumbwaiter.canPurchase;
      const shopDisabled = shopLockedByHand || shopClosed;

      const shaftY = chuteY + chuteH + 18;
      const shaftH = Math.min(Math.max(300, height - shaftY - 82), 540);
      drawBrassPanel(this.view, shopX, shaftY, shopW, shaftH, {
        fill: HEX.ironPanel,
        border: shopLockedByHand ? HEX.censorRedDark : shopClosed ? HEX.brassDark : HEX.brass,
        borderWidth: 2.5,
      });

      const rails = new Graphics();
      rails.rect(shopX + 10, shaftY + 56, 4, shaftH - 74).fill({ color: HEX.brassDark });
      rails.rect(shopX + shopW - 14, shaftY + 56, 4, shaftH - 74).fill({ color: HEX.brassDark });
      this.view.addChild(rails);

      // Diegetic brass currency & clamps readout strip in Dumbwaiter header
      const totalInk = state.cycle.bankedImpressions + state.cycle.unbankedImpressions;
      const jamSnap = this.engine.getJamSnapshot?.();
      const clampReadout =
        typeof jamSnap?.clampsOwned === 'number' && typeof jamSnap?.clampsMax === 'number'
          ? `  ·  CLAMPS ${jamSnap.clampsOwned}/${jamSnap.clampsMax}`
          : '';
      this.view.addChild(
        makeText(
          `STAMPS ★ ${state.economy.brassStamps}  ·  INK ${totalInk}  ·  MULT ×${state.economy.editionMult.toFixed(2)}${clampReadout}`,
          { fontSize: fs(18), fontWeight: 'bold', letterSpacing: 0.9, fill: HEX.lampHot },
          shopX + 26,
          shaftY + 30,
          0,
          0.5,
        ),
      );
      const fumble = state.hands.penalties.restockStampFumble;
      const restockLabel =
        fumble > 0
          ? `RESTOCK (${state.dumbwaiter.restockInkCost} INK · -${fumble}★)`
          : `RESTOCK (${state.dumbwaiter.restockInkCost} INK)`;
      const canAffordRestock = state.economy.impressions >= state.dumbwaiter.restockInkCost;
      const restockW = Math.round(Math.max(196, 250 * uiScale));
      this.view.addChild(
        makeBrassButton(restockLabel, shopX + shopW - restockW - 22, shaftY + 12, restockW, 36, {
          disabled: shopDisabled || !canAffordRestock,
          danger: fumble > 0,
          fontSize: fs(15),
          onClick: () => {
            this.juice.triggerCameraJolt(2.5);
            this.engine.restockDumbwaiter();
          },
        }),
      );

      const hasBanner = shopLockedByHand || shopClosed;
      const areaTop = shaftY + 58;
      const areaH = Math.max(190, shaftH - 74 - (hasBanner ? 46 : 0));
      const count = Math.max(1, state.dumbwaiter.offers.length);
      const oGap = 10;
      const oH = Math.floor((areaH - oGap * (count - 1)) / count);
      state.dumbwaiter.offers.forEach((offer, idx) => {
        const oy = areaTop + idx * (oH + oGap);
        const ow = shopW - 52;
        const ox = shopX + 26;
        const canAfford =
          offer.currency === 'stamps'
            ? state.economy.brassStamps >= offer.cost
            : state.economy.impressions >= offer.cost;
        const og = new Graphics();
        og.roundRect(ox, oy, ow, oH, 3)
          .fill({ color: offer.sold || shopClosed ? HEX.ironDark : HEX.ironMid })
          .stroke({ color: offer.sold || shopClosed ? HEX.brassDark : HEX.brass, width: 1.5 });
        this.view.addChild(og);
        const buyW = Math.round(Math.max(134, 174 * uiScale));
        this.view.addChild(
          makeText(
            offer.name.toUpperCase(),
            { fontSize: fs(20), fontWeight: 'bold', fill: offer.sold || shopClosed ? HEX.newsprintDim : HEX.lampHot },
            ox + 16,
            oy + Math.round(oH * 0.3),
            0,
            0.5,
          ),
        );
        this.view.addChild(
          makeText(
            offer.description,
            {
              fontSize: fs(16),
              fill: offer.sold || shopClosed ? HEX.newsprintDim : HEX.newsprint,
              wordWrap: true,
              wordWrapWidth: ow - buyW - 44,
            },
            ox + 16,
            oy + Math.round(oH * 0.67),
            0,
            0.5,
          ),
        );
        const priceLabel = offer.sold
          ? 'CLAIMED'
          : `${offer.cost} ${offer.currency === 'stamps' ? '★ STAMPS' : 'INK'}`;
        this.view.addChild(
          makeBrassButton(
            priceLabel,
            ox + ow - buyW - 16,
            oy + Math.round((oH - 42) / 2),
            buyW,
            42,
            {
              disabled: offer.sold || shopDisabled || !canAfford,
              active: !offer.sold && !shopDisabled && canAfford,
              fontSize: fs(16),
              onClick: () => {
                this.juice.triggerCameraJolt(3);
                this.engine.purchaseDumbwaiterOffer(offer.offerId);
              },
            },
          ),
        );
      });

      if (shopLockedByHand || shopClosed) {
        const bar = new Graphics();
        bar
          .roundRect(shopX + 26, shaftY + shaftH - 48, shopW - 52, 36, 3)
          .fill({ color: shopLockedByHand ? HEX.censorRedDark : HEX.ironDark, alpha: 0.95 })
          .stroke({ color: shopLockedByHand ? HEX.censorRed : HEX.brass, width: 1.8 });
        this.view.addChild(bar);
        this.view.addChild(
          makeText(
            shopLockedByHand
              ? 'SHOP LOCKED — LEFT HAND CANNOT OPERATE CRANK'
              : 'SHAFT SEALED — CLEAR A PROOF CHECK TO OPEN DUMBWAITER',
            { fontSize: fs(16), fontWeight: 'bold', letterSpacing: 0.8, fill: shopLockedByHand ? HEX.newsprint : HEX.amber },
            width * 0.5,
            shaftY + shaftH - 30,
          ),
        );
      }

      // Small quiet sealed-valve note below shaft replacing the cut Dispatch Board
      this.view.addChild(
        makeText(
          'DISPATCH MANIFOLD SEALED  ·  [A] RETURN TO PRESS',
          { fontSize: fs(14), letterSpacing: 1.2, fill: HEX.brass },
          width * 0.5,
          shaftY + shaftH + 20,
        ),
      );
      return;
    }

    drawBunkerBackdrop(this.view, width, height, HEX.brass, this.reducedFlashing);

    this.view.addChild(
      makeText(
        'WALL 3 — PNEUMATIC WALL & DISPATCH BOARD',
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

    const topY = b.safeTop + 38;
    const panelH = Math.min(Math.max(460, b.safeHeight - 44), 600);
    const gap = 24;
    const leftW = Math.round((b.safeWidth - gap) * 0.45);
    const rightW = b.safeWidth - gap - leftW;

    // Wall-height background pneumatic brass tubes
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

    // -----------------------------------------------------------------------
    // 1. Edition Quota Pneumatic Capsule Chute (Left Upper)
    // -----------------------------------------------------------------------
    const chuteH = Math.max(134, Math.round(panelH * 0.27));
    drawBrassPanel(this.view, b.safeLeft, topY, leftW, chuteH, {
      fill: HEX.ironDark,
      border: HEX.brass,
      borderWidth: 2,
    });
    this.view.addChild(
      makeText(
        state.quota.editionTitle,
        { fontSize: 12.5, fontWeight: 'bold', letterSpacing: 1.5, fill: HEX.amber },
        b.safeLeft + leftW / 2,
        topY + 26,
      ),
    );
    this.view.addChild(
      makeText(
        `FINAL QUOTA: ${state.quota.finalQuota} IMPRESSIONS`,
        { fontSize: 12, fontWeight: 'bold', fill: HEX.newsprint },
        b.safeLeft + leftW / 2,
        topY + 52,
      ),
    );

    // Per-cycle Proof Check status stamps driven strictly by `state.quota.proofChecks`
    const checkCount = state.quota.proofChecks.length;
    const ckGap = 10;
    const ckW = (leftW - 40 - ckGap * Math.max(0, checkCount - 1)) / Math.max(1, checkCount);
    state.quota.proofChecks.forEach((pc, idx) => {
      const cx = b.safeLeft + 20 + idx * (ckW + ckGap);
      const cy = topY + 72;
      const ch = 66;
      const statusText = pc.passed ? 'PASSED' : pc.failed ? 'MISSED' : 'PENDING';
      const border = pc.passed ? HEX.amber : pc.failed ? HEX.censorRed : HEX.brassDark;

      const cg = new Graphics();
      cg.roundRect(cx, cy, ckW, ch, 3)
        .fill({ color: pc.failed ? HEX.censorRedDark : HEX.ironMid })
        .stroke({ color: border, width: 1.5 });
      this.view.addChild(cg);

      this.view.addChild(
        makeText(
          `CYCLE ${pc.cycleNumber} · ${Math.round(pc.ratio * 100)}%`,
          { fontSize: 9.5, fontWeight: 'bold', fill: HEX.brassLight },
          cx + ckW / 2,
          cy + 16,
        ),
      );
      this.view.addChild(
        makeText(
          `${pc.targetImpressions} IMP`,
          { fontSize: 10.5, fontWeight: 'bold', fill: HEX.newsprint },
          cx + ckW / 2,
          cy + 34,
        ),
      );
      this.view.addChild(
        makeText(
          statusText,
          {
            fontSize: 9,
            fontWeight: 'bold',
            fill: pc.passed ? HEX.amber : pc.failed ? HEX.censorRed : HEX.newsprintDim,
          },
          cx + ckW / 2,
          cy + 52,
        ),
      );
    });

    // -----------------------------------------------------------------------
    // 2. Pneumatic Dumbwaiter Service Shaft (Left Lower)
    // -----------------------------------------------------------------------
    const shopLockedByHand = state.hands.penalties.dumbwaiterPurchaseDisabled;
    const shopClosed = !state.dumbwaiter.canPurchase;
    const shopDisabled = shopLockedByHand || shopClosed;

    const shopY = topY + chuteH + 16;
    const shopH = panelH - chuteH - 16;
    drawBrassPanel(this.view, b.safeLeft, shopY, leftW, shopH, {
      fill: HEX.ironPanel,
      border: shopLockedByHand ? HEX.censorRedDark : shopClosed ? HEX.brassDark : HEX.brass,
      borderWidth: 2,
    });
    // Vertical counterweight shaft rails
    const rails = new Graphics();
    rails.rect(b.safeLeft + 10, shopY + 46, 4, shopH - 64).fill({ color: HEX.brassDark });
    rails.rect(b.safeLeft + leftW - 14, shopY + 46, 4, shopH - 64).fill({ color: HEX.brassDark });
    this.view.addChild(rails);

    this.view.addChild(
      makeText(
        'DUMBWAITER SHAFT',
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        b.safeLeft + 24,
        shopY + 26,
        0,
        0.5,
      ),
    );
    const fumble = state.hands.penalties.restockStampFumble;
    const restockLabel =
      fumble > 0
        ? `RESTOCK (${state.dumbwaiter.restockInkCost} INK · -${fumble}★)`
        : `RESTOCK (${state.dumbwaiter.restockInkCost} INK)`;
    const canAffordRestock = state.economy.impressions >= state.dumbwaiter.restockInkCost;
    this.view.addChild(
      makeBrassButton(restockLabel, b.safeLeft + leftW - 196, shopY + 12, 174, 28, {
        disabled: shopDisabled || !canAffordRestock,
        danger: fumble > 0,
        fontSize: 9,
        onClick: () => {
          this.juice.triggerCameraJolt(2.5);
          this.engine.restockDumbwaiter();
        },
      }),
    );

    const hasBottomBanner = shopLockedByHand || shopClosed;
    const offerAreaTop = shopY + 48;
    const offerAreaH = Math.max(200, shopH - 64 - (hasBottomBanner ? 36 : 0));
    const offerCount = Math.max(1, state.dumbwaiter.offers.length);
    const offerGap = Math.max(8, Math.round(offerAreaH * 0.04));
    const offerH = Math.floor((offerAreaH - offerGap * (offerCount - 1)) / offerCount);
    state.dumbwaiter.offers.forEach((offer, idx) => {
      const oy = offerAreaTop + idx * (offerH + offerGap);
      const ow = leftW - 44;
      const ox = b.safeLeft + 22;
      const canAfford =
        offer.currency === 'stamps'
          ? state.economy.brassStamps >= offer.cost
          : state.economy.impressions >= offer.cost;
      const og = new Graphics();
      og.roundRect(ox, oy, ow, offerH, 3)
        .fill({ color: offer.sold || shopClosed ? HEX.ironDark : HEX.ironMid })
        .stroke({ color: offer.sold || shopClosed ? HEX.brassDark : HEX.brass, width: 1.5 });
      this.view.addChild(og);

      this.view.addChild(
        makeText(
          offer.name.toUpperCase(),
          {
            fontSize: 11,
            fontWeight: 'bold',
            fill: offer.sold || shopClosed ? HEX.newsprintDim : HEX.amber,
          },
          ox + 14,
          oy + Math.round(offerH * 0.28),
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          offer.description,
          {
            fontSize: offerH < 78 ? 9 : 10,
            fill: offer.sold || shopClosed ? HEX.newsprintDim : HEX.newsprint,
            wordWrap: true,
            wordWrapWidth: ow - 148,
          },
          ox + 14,
          oy + Math.round(offerH * 0.64),
          0,
          0.5,
        ),
      );
      const priceLabel = offer.sold
        ? 'CLAIMED'
        : `${offer.cost} ${offer.currency === 'stamps' ? '★ STAMPS' : 'INK'}`;
      this.view.addChild(
        makeBrassButton(priceLabel, ox + ow - 122, oy + Math.round((offerH - 34) / 2), 108, 34, {
          disabled: offer.sold || shopDisabled || !canAfford,
          active: !offer.sold && !shopDisabled && canAfford,
          fontSize: 9.5,
          onClick: () => {
            this.juice.triggerCameraJolt(3);
            this.engine.purchaseDumbwaiterOffer(offer.offerId);
          },
        }),
      );
    });

    if (shopLockedByHand) {
      const lock = new Graphics();
      lock
        .roundRect(b.safeLeft + 24, shopY + shopH - 44, leftW - 48, 30, 3)
        .fill({ color: HEX.censorRedDark, alpha: 0.94 })
        .stroke({ color: HEX.censorRed, width: 2 });
      this.view.addChild(lock);
      this.view.addChild(
        makeText(
          'SHOP LOCKED — LEFT HAND CANNOT OPERATE CRANK',
          { fontSize: 10, fontWeight: 'bold', fill: HEX.newsprint },
          b.safeLeft + leftW / 2,
          shopY + shopH - 29,
        ),
      );
    } else if (shopClosed) {
      const seal = new Graphics();
      seal
        .roundRect(b.safeLeft + 24, shopY + shopH - 44, leftW - 48, 30, 3)
        .fill({ color: HEX.ironDark, alpha: 0.95 })
        .stroke({ color: HEX.brass, width: 1.5 });
      this.view.addChild(seal);
      this.view.addChild(
        makeText(
          'SHAFT SEALED — CLEAR A PROOF CHECK TO OPEN DUMBWAITER',
          { fontSize: 9.5, fontWeight: 'bold', letterSpacing: 0.6, fill: HEX.amber },
          b.safeLeft + leftW / 2,
          shopY + shopH - 29,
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

    const isStubDispatch =
      !state.dispatchBoard.visible ||
      state.dispatchBoard.nodes.length === 0 ||
      state.dispatchBoard.nodes.every((n) =>
        /sprint\s*3|stub/i.test(`${n.description} ${n.rewardSummary}`),
      );

    if (isStubDispatch) {
      this.view.addChild(
        makeText(
          'PNEUMATIC DISPATCH BOARD · STANDBY',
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

      // Dimmed 3-lane vertical brass pipes behind sealed louvers
      const stubLaneW = shutterW / 3;
      for (let l = 0; l < 3; l += 1) {
        const lx = shutterX + l * stubLaneW + stubLaneW / 2;
        shutterBg
          .rect(lx - 9, shutterY + 8, 18, shutterH - 16)
          .fill({ color: HEX.brassDark, alpha: 0.25 })
          .stroke({ color: HEX.brassDark, width: 1, alpha: 0.4 });
      }

      // Riveted horizontal iron security shutter louvers
      for (let sy = shutterY + 14; sy < shutterY + shutterH - 10; sy += 22) {
        shutterBg
          .rect(shutterX + 6, sy, shutterW - 12, 13)
          .fill({ color: HEX.ironMid, alpha: 0.86 })
          .stroke({ color: HEX.charcoal, width: 1 });
        shutterBg
          .rect(shutterX + 8, sy + 1, shutterW - 16, 2)
          .fill({ color: HEX.brassDark, alpha: 0.26 });
      }

      // Diagonal padlocked brass crossbar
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
          'Awaiting Chief Editor route orders — Dumbwaiter shaft operates at left.',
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
      return;
    }

    this.view.addChild(
      makeText(
        'PNEUMATIC DISPATCH BOARD · 3-LANE ROUTE GRAPH',
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        boardX + rightW / 2,
        topY + 24,
      ),
    );
    this.view.addChild(
      makeText(
        'Select next Edition tube conduit · Branching paths route from Chief Editor intake',
        { fontSize: 9.5, fill: HEX.newsprintDim },
        boardX + rightW / 2,
        topY + 44,
      ),
    );

    // Top intake manifold & bottom Edition collector manifold
    const graphTop = topY + 74;
    const graphBottom = topY + panelH - 36;
    const nodes = state.dispatchBoard.nodes;
    const laneCount = 3;
    const laneW = (rightW - 60) / laneCount;
    const laneCenters = [0, 1, 2].map((l) => boardX + 30 + l * laneW + laneW / 2);

    const manifold = new Graphics();
    // Intake bar
    manifold
      .roundRect(boardX + 36, graphTop - 12, rightW - 72, 16, 4)
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brass, width: 2 });
    // Collector bar
    manifold
      .roundRect(boardX + 36, graphBottom - 4, rightW - 72, 16, 4)
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brass, width: 2 });

    // Branching vertical tubes + curved junction tees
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
      // Subtle crossover pipe links between neighboring lanes
      if (laneIdx < 2) {
        const nextLx = laneCenters[laneIdx + 1];
        const midY = graphTop + 48;
        manifold
          .moveTo(lx + 8, midY)
          .lineTo(nextLx - 8, midY)
          .stroke({ color: HEX.brassDark, width: 4 });
        const lowY = graphBottom - 44;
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
        { fontSize: 8.5, fontWeight: 'bold', letterSpacing: 1.5, fill: HEX.amber },
        boardX + rightW / 2,
        graphTop - 4,
      ),
    );
    this.view.addChild(
      makeText(
        `EDITION ${state.editionNumber + 1} COLLECTOR`,
        { fontSize: 8.5, fontWeight: 'bold', letterSpacing: 1.5, fill: HEX.brassLight },
        boardX + rightW / 2,
        graphBottom + 4,
      ),
    );

    // Animated pneumatic brass capsule traveling down selected lane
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

    // Render each DispatchNode card anchored cleanly over its brass tube lane
    const cardH = Math.min(340, Math.max(280, graphBottom - graphTop - 68));
    const cardY = Math.round((graphTop + graphBottom - cardH) / 2);
    nodes.forEach((node) => {
      const lx = laneCenters[node.lane] ?? laneCenters[0];
      const cw = laneW - 18;
      const cx = lx - cw / 2;
      const selected = state.dispatchBoard.selectedNodeId === node.id;

      const card = new Graphics();
      card
        .roundRect(cx, cardY, cw, cardH, 4)
        .fill({ color: selected ? HEX.ironMid : HEX.ironDark, alpha: 0.96 })
        .stroke({ color: selected ? HEX.amber : HEX.brass, width: selected ? 2.5 : 1.5 });
      // Brass flange collars top & bottom
      card.roundRect(cx + cw / 2 - 22, cardY - 6, 44, 10, 2).fill({
        color: selected ? HEX.amber : HEX.brassDark,
      });
      card.roundRect(cx + cw / 2 - 22, cardY + cardH - 4, 44, 10, 2).fill({
        color: selected ? HEX.amber : HEX.brassDark,
      });
      this.view.addChild(card);

      // Node-type emblem tag
      const tagBg = new Graphics();
      tagBg
        .roundRect(cx + 14, cardY + 18, cw - 28, 22, 2)
        .fill({ color: node.type === 'shady_slug' ? HEX.censorRedDark : HEX.brassDark });
      this.view.addChild(tagBg);
      this.view.addChild(
        makeText(
          `LANE ${node.lane + 1} · ${NODE_TYPE_TAG[node.type]}`,
          { fontSize: 9, fontWeight: 'bold', letterSpacing: 1, fill: HEX.newsprint },
          cx + cw / 2,
          cardY + 29,
        ),
      );

      this.view.addChild(
        makeText(
          node.title,
          {
            fontFamily: FONT_STACK.serif,
            fontSize: 13.5,
            fontWeight: 'bold',
            fill: selected ? HEX.amber : HEX.newsprint,
            wordWrap: true,
            wordWrapWidth: cw - 20,
            align: 'center',
          },
          cx + cw / 2,
          cardY + 76,
        ),
      );

      this.view.addChild(
        makeText(
          node.description,
          {
            fontSize: 9.5,
            fill: HEX.newsprintDim,
            wordWrap: true,
            wordWrapWidth: cw - 24,
            align: 'center',
          },
          cx + cw / 2,
          cardY + 146,
        ),
      );

      // Reward & Risk summary badges
      this.view.addChild(
        makeText(
          `REWARD\n${node.rewardSummary}`,
          {
            fontSize: 9.5,
            fontWeight: 'bold',
            fill: HEX.amber,
            align: 'center',
            wordWrap: true,
            wordWrapWidth: cw - 20,
          },
          cx + cw / 2,
          cardY + 220,
        ),
      );
      if (node.riskSummary) {
        this.view.addChild(
          makeText(
            `RISK\n${node.riskSummary}`,
            {
              fontSize: 9,
              fontWeight: 'bold',
              fill: HEX.censorRed,
              align: 'center',
              wordWrap: true,
              wordWrapWidth: cw - 20,
            },
            cx + cw / 2,
            cardY + 264,
          ),
        );
      }

      this.view.addChild(
        makeBrassButton(
          selected ? 'ROUTE LOCKED' : 'SELECT ROUTE',
          cx + 14,
          cardY + cardH - 48,
          cw - 28,
          34,
          {
            active: selected,
            disabled: !node.available,
            fontSize: 9.5,
            onClick: () => {
              this.juice.triggerCameraJolt(3.5);
              this.engine.selectDispatchNode(node.id);
            },
          },
        ),
      );
    });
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
