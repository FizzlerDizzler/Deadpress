import { Container, Graphics } from 'pixi.js';
import type { FingerStatus, HandSide, HandState } from '../contracts';
import { HEX } from '../ui/palette';
import { makeText } from './wallUtils';

interface Droplet {
  x: number;
  y: number;
  vx: number;
  vy: number;
  radius: number;
  alpha: number;
  color: number;
}

export interface HandsLayout {
  readonly restX: number;
  readonly restY: number;
  readonly restW: number;
  readonly restH: number;
  readonly centerX: number;
}

/**
 * First-Person Operator Hands & Tabletop Brass Guillotine Clamp renderer.
 *
 * Sculpted for Wall 1's pitch-dark desk perspective:
 * - No flat full-width bottom dashboard bar.
 * - Heavy cast-iron Guillotine Clamp & anvil bolted center-front on the desk.
 * - Large weathered ink-stained hands reaching up from bottom-left / bottom-right
 *   with anatomical thumbs, scarred palms, ragged blood-seeped bandaged stubs,
 *   and riveted Brass Splints driven strictly by `HandState`.
 */
export class FirstPersonHands {
  public readonly view = new Container();

  private layout: HandsLayout = { restX: 0, restY: 0, restW: 900, restH: 190, centerX: 720 };
  private bladeGroup: Container | null = null;
  private bladeBaseY = 0;
  private clampJaws: Graphics | null = null;
  private leftHandGroup: Container | null = null;
  private rightHandGroup: Container | null = null;
  private leftBaseX = 0;
  private leftBaseY = 0;
  private rightBaseX = 0;
  private rightBaseY = 0;
  private strainGraphics: Graphics | null = null;
  private dropletGraphics: Graphics | null = null;
  private stainGraphics: Graphics | null = null;
  private anvilStains: { dx: number; dy: number; r: number }[] = [];
  private handScale = 1;

  private handsState: HandState | null = null;
  private reducedFlashing = false;
  private armed = false;
  private armProgress = 0;
  private clock = 0;
  private leverThrow = 0;
  private jamRecoilTimer = 0;

  // Chop sequence state machine
  private chopActive = false;
  private chopTimer = 0;
  private chopTargetHand: HandSide = 'left';
  private chopImpactFired = false;
  private chopOnImpact: (() => void) | null = null;
  private chopOnComplete: (() => void) | null = null;
  private droplets: Droplet[] = [];

