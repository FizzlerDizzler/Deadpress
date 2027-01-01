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

export class Wall3PneumaticScene implements BunkerWallScene {
  public readonly view = new Container();
  private readonly engine: DeadpressEngine;

  public constructor(engine: DeadpressEngine) {
    this.engine = engine;
  }

  public update(state: GameState, width: number, height: number): void {
    this.view.removeChildren().forEach((child) => child.destroy({ children: true }));
    drawBunkerBackdrop(this.view, width, height, HEX.brass, state.settings.reducedFlashing);
    const b = computeWallBounds(width, height);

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

    const topY = b.safeTop + 42;
    const panelH = Math.min(b.safeHeight - 54, 520);
    const gap = 24;
    const leftW = Math.round((b.safeWidth - gap) * 0.48);
    const rightW = b.safeWidth - gap - leftW;

    // Background vertical brass pneumatic tubes running wall height
    const pipes = new Graphics();
    const pipeXs = [
      b.safeLeft + leftW * 0.25,
      b.safeLeft + leftW * 0.75,
      b.safeLeft + leftW + gap + rightW * 0.2,
      b.safeLeft + leftW + gap + rightW * 0.5,
      b.safeLeft + leftW + gap + rightW * 0.8,
    ];
    for (const px of pipeXs) {
      pipes.rect(px - 10, 62, 20, height - 118).fill({ color: HEX.brassDark, alpha: 0.45 });
      pipes.rect(px - 4, 62, 5, height - 118).fill({ color: HEX.brassLight, alpha: 0.16 });
    }
    this.view.addChild(pipes);

    // 1. Left column: Edition Quota Chute + Dumbwaiter Shop
    const chuteH = 128;
    drawBrassPanel(this.view, b.safeLeft, topY, leftW, chuteH, {
      fill: HEX.ironDark,
      border: HEX.brass,
      borderWidth: 2,
    });
    this.view.addChild(
      makeText(
        state.quota.editionTitle,
        { fontSize: 13, fontWeight: 'bold', letterSpacing: 1.5, fill: HEX.amber },
        b.safeLeft + leftW / 2,
        topY + 28,
      ),
    );
    this.view.addChild(
      makeText(
        `FINAL QUOTA: ${state.quota.finalQuota} IMPRESSIONS`,
        { fontSize: 12, fontWeight: 'bold', fill: HEX.newsprint },
        b.safeLeft + leftW / 2,
        topY + 58,
      ),
    );
    this.view.addChild(
      makeText(
        `PROOF CHECKS: C1 ${Math.round(state.quota.proofCheckCycle1Ratio * 100)}% (${state.quota.proofCheckCycle1Target})  ·  C2 ${Math.round(state.quota.proofCheckCycle2Ratio * 100)}% (${state.quota.proofCheckCycle2Target})`,
        { fontSize: 10.5, fill: HEX.brassLight },
        b.safeLeft + leftW / 2,
        topY + 86,
      ),
    );
    this.view.addChild(
      makeText(
        `CYCLE 3 MISS PENALTY: ${state.quota.cycle3MissPenaltyFingers} FINGERS`,
        { fontSize: 10, fill: HEX.censorRed },
        b.safeLeft + leftW / 2,
        topY + 108,
      ),
    );

    const shopY = topY + chuteH + 18;
    const shopH = panelH - chuteH - 18;
    drawBrassPanel(this.view, b.safeLeft, shopY, leftW, shopH, {
      fill: HEX.ironPanel,
      border: HEX.brass,
      borderWidth: 2,
    });
    this.view.addChild(
      makeText(
        'PNEUMATIC DUMBWAITER SHOP',
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        b.safeLeft + 24,
        shopY + 26,
        0,
        0.5,
      ),
    );
    this.view.addChild(
      makeBrassButton(
        `RESTOCK (${state.dumbwaiter.restockInkCost} INK)`,
        b.safeLeft + leftW - 158,
        shopY + 12,
        136,
        28,
        {
          disabled: state.hands.penalties.dumbwaiterPurchaseDisabled,
          fontSize: 9.5,
          onClick: () => this.engine.restockDumbwaiter(),
        },
      ),
    );

    state.dumbwaiter.offers.forEach((offer, idx) => {
      const oy = shopY + 52 + idx * 92;
      const ow = leftW - 44;
      const ox = b.safeLeft + 22;
      const og = new Graphics();
      og.roundRect(ox, oy, ow, 78, 3)
        .fill({ color: offer.sold ? HEX.ironDark : HEX.ironMid })
        .stroke({ color: offer.sold ? HEX.brassDark : HEX.brass, width: 1.5 });
      this.view.addChild(og);

      this.view.addChild(
        makeText(
          offer.name.toUpperCase(),
          {
            fontSize: 11.5,
            fontWeight: 'bold',
            fill: offer.sold ? HEX.newsprintDim : HEX.amber,
          },
          ox + 14,
          oy + 22,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          offer.description,
          {
            fontSize: 10,
            fill: offer.sold ? HEX.newsprintDim : HEX.newsprint,
            wordWrap: true,
            wordWrapWidth: ow - 148,
          },
          ox + 14,
          oy + 50,
          0,
          0.5,
        ),
      );
      const priceLabel = offer.sold
        ? 'CLAIMED'
        : `${offer.cost} ${offer.currency === 'stamps' ? '★ STAMPS' : 'INK'}`;
      this.view.addChild(
        makeBrassButton(priceLabel, ox + ow - 122, oy + 22, 108, 34, {
          disabled: offer.sold || state.hands.penalties.dumbwaiterPurchaseDisabled,
          active: !offer.sold,
          fontSize: 9.5,
          onClick: () => this.engine.purchaseDumbwaiterOffer(offer.offerId),
        }),
      );
    });

    // 2. Right column: Branching Pneumatic Dispatch Board (3 tube lanes)
    const boardX = b.safeLeft + leftW + gap;
    drawBrassPanel(this.view, boardX, topY, rightW, panelH, {
      fill: HEX.ironPanel,
      border: HEX.brass,
      borderWidth: 2,
    });
    this.view.addChild(
      makeText(
        'DISPATCH BOARD · 3 TUBE ROUTES',
        { fontSize: 12, fontWeight: 'bold', letterSpacing: 2, fill: HEX.brassLight },
        boardX + rightW / 2,
        topY + 26,
      ),
    );
    this.view.addChild(
      makeText(
        'Choose the next Edition tube route between cycles',
        { fontSize: 10, fill: HEX.newsprintDim },
        boardX + rightW / 2,
        topY + 48,
      ),
    );

    const nodes = state.dispatchBoard.nodes;
    const nodeStartY = topY + 76;
    const nodeGap = 18;
    const nodeH = Math.min(126, (panelH - 104 - nodeGap * Math.max(0, nodes.length - 1)) / Math.max(1, nodes.length));

    nodes.forEach((node, idx) => {
      const ny = nodeStartY + idx * (nodeH + nodeGap);
      const nx = boardX + 26;
      const nw = rightW - 52;
      const selected = state.dispatchBoard.selectedNodeId === node.id;

      const card = new Graphics();
      card
        .roundRect(nx, ny, nw, nodeH, 4)
        .fill({ color: selected ? HEX.amberDim : HEX.ironDark })
        .stroke({ color: selected ? HEX.amber : HEX.brass, width: selected ? 2.5 : 1.5 });
      this.view.addChild(card);

      this.view.addChild(
        makeText(
          `LANE ${node.lane + 1} · ${node.title}`,
          {
            fontSize: 12,
            fontWeight: 'bold',
            letterSpacing: 1.5,
            fill: selected ? HEX.newsprint : HEX.amber,
          },
          nx + 16,
          ny + 24,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          node.description,
          {
            fontSize: 10,
            fill: HEX.newsprint,
            wordWrap: true,
            wordWrapWidth: nw - 150,
          },
          nx + 16,
          ny + 56,
          0,
          0.5,
        ),
      );
      this.view.addChild(
        makeText(
          `REWARD: ${node.rewardSummary}${node.riskSummary ? `  ·  RISK: ${node.riskSummary}` : ''}`,
          {
            fontSize: 9.5,
            fontWeight: 'bold',
            fill: node.riskSummary ? HEX.censorRed : HEX.brassLight,
          },
          nx + 16,
          ny + nodeH - 20,
          0,
          0.5,
        ),
      );

      this.view.addChild(
        makeBrassButton(
          selected ? 'LOCKED' : 'SELECT',
          nx + nw - 118,
          ny + nodeH / 2 - 18,
          100,
          36,
          {
            active: selected,
            disabled: !node.available,
            fontSize: 10,
            onClick: () => this.engine.selectDispatchNode(node.id),
          },
        ),
      );
    });
  }

  public tick(_deltaSec: number): void {
    /* Static wall in Sprint 1 shell */
  }

  public destroy(): void {
    this.view.destroy({ children: true });
  }
}