  public rebuild(
    hands: HandState,
    layout: HandsLayout,
    armed: boolean,
    reducedFlashing: boolean,
  ): void {
    this.handsState = hands;
    this.layout = layout;
    this.armed = armed;
    this.reducedFlashing = reducedFlashing;

    this.view.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.droplets = [];

    const { restX, restY, restW, restH, centerX } = layout;
    this.handScale = Math.min(1.06, Math.max(0.76, restH / 206));
    const s = Math.min(1.08, Math.max(0.70, restH / 240));

    // 1. Center-Front Cast-Iron Guillotine Clamp & Anvil bolted onto the desk
    const bladeW = Math.min(390, restW * 0.38);
    const bladeLeft = centerX - bladeW / 2;
    const anvilH = Math.round(74 * s);
    const anvilY = restY + restH - anvilH - 12;

    const anvil = new Graphics();
    // Heavy cast shadow on workbench desk
    anvil.roundRect(bladeLeft - 26, anvilY + 12, bladeW + 52, anvilH + 4, 6).fill({
      color: HEX.trueBlack,
      alpha: 0.72,
    });
    // Cast-iron anvil base
    anvil
      .roundRect(bladeLeft - 18, anvilY + 6, bladeW + 36, anvilH - 2, 4)
      .fill({ color: HEX.ironDark })
      .stroke({ color: armed || this.chopActive ? HEX.censorRedDark : HEX.brassDark, width: 2 });
    // Worn brass cutting lip across top of anvil
    anvil.rect(bladeLeft - 10, anvilY + 6, bladeW + 20, 6).fill({
      color: armed || this.chopActive ? HEX.censorRedDark : HEX.brassDark,
    });
    anvil.rect(bladeLeft - 6, anvilY + 7, bladeW + 12, 2).fill({
      color: armed || this.chopActive ? HEX.censorRed : HEX.amber,
      alpha: 0.6,
    });
    // Recessed dark blade channel
    anvil.rect(bladeLeft, anvilY + 12, bladeW, 5).fill({ color: HEX.trueBlack });

    // Vertical iron guide pillars flanking the blade path
    const pillarTop = restY + 18;
    const pillarH = anvilY + 26 - pillarTop;
    anvil
      .rect(bladeLeft - 12, pillarTop, 10, pillarH)
      .fill({ color: HEX.ironPlate })
      .stroke({ color: HEX.brassDark, width: 1.2 });
    anvil.rect(bladeLeft - 11, pillarTop + 2, 3, pillarH - 4).fill({
      color: HEX.amber,
      alpha: 0.22,
    });
    anvil
      .rect(bladeLeft + bladeW + 2, pillarTop, 10, pillarH)
      .fill({ color: HEX.ironPlate })
      .stroke({ color: HEX.brassDark, width: 1.2 });
    anvil.rect(bladeLeft + bladeW + 3, pillarTop + 2, 3, pillarH - 4).fill({
      color: HEX.amber,
      alpha: 0.22,
    });

    // Overhead bolted crossbar rail
    anvil
      .roundRect(bladeLeft - 20, pillarTop - 8, bladeW + 40, 12, 2)
      .fill({ color: HEX.ironMid })
      .stroke({ color: armed || this.chopActive ? HEX.censorRed : HEX.brass, width: 1.6 });
    anvil.rect(bladeLeft - 16, pillarTop - 6, bladeW + 32, 2).fill({
      color: HEX.lampHot,
      alpha: 0.35,
    });
    for (const bx of [bladeLeft - 10, bladeLeft + bladeW + 10]) {
      anvil.circle(bx, pillarTop - 2, 2.4).fill({ color: HEX.brassLight });
    }
    this.view.addChild(anvil);

    // 2. Clamp jaws (tighten inward onto the anvil during chop)
    const jaws = new Graphics();
    this.clampJaws = jaws;
    this.drawClampJaws(0);
    this.view.addChild(jaws);

    // 3. Angled Honed Steel Guillotine Blade catching warm overhead lamp light
    const bladeGroup = new Container();
    const bladeG = new Graphics();
    bladeG
      .poly([
        bladeLeft,
        0,
        bladeLeft + bladeW,
        0,
        bladeLeft + bladeW,
        28,
        bladeLeft,
        15,
      ])
      .fill({ color: armed ? HEX.ironMid : HEX.ironPlate })
      .stroke({ color: armed ? HEX.censorRed : HEX.brassDark, width: 1.8 });
    // Specular steel bevel
    bladeG
      .poly([
        bladeLeft + 2,
        10,
        bladeLeft + bladeW - 2,
        21,
        bladeLeft + bladeW - 2,
        26,
        bladeLeft + 2,
        14,
      ])
      .fill({ color: armed ? HEX.censorRed : HEX.newsprintDim, alpha: armed ? 0.52 : 0.35 });
    // Honed razor edge highlight
    bladeG.moveTo(bladeLeft + 2, 14).lineTo(bladeLeft + bladeW - 2, 27).stroke({
      color: armed ? HEX.newsprint : HEX.lampHot,
      width: 2.2,
    });
    // Heavy mounting rivets along blade spine
    for (let i = 1; i <= 5; i += 1) {
      bladeG.circle(bladeLeft + (bladeW * i) / 6, 7, 2.4).fill({ color: HEX.brass });
    }
    bladeGroup.addChild(bladeG);
    this.bladeBaseY = pillarTop + 14;
    bladeGroup.position.set(0, this.bladeBaseY - this.armProgress * 12);
    this.bladeGroup = bladeGroup;
    this.view.addChild(bladeGroup);

    // 4. Giant Riveted Brass Nameplate bolted to the front of the Anvil (BIG diegetic Fingers readout)
    const plateW = bladeW - 14;
    const plateX = centerX - plateW / 2;
    const plateY = anvilY + 14;
    const plateH = Math.max(48, anvilH - 14);
    const plateG = new Graphics();
    plateG
      .roundRect(plateX, plateY, plateW, plateH, 3)
      .fill({ color: HEX.trueBlack })
      .stroke({ color: hands.totalFingersLost > 0 ? HEX.censorRed : HEX.lampHot, width: 2 });
    plateG.circle(plateX + 8, plateY + 8, 2).fill({ color: HEX.brassLight });
    plateG.circle(plateX + plateW - 8, plateY + 8, 2).fill({ color: HEX.brassLight });
    plateG.circle(plateX + 8, plateY + plateH - 8, 2).fill({ color: HEX.brassLight });
    plateG.circle(plateX + plateW - 8, plateY + plateH - 8, 2).fill({ color: HEX.brassLight });
    this.view.addChild(plateG);

    const totalLeft = hands.effectiveLeftFingers + hands.effectiveRightFingers;
    this.view.addChild(
      makeText(
        `FINGERS ${totalLeft}/10`,
        {
          fontSize: Math.round(28 * s),
          fontWeight: 'bold',
          letterSpacing: 1.4,
          fill: hands.totalFingersLost > 0 ? HEX.censorRed : HEX.lampHot,
        },
        centerX,
        plateY + plateH * 0.35,
      ),
    );
    const subStatus =
      hands.penalties.activePenalties.length > 0
        ? `L${hands.effectiveLeftFingers}·R${hands.effectiveRightFingers} · ${hands.penalties.activePenalties[0].label}`
        : armed
          ? `L${hands.effectiveLeftFingers}·R${hands.effectiveRightFingers} · CLAMP ARMED`
          : `L${hands.effectiveLeftFingers}·R${hands.effectiveRightFingers} · BLOOD ×${hands.bloodInkMult.toFixed(2)}`;
    this.view.addChild(
      makeText(
        subStatus,
        {
          fontSize: Math.max(12, Math.round(17 * s)),
          fontWeight: 'bold',
          fill:
            hands.penalties.activePenalties.length > 0 || armed
              ? HEX.amber
              : HEX.newsprint,
        },
        centerX,
        plateY + plateH * 0.77,
      ),
    );

    // 5. Big Weathered First-Person Left Hand reaching up from bottom-left desk edge
    const handW = 248 * this.handScale;
    const leftGroup = new Container();
    this.leftBaseX = Math.max(restX - 38, bladeLeft - handW - 22);
    this.leftBaseY = restY + restH - 178 * this.handScale;
    leftGroup.position.set(this.leftBaseX, this.leftBaseY);
    leftGroup.scale.set(this.handScale);
    this.drawWeatheredHand(leftGroup, hands.leftDigitStatuses, 'left', false);
    this.leftHandGroup = leftGroup;
    this.view.addChild(leftGroup);

    // 6. Big Weathered First-Person Right Hand reaching up from bottom-right desk edge
    const rightGroup = new Container();
    this.rightBaseX = Math.min(restX + restW - handW + 38, bladeLeft + bladeW + 22);
    this.rightBaseY = restY + restH - 178 * this.handScale;
    rightGroup.position.set(this.rightBaseX, this.rightBaseY);
    rightGroup.scale.set(this.handScale);
    this.drawWeatheredHand(
      rightGroup,
      hands.rightDigitStatuses,
      'right',
      hands.penalties.rightHandUnusable,
    );
    this.rightHandGroup = rightGroup;
    this.view.addChild(rightGroup);

    // 7. Crippled-hand strain arcs & jam sparks layer
    const strainG = new Graphics();
    this.strainGraphics = strainG;
    this.view.addChild(strainG);

    // 8. Persistent anvil blood-ink stain marks surviving chops until run reset
    const stains = new Graphics();
    this.stainGraphics = stains;
    this.drawAnvilStains();
    this.view.addChild(stains);

    // 9. Ink / Blood droplet burst layer
    const drops = new Graphics();
    this.dropletGraphics = drops;
    this.view.addChild(drops);
  }

  public resetStains(): void {
    this.anvilStains = [];
    this.drawAnvilStains();
  }

  private drawAnvilStains(): void {
    const sg = this.stainGraphics;
    if (!sg) return;
    sg.clear();
    if (this.anvilStains.length === 0) return;
    const { restY, restH, centerX } = this.layout;
    const anvilY = restY + restH - 70;
    for (const s of this.anvilStains) {
      sg.ellipse(centerX + s.dx, anvilY + s.dy, s.r * 1.4, s.r * 0.65).fill({
        color: HEX.censorRedDark,
        alpha: 0.88,
      });
      sg.circle(centerX + s.dx, anvilY + s.dy, s.r * 0.55).fill({
        color: HEX.censorRed,
        alpha: 0.72,
      });
    }
  }

  private drawClampJaws(closedAmount: number): void {
    if (!this.clampJaws) return;
    const { restY, restW, restH, centerX } = this.layout;
    const s = Math.min(1.08, Math.max(0.70, restH / 240));
    const bladeW = Math.min(390, restW * 0.38);
    const bladeLeft = centerX - bladeW / 2;
    const anvilH = Math.round(74 * s);
    const anvilY = restY + restH - anvilH - 12;
    const spread = (1 - closedAmount) * 14;
    const g = this.clampJaws;
    g.clear();

    // Left & right iron clamp jaws squeezing toward center anvil
    const jawColor = closedAmount > 0.2 ? HEX.censorRed : HEX.brass;
    const leftJawX = bladeLeft - 46 + closedAmount * 30;
    const rightJawX = bladeLeft + bladeW + 12 - closedAmount * 30;
    g.roundRect(leftJawX, anvilY - 22 - spread * 0.5, 34, 18, 3)
      .fill({ color: HEX.ironPlate })
      .stroke({ color: jawColor, width: 1.5 });
    g.roundRect(rightJawX, anvilY - 22 - spread * 0.5, 34, 18, 3)
      .fill({ color: HEX.ironPlate })
      .stroke({ color: jawColor, width: 1.5 });
  }

  private drawWeatheredHand(
    target: Container,
    statuses: readonly [
      FingerStatus,
      FingerStatus,
      FingerStatus,
      FingerStatus,
      FingerStatus,
    ],
    side: HandSide,
    retractedUnusable: boolean,
  ): void {
    const g = new Graphics();
    const isLeft = side === 'left';
    const offsetY = retractedUnusable ? 28 : 0;
    const dimAlpha = retractedUnusable ? 0.45 : 1;

    // Grounded contact shadow on workbench desk beneath sleeve & palm
    g.ellipse(124, 168 + offsetY, 128, 32).fill({ color: HEX.trueBlack, alpha: 0.72 });

    // 1920s heavy charcoal tweed coat sleeve angled subtly toward foreground corners
    const sleevePoly = isLeft
      ? [-18, 212 + offsetY, 14, 146 + offsetY, 212, 134 + offsetY, 236, 212 + offsetY]
      : [12, 212 + offsetY, 36, 134 + offsetY, 234, 146 + offsetY, 266, 212 + offsetY];
    g.poly(sleevePoly)
      .fill({ color: HEX.ironDark, alpha: 0.96 })
      .stroke({ color: HEX.brassDark, width: 1.6 });
    // Tweed sleeve shoulder fold highlight catching warm overhead light
    const sleeveHighlight = isLeft
      ? [16, 152 + offsetY, 206, 138 + offsetY, 198, 154 + offsetY, 24, 166 + offsetY]
      : [42, 138 + offsetY, 230, 152 + offsetY, 224, 166 + offsetY, 48, 154 + offsetY];
    g.poly(sleeveHighlight).fill({ color: HEX.ironMid, alpha: 0.8 });

    // Rumpled ink-stained newsprint shirt cuff emerging from coat sleeve
    const cuffPoly = isLeft
      ? [22, 142 + offsetY, 204, 130 + offsetY, 210, 148 + offsetY, 18, 158 + offsetY]
      : [44, 130 + offsetY, 226, 142 + offsetY, 230, 158 + offsetY, 38, 148 + offsetY];
    g.poly(cuffPoly)
      .fill({ color: HEX.gauzeDirty, alpha: 0.78 * dimAlpha })
      .stroke({ color: HEX.skinShadow, width: 1.2 });
    // Ink stain on cuff edge
    g.ellipse(isLeft ? 174 : 74, 142 + offsetY, 18, 5).fill({
      color: HEX.trueBlack,
      alpha: 0.35,
    });
    // Tarnished brass cufflink catching amber glint
    g.circle(isLeft ? 54 : 194, 148 + offsetY, 6)
      .fill({ color: HEX.brass })
      .stroke({ color: HEX.lampHot, width: 1.3 });
    g.circle(isLeft ? 52 : 192, 146 + offsetY, 2).fill({ color: HEX.lampHot, alpha: 0.8 });

    // Sculpted weathered wrist & broad palm (top-lit warm skin fading to dark underside)
    const palmBase = isLeft
      ? [36, 136 + offsetY, 26, 86 + offsetY, 54, 62 + offsetY, 184, 64 + offsetY, 208, 98 + offsetY, 196, 134 + offsetY]
      : [52, 134 + offsetY, 40, 98 + offsetY, 64, 64 + offsetY, 194, 62 + offsetY, 222, 86 + offsetY, 212, 136 + offsetY];
    g.poly(palmBase)
      .fill({ color: HEX.skinShadow, alpha: dimAlpha })
      .stroke({ color: HEX.voidBlack, width: 2 });

    // Warm overhead-lit upper palm plane (chiaroscuro modeling)
    const palmLit = isLeft
      ? [44, 114 + offsetY, 38, 86 + offsetY, 60, 68 + offsetY, 178, 69 + offsetY, 196, 94 + offsetY, 184, 118 + offsetY]
      : [64, 118 + offsetY, 52, 94 + offsetY, 70, 69 + offsetY, 188, 68 + offsetY, 210, 86 + offsetY, 204, 114 + offsetY];
    g.poly(palmLit).fill({ color: HEX.skinMid, alpha: 0.92 * dimAlpha });

    // Bright dorsal knuckle ridge catching tungsten key light
    g.roundRect(isLeft ? 48 : 66, 68 + offsetY, 134, 16, 7).fill({
      color: HEX.skinLight,
      alpha: 0.45 * dimAlpha,
    });

    // Subtle tendons, scars, and black printer's ink grime on the back of the hand
    for (let t = 0; t < 4; t += 1) {
      const tx = (isLeft ? 64 : 82) + t * 32;
      g.moveTo(tx, 76 + offsetY)
        .lineTo(tx + (isLeft ? -4 : 4), 124 + offsetY)
        .stroke({ color: HEX.skinShadow, width: 2.2, alpha: 0.52 });
      g.moveTo(tx + 2, 76 + offsetY)
        .lineTo(tx + (isLeft ? -2 : 6), 118 + offsetY)
        .stroke({ color: HEX.skinLight, width: 1.1, alpha: 0.28 * dimAlpha });
    }
    // Scar slash across knuckle back
    g.moveTo(isLeft ? 74 : 114, 96 + offsetY)
      .lineTo(isLeft ? 106 : 148, 108 + offsetY)
      .stroke({ color: HEX.censorRedDark, width: 1.8, alpha: 0.45 });
    // Printer's ink grime smudge across outer palm
    g.ellipse(isLeft ? 64 : 184, 102 + offsetY, 18, 11).fill({
      color: HEX.trueBlack,
      alpha: 0.28,
    });

    // Draw 5 anatomically positioned digits (thumb on inner side toward Guillotine)
    const fingerSpecs = isLeft
      ? [
          { x: 40, baseY: 74, w: 28, h: 52, rot: -0.14 }, // pinky
          { x: 74, baseY: 69, w: 30, h: 66, rot: -0.06 }, // ring
          { x: 112, baseY: 67, w: 32, h: 74, rot: 0.0 }, // middle
          { x: 150, baseY: 70, w: 30, h: 64, rot: 0.06 }, // index
          { x: 196, baseY: 94, w: 34, h: 48, rot: 0.42 }, // thumb (inner)
        ]
      : [
          { x: 52, baseY: 94, w: 34, h: 48, rot: -0.42 }, // thumb (inner)
          { x: 96, baseY: 70, w: 30, h: 64, rot: -0.06 }, // index
          { x: 134, baseY: 67, w: 32, h: 74, rot: 0.0 }, // middle
          { x: 172, baseY: 69, w: 30, h: 66, rot: 0.06 }, // ring
          { x: 206, baseY: 74, w: 28, h: 52, rot: 0.14 }, // pinky
        ];

    target.addChild(g);

    statuses.forEach((status, i) => {
      const spec = fingerSpecs[i];
      const fg = new Graphics();
      fg.position.set(spec.x, spec.baseY + offsetY);
      fg.rotation = spec.rot;

      const hw = spec.w / 2;
      const fh = spec.h;

      if (status === 'intact') {
        // Dark base silhouette + weathered skin
        fg.roundRect(-hw - 1, -fh, spec.w + 2, fh + 14, hw * 0.85)
          .fill({ color: HEX.skinShadow, alpha: dimAlpha })
          .stroke({ color: HEX.voidBlack, width: 1.5 });
        fg.roundRect(-hw + 2, -fh + 2, spec.w - 4, fh + 8, hw * 0.72).fill({
          color: HEX.skinMid,
          alpha: 0.94 * dimAlpha,
        });
        // Warm tungsten top-lit ridge
        fg.roundRect(-hw + 4, -fh + 4, spec.w * 0.46, fh * 0.78, 5).fill({
          color: HEX.skinLight,
          alpha: 0.42 * dimAlpha,
        });
        // Heavy black printer's ink smudge on fingertip
        fg.roundRect(-hw + 3, -fh + 1, spec.w - 6, Math.min(18, fh * 0.3), 6).fill({
          color: HEX.trueBlack,
          alpha: 0.58,
        });
        // Pale dirty fingernail
        fg.roundRect(-hw + 6, -fh + 3, spec.w - 12, 10, 4)
          .fill({ color: HEX.gauzeDirty, alpha: 0.55 * dimAlpha })
          .stroke({ color: HEX.voidBlack, width: 0.8, alpha: 0.55 });
        // Joint knuckle creases
        for (const frac of [0.38, 0.68]) {
          fg.moveTo(-hw + 4, -fh * frac)
            .lineTo(hw - 4, -fh * frac)
            .stroke({ color: HEX.skinShadow, width: 1.6, alpha: 0.78 });
        }
      } else if (status === 'bandaged_stub') {
        const stubH = Math.round(fh * 0.38);
        // Dark crimson seepage smear on knuckle skin below the severed stump
        fg.ellipse(0, 6, spec.w * 0.44, 8).fill({
          color: HEX.censorRedDark,
          alpha: 0.72,
        });
        // Raw truncated stump wrapped tightly in dirty newsprint gauze
        fg.roundRect(-hw - 1, -stubH, spec.w + 2, stubH + 14, 7)
          .fill({ color: HEX.gauzeDirty })
          .stroke({ color: HEX.censorRedDark, width: 2.2 });
        // Vivid censor-red blood-ink crown soaking through top of gauze
        fg.roundRect(-hw + 1, -stubH + 1, spec.w - 2, Math.max(12, stubH * 0.46), 6).fill({
          color: HEX.censorRed,
          alpha: 0.96,
        });
        // Bold dark crimson drip bead hanging over the gauze edge
        fg.circle(-hw * 0.25, -stubH + Math.max(14, stubH * 0.52), 3.6).fill({
          color: HEX.censorRedDark,
        });
        // Crossed gauze bandage wrap lines
        fg.moveTo(-hw, -stubH * 0.55)
          .lineTo(hw, -stubH * 0.30)
          .stroke({ color: HEX.censorRedDark, width: 1.9 });
        fg.moveTo(hw, -stubH * 0.62)
          .lineTo(-hw, -stubH * 0.20)
          .stroke({ color: HEX.newsprint, width: 1.4, alpha: 0.9 });
      } else {
        // Riveted Brass Splint prosthetic digit
        fg.roundRect(-hw + 3, -fh, spec.w - 6, fh + 14, 4)
          .fill({ color: HEX.brassDark })
          .stroke({ color: HEX.lampHot, width: 1.6 });
        // Warm brass face highlight
        fg.roundRect(-hw + 5, -fh + 2, spec.w * 0.42, fh + 4, 2).fill({
          color: HEX.brassLight,
          alpha: 0.62,
        });
        // Hinged iron knuckle pins
        for (const frac of [0.34, 0.7]) {
          fg.circle(0, -fh * frac, 4).fill({ color: HEX.ironDark }).stroke({
            color: HEX.amber,
            width: 1,
          });
        }
      }

      target.addChild(fg);
    });

    // Subtle embossed leather tag tucked on cuff (diegetic hand label, zero HUD chrome)
    const tagX = isLeft ? 114 : 134;
    const tagG = new Graphics();
    tagG
      .roundRect(tagX - 66, 146 + offsetY, 132, 23, 2)
      .fill({ color: HEX.trueBlack, alpha: 0.92 })
      .stroke({ color: retractedUnusable ? HEX.censorRed : HEX.brass, width: 1.2 });
    target.addChild(tagG);
    target.addChild(
      makeText(
        isLeft
          ? 'LEFT · BENCH'
          : retractedUnusable
            ? 'RIGHT · LOST'
            : 'RIGHT · LEVER',
        {
          fontSize: 13,
          fontWeight: 'bold',
          letterSpacing: 0.8,
          fill: retractedUnusable ? HEX.censorRed : HEX.lampHot,
        },
        tagX,
        157.5 + offsetY,
      ),
    );
  }

  public setLeverThrow(progress: number): void {
    this.leverThrow = progress;
  }

  public setBladeArmed(armed: boolean): void {
    this.armed = armed;
  }

  public isChopping(): boolean {
    return this.chopActive;
  }

  /** Plays a sharp double-buck recoil and metallic sparks when a crippled grip jams the lever. */
  public triggerJamRecoil(): void {
    this.jamRecoilTimer = 0.42;
    if (this.reducedFlashing) return;
    const baseX = this.handsState?.penalties.rightHandUnusable
      ? this.leftBaseX + 124 * this.handScale
      : this.rightBaseX + 124 * this.handScale;
    const baseY = this.rightBaseY + 52 * this.handScale;
    for (let i = 0; i < 10; i += 1) {
      const ang = (i / 10) * Math.PI * 2;
      this.droplets.push({
        x: baseX,
        y: baseY,
        vx: Math.cos(ang) * 110,
        vy: Math.sin(ang) * 85 - 45,
        radius: 2.4,
        alpha: 0.95,
        color: HEX.lampHot,
      });
    }
  }

  /** Plays the heavy 1.55s slow-motion-feeling Guillotine chop sequence and fires `onImpact` at blade strike. */
  public triggerChop(hand: HandSide, onImpact: () => void, onComplete?: () => void): void {
    if (this.chopActive) return;
    this.chopActive = true;
    this.chopTimer = 0;
    this.chopTargetHand = hand;
    this.chopImpactFired = false;
    this.chopOnImpact = onImpact;
    this.chopOnComplete = onComplete ?? null;
  }

  private spawnDroplets(hand: HandSide): void {
    const baseX =
      hand === 'left'
        ? this.leftBaseX + 132 * this.handScale
        : this.rightBaseX + 116 * this.handScale;
    const baseY = this.layout.restY + this.layout.restH - 86;
    const count = this.reducedFlashing ? 10 : 28;
    let seed = 0x7a31 + hand.length * 19 + this.anvilStains.length * 31;
    const next = (): number => {
      seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
      return seed / 0xffffffff;
    };
    for (let i = 0; i < count; i += 1) {
      this.droplets.push({
        x: baseX + (next() - 0.5) * 92,
        y: baseY + (next() - 0.5) * 18,
        vx: (next() - 0.5) * 230,
        vy: -105 - next() * 175,
        radius: 2.4 + next() * 5.6,
        alpha: 0.98,
        color: i % 4 === 0 ? HEX.trueBlack : this.reducedFlashing ? HEX.censorRedDark : HEX.censorRed,
      });
    }
    // Deposit persistent blood-ink splatters onto the anvil rim
    const sideOffset = hand === 'left' ? -68 : 68;
    for (let s = 0; s < 4; s += 1) {
      this.anvilStains.push({
        dx: sideOffset + (next() - 0.5) * 76,
        dy: -1 + next() * 14,
        r: 4 + next() * 7.5,
      });
    }
    this.drawAnvilStains();
  }

  public tick(deltaSec: number): void {
    this.clock += deltaSec;

    // Smoothly arm/unarm blade height
    const armTarget = this.armed ? 1 : 0;
    this.armProgress += (armTarget - this.armProgress) * Math.min(1, deltaSec * 6);

    let bladeOffsetY = -this.armProgress * 12;
    let clampClosed = 0;
    let tensionShudder = 0;

    if (this.chopActive) {
      this.chopTimer += deltaSec;
      if (this.chopTimer < 0.34) {
        // Phase 1 (0.00–0.34s): Iron jaws slam shut, blade draws taut & trembles
        clampClosed = Math.min(1, this.chopTimer / 0.1);
        const draw = Math.min(1, Math.max(0, (this.chopTimer - 0.06) / 0.28));
        tensionShudder = this.reducedFlashing ? 0 : Math.sin(this.clock * 82) * 3.5;
        bladeOffsetY = -12 - draw * 16 + Math.sin(this.clock * 64) * (this.reducedFlashing ? 0 : 1.4);
      } else if (this.chopTimer < 0.52) {
        // Phase 2 (0.34–0.52s): Cubic ease-in slow-motion hang into brutal slam
        clampClosed = 1;
        const p = (this.chopTimer - 0.34) / 0.18;
        const eased = p * p * p;
        bladeOffsetY = -28 + eased * 94;
      } else if (this.chopTimer < 0.78) {
        // Phase 3 (0.52–0.78s): Impact strike & heavy hitstop freeze
        clampClosed = 1;
        bladeOffsetY = 66;
        tensionShudder = this.reducedFlashing ? 0 : Math.sin(this.clock * 96) * 5.2;
        if (!this.chopImpactFired) {
          this.chopImpactFired = true;
          this.spawnDroplets(this.chopTargetHand);
          const cb = this.chopOnImpact;
          this.chopOnImpact = null;
          cb?.();
        }
      } else if (this.chopTimer < 1.55) {
        // Phase 4 (0.78–1.55s): Slow heavy winch retraction revealing the stump
        const p = (this.chopTimer - 0.78) / 0.77;
        const easeOut = 1 - (1 - p) * (1 - p);
        clampClosed = 1 - easeOut;
        bladeOffsetY = 66 * (1 - easeOut) - this.armProgress * 12 * easeOut;
      } else {
        this.chopActive = false;
        this.chopTimer = 0;
        clampClosed = 0;
        const done = this.chopOnComplete;
        this.chopOnComplete = null;
        done?.();
      }
      this.drawClampJaws(clampClosed);
    } else if (this.armed && !this.reducedFlashing) {
      bladeOffsetY += Math.sin(this.clock * 38) * 1.2;
    }

    if (this.bladeGroup) {
      this.bladeGroup.y = this.bladeBaseY + bladeOffsetY;
    }

    // Subtle idle breathing drift on both hands (disabled when reducedFlashing)
    const breathe = this.reducedFlashing ? 0 : Math.sin(this.clock * 1.6) * 2.2;

    const drag = this.handsState?.penalties.leverDragFactor ?? 1;
    const rightUnusable = Boolean(this.handsState?.penalties.rightHandUnusable);
    if (this.jamRecoilTimer > 0) {
      this.jamRecoilTimer = Math.max(0, this.jamRecoilTimer - deltaSec);
    }
    const jamBuck =
      this.jamRecoilTimer > 0 && !this.reducedFlashing
        ? Math.sin(this.jamRecoilTimer * 44) * 8
        : 0;

    if (this.rightHandGroup && this.handsState) {
      const tremor =
        drag > 1.05 && !this.reducedFlashing && this.leverThrow > 0.02
          ? Math.sin(this.clock * 54) * (drag - 1) * 4.5
          : 0;
      const rightClampShake =
        this.chopActive && this.chopTargetHand === 'right' ? tensionShudder : 0;
      this.rightHandGroup.x =
        this.rightBaseX + tremor + (rightUnusable ? 0 : jamBuck) + rightClampShake;
      this.rightHandGroup.y =
        this.rightBaseY +
        breathe +
        (rightUnusable ? 0 : this.leverThrow * 20) +
        Math.abs(rightClampShake) * 0.4;
    }

    if (this.leftHandGroup) {
      const leftClampShake =
        this.chopActive && this.chopTargetHand === 'left' ? tensionShudder : 0;
      const reachDistance = rightUnusable
        ? this.leverThrow * Math.min(280, (this.layout.restW - 260) * 0.48)
        : 0;
      this.leftHandGroup.x =
        this.leftBaseX + reachDistance + (rightUnusable ? jamBuck : 0) + leftClampShake;
      this.leftHandGroup.y =
        this.leftBaseY + breathe * 0.9 + Math.abs(leftClampShake) * 0.4;
    }

    // Radial amber/red strain lines around gripping hand under heavy drag or jam
    if (this.strainGraphics) {
      const sg = this.strainGraphics;
      sg.clear();
      const showStrain =
        (drag > 1.05 && this.leverThrow > 0.02) || this.jamRecoilTimer > 0;
      if (showStrain && this.handsState) {
        const hx =
          (rightUnusable ? this.leftBaseX : this.rightBaseX) + 124 * this.handScale;
        const hy = this.rightBaseY + 62 * this.handScale;
        const col = rightUnusable || this.jamRecoilTimer > 0 ? HEX.censorRed : HEX.lampHot;
        if (this.reducedFlashing) {
          sg.roundRect(hx - 74, hy - 40, 148, 80, 4).stroke({
            color: col,
            width: 2,
            alpha: 0.7,
          });
        } else {
          const pulse = 0.6 + Math.sin(this.clock * 32) * 0.35;
          for (let i = 0; i < 6; i += 1) {
            const ang = -Math.PI * 0.88 + (i / 5) * Math.PI * 0.76;
            const r1 = 62;
            const r2 = 78 + (drag - 1) * 16;
            sg.moveTo(hx + Math.cos(ang) * r1, hy + Math.sin(ang) * r1)
              .lineTo(hx + Math.cos(ang) * r2, hy + Math.sin(ang) * r2)
              .stroke({ color: col, width: 2.4, alpha: pulse });
          }
        }
      }
    }

    // Update droplet particles
    if (this.dropletGraphics) {
      const dg = this.dropletGraphics;
      dg.clear();
      if (this.droplets.length > 0) {
        const nextDrops: Droplet[] = [];
        for (const d of this.droplets) {
          d.x += d.vx * deltaSec;
          d.y += d.vy * deltaSec;
          d.vy += 420 * deltaSec;
          d.alpha -= deltaSec * 1.25;
          if (d.alpha > 0.02) {
            dg.circle(d.x, d.y, d.radius).fill({ color: d.color, alpha: d.alpha });
            nextDrops.push(d);
          }
        }
        this.droplets = nextDrops;
      }
    }
  }

  public destroy(): void {
    this.view.destroy({ children: true });
  }
}
