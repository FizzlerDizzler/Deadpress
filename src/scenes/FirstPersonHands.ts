import { Container, Graphics } from 'pixi.js';
import type { FingerStatus, HandSide, HandState } from '../contracts';
import { HEX } from '../ui/palette';
import { drawBrassPanel, makeText } from './wallUtils';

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
 * First-Person Operator Hands & Brass Guillotine Hand-Rest renderer.
 *
 * Updates dynamically from `HandState` (intact inked digits -> censor-red
 * bandaged stubs -> riveted brass splints) and plays the Guillotine Clamp
 * arming hum, clamp-shut, blade slam, droplet burst, and retract sequence.
 */
export class FirstPersonHands {
  public readonly view = new Container();

  private layout: HandsLayout = { restX: 0, restY: 0, restW: 600, restH: 120, centerX: 300 };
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

    // 1. Brass Guillotine Hand-Rest plate
    drawBrassPanel(this.view, restX, restY, restW, restH, {
      fill: HEX.ironDark,
      border: armed || this.chopActive ? HEX.censorRed : HEX.brassDark,
      borderWidth: armed || this.chopActive ? 2.5 : 1.5,
      rivets: false,
    });

    // Vertical iron guide rails flanking the blade slot
    const bladeW = Math.min(350, restW * 0.4);
    const bladeLeft = centerX - bladeW / 2;
    const rails = new Graphics();
    rails.rect(bladeLeft - 10, restY - 38, 8, restH + 34).fill({ color: HEX.ironPlate }).stroke({
      color: HEX.brassDark,
      width: 1,
    });
    rails.rect(bladeLeft + bladeW + 2, restY - 38, 8, restH + 34).fill({
      color: HEX.ironPlate,
    }).stroke({ color: HEX.brassDark, width: 1 });
    // Overhead crossbar bolt rail
    rails.roundRect(bladeLeft - 16, restY - 44, bladeW + 32, 12, 2).fill({
      color: HEX.ironDark,
    }).stroke({ color: HEX.brass, width: 1.5 });
    this.view.addChild(rails);

    // 2. Clamp jaws (tighten inward during chop)
    const jaws = new Graphics();
    this.clampJaws = jaws;
    this.drawClampJaws(0);
    this.view.addChild(jaws);

    // 3. Angled Steel Guillotine Blade
    const bladeGroup = new Container();
    const bladeG = new Graphics();
    bladeG
      .poly([
        bladeLeft,
        0,
        bladeLeft + bladeW,
        0,
        bladeLeft + bladeW,
        24,
        bladeLeft,
        13,
      ])
      .fill({ color: armed ? HEX.ironPlate : HEX.brassDark })
      .stroke({ color: armed ? HEX.censorRed : HEX.newsprintDim, width: 1.5 });
    // Ground honed edge highlight
    bladeG.moveTo(bladeLeft + 2, 12).lineTo(bladeLeft + bladeW - 2, 23).stroke({
      color: armed ? HEX.newsprint : HEX.brassLight,
      width: 2,
    });
    // Vertical bevel rivet bar
    for (let i = 1; i <= 4; i += 1) {
      bladeG.circle(bladeLeft + (bladeW * i) / 5, 6, 2).fill({ color: HEX.brass });
    }
    bladeGroup.addChild(bladeG);
    this.bladeBaseY = restY - 12;
    bladeGroup.position.set(0, this.bladeBaseY - this.armProgress * 22);
    this.bladeGroup = bladeGroup;
    this.view.addChild(bladeGroup);

    // 4. Center Blood-Ink Multiplier & Lost Digits readout (below blade travel path)
    this.view.addChild(
      makeText(
        `BLOOD INK ×${hands.bloodInkMult.toFixed(2)}  ·  DIGITS LOST: ${hands.totalFingersLost}/10`,
        {
          fontSize: 10.5,
          fontWeight: 'bold',
          letterSpacing: 1,
          fill: hands.totalFingersLost > 0 ? HEX.censorRed : HEX.brassLight,
        },
        centerX,
        restY + restH - 42,
      ),
    );

    const statusLine =
      hands.penalties.activePenalties.length > 0
        ? hands.penalties.activePenalties.map((p) => p.label).join(' · ')
        : armed
          ? 'GUILLOTINE ARMED — PROOF CHECK IN JEOPARDY'
          : 'GUILLOTINE CLAMP — STANDBY';
    this.view.addChild(
      makeText(
        statusLine,
        {
          fontSize: 9.5,
          fill:
            hands.penalties.activePenalties.length > 0 || armed
              ? HEX.amber
              : HEX.newsprintDim,
          wordWrap: true,
          wordWrapWidth: Math.max(200, restW - 500),
          align: 'center',
        },
        centerX,
        restY + restH - 22,
      ),
    );

    // 5. Left Hand (Workbench Hand) — resting on left clamp
    const leftGroup = new Container();
    this.leftBaseX = restX + 26;
    this.leftBaseY = restY + 6;
    leftGroup.position.set(this.leftBaseX, this.leftBaseY);
    this.drawHand(leftGroup, hands.leftDigitStatuses, 'left', false);
    this.leftHandGroup = leftGroup;
    this.view.addChild(leftGroup);

    // 6. Right Hand (Lever Hand) — gripping right side / trembling under drag
    const rightGroup = new Container();
    this.rightBaseX = restX + restW - 224;
    this.rightBaseY = restY + 6;
    rightGroup.position.set(this.rightBaseX, this.rightBaseY);
    this.drawHand(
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

    // 8. Ink / Blood droplet burst layer
    const drops = new Graphics();
    this.dropletGraphics = drops;
    this.view.addChild(drops);
  }

  private drawClampJaws(closedAmount: number): void {
    if (!this.clampJaws) return;
    const { restX, restY, restW, restH, centerX } = this.layout;
    const g = this.clampJaws;
    g.clear();
    const spread = (1 - closedAmount) * 16;
    const jawY = restY + restH * 0.48;
    // Left jaw bar
    g.roundRect(restX + 12, jawY - spread * 0.5, 218, 8, 2)
      .fill({ color: HEX.brassDark })
      .stroke({ color: closedAmount > 0.2 ? HEX.censorRed : HEX.brass, width: 1 });
    // Right jaw bar
    g.roundRect(restX + restW - 230, jawY - spread * 0.5, 218, 8, 2)
      .fill({ color: HEX.brassDark })
      .stroke({ color: closedAmount > 0.2 ? HEX.censorRed : HEX.brass, width: 1 });
    // Center anvil notch
    g.rect(centerX - 110, restY + restH - 8, 220, 6).fill({ color: HEX.brassDark });
  }

  private drawHand(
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
    const heights = side === 'left' ? [26, 38, 44, 40, 29] : [29, 40, 44, 38, 26];
    const spacing = 36;
    const palmY = 66;
    const offsetY = retractedUnusable ? 18 : 0;

    // 1920s dark tweed sleeve cuff + brass cufflink exiting bottom edge
    g.roundRect(14, palmY + 18 + offsetY, 168, 34, 4)
      .fill({ color: HEX.ironMid })
      .stroke({ color: HEX.brassDark, width: 1.5 });
    // Shirt cuff strip
    g.rect(24, palmY + 12 + offsetY, 148, 8).fill({
      color: HEX.newsprintDim,
      alpha: 0.72,
    });
    // Brass cufflink
    g.circle(side === 'left' ? 36 : 160, palmY + 28 + offsetY, 4.5)
      .fill({ color: HEX.brass })
      .stroke({ color: HEX.amber, width: 1 });

    // Shaded palm
    g.roundRect(10, palmY - 2 + offsetY, 178, 24, 9)
      .fill({ color: retractedUnusable ? HEX.newsprintDim : HEX.newsprint, alpha: retractedUnusable ? 0.42 : 0.76 })
      .stroke({ color: HEX.brassDark, width: 1.5 });

    // Individual digits driven strictly by `HandState`
    statuses.forEach((status, i) => {
      const fx = 16 + i * spacing;
      const fullH = heights[i];

      if (status === 'intact') {
        // Newsprint-ivory inked finger
        g.roundRect(fx, palmY - fullH + offsetY, 22, fullH + 4, 8)
          .fill({ color: HEX.newsprint, alpha: retractedUnusable ? 0.48 : 0.85 })
          .stroke({ color: HEX.brass, width: 1.4 });
        // Ink smudge at fingertip
        g.roundRect(fx + 3, palmY - fullH + 2 + offsetY, 16, 8, 4).fill({
          color: HEX.charcoal,
          alpha: 0.55,
        });
        // Knuckle crease
        g.moveTo(fx + 4, palmY - fullH * 0.46 + offsetY)
          .lineTo(fx + 18, palmY - fullH * 0.46 + offsetY)
          .stroke({ color: HEX.brassDark, width: 1 });
      } else if (status === 'bandaged_stub') {
        const stubH = Math.round(fullH * 0.42);
        // Wrapped gauze stump
        g.roundRect(fx, palmY - stubH + offsetY, 22, stubH + 5, 5)
          .fill({ color: HEX.newsprintDim })
          .stroke({ color: HEX.censorRed, width: 1.8 });
        // Crossed bandage wraps
        g.rect(fx + 1, palmY - stubH + 4 + offsetY, 20, 4).fill({
          color: HEX.censorRed,
          alpha: 0.9,
        });
        g.moveTo(fx + 2, palmY - stubH + 10 + offsetY)
          .lineTo(fx + 20, palmY - stubH + 14 + offsetY)
          .stroke({ color: HEX.newsprint, width: 1.2 });
      } else {
        // Riveted Brass Splint prosthetic
        g.roundRect(fx + 3, palmY - fullH + offsetY, 16, fullH + 4, 3)
          .fill({ color: HEX.brass })
          .stroke({ color: HEX.amber, width: 1.5 });
        // Knuckle hinge pins
        g.circle(fx + 11, palmY - fullH * 0.35 + offsetY, 3).fill({
          color: HEX.ironDark,
        });
        g.circle(fx + 11, palmY - fullH * 0.72 + offsetY, 2.5).fill({
          color: HEX.ironDark,
        });
        g.rect(fx + 5, palmY - fullH + 3 + offsetY, 12, 3).fill({
          color: HEX.brassLight,
          alpha: 0.65,
        });
      }
    });

    target.addChild(g);

    target.addChild(
      makeText(
        side === 'left'
          ? 'LEFT HAND · WORKBENCH'
          : retractedUnusable
            ? 'RIGHT LOST · LEFT GRIP'
            : 'RIGHT HAND · LEVER',
        {
          fontSize: 9.5,
          fontWeight: 'bold',
          letterSpacing: 1,
          fill: retractedUnusable ? HEX.censorRed : HEX.brassLight,
        },
        99,
        6,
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
      ? this.leftBaseX + 98
      : this.rightBaseX + 98;
    const baseY = this.rightBaseY + 34;
    for (let i = 0; i < 8; i += 1) {
      const ang = (i / 8) * Math.PI * 2;
      this.droplets.push({
        x: baseX,
        y: baseY,
        vx: Math.cos(ang) * 95,
        vy: Math.sin(ang) * 75 - 40,
        radius: 2.1,
        alpha: 0.92,
        color: HEX.amber,
      });
    }
  }

  /** Plays the 0.85s Guillotine Clamp choice/chop sequence and calls `onImpact` at blade strike. */
  public triggerChop(hand: HandSide, onImpact: () => void): void {
    if (this.chopActive) return;
    this.chopActive = true;
    this.chopTimer = 0;
    this.chopTargetHand = hand;
    this.chopImpactFired = false;
    this.chopOnImpact = onImpact;
  }

  private spawnDroplets(hand: HandSide): void {
    const baseX =
      hand === 'left' ? this.layout.restX + 124 : this.layout.restX + this.layout.restW - 124;
    const baseY = this.layout.restY + 56;
    const count = this.reducedFlashing ? 6 : 16;
    let seed = 0x7a31 + hand.length * 19;
    const next = (): number => {
      seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
      return seed / 0xffffffff;
    };
    for (let i = 0; i < count; i += 1) {
      this.droplets.push({
        x: baseX + (next() - 0.5) * 64,
        y: baseY + (next() - 0.5) * 14,
        vx: (next() - 0.5) * 150,
        vy: -70 - next() * 115,
        radius: 2 + next() * 4.2,
        alpha: 0.95,
        color: this.reducedFlashing ? HEX.censorRedDark : HEX.censorRed,
      });
    }
  }

  public tick(deltaSec: number): void {
    this.clock += deltaSec;

    // Smoothly arm/unarm blade height
    const armTarget = this.armed ? 1 : 0;
    this.armProgress += (armTarget - this.armProgress) * Math.min(1, deltaSec * 6);

    let bladeOffsetY = -this.armProgress * 22;
    let clampClosed = 0;

    if (this.chopActive) {
      this.chopTimer += deltaSec;
      if (this.chopTimer < 0.08) {
        // Phase 1: Clamp shuts over selected hand
        clampClosed = this.chopTimer / 0.08;
        bladeOffsetY = -30;
      } else if (this.chopTimer < 0.16) {
        // Phase 2: Blade slams down fast
        clampClosed = 1;
        const p = (this.chopTimer - 0.08) / 0.08;
        bladeOffsetY = -30 + p * 82;
      } else if (this.chopTimer < 0.34) {
        // Impact strike frame
        clampClosed = 1;
        bladeOffsetY = 52;
        if (!this.chopImpactFired) {
          this.chopImpactFired = true;
          this.spawnDroplets(this.chopTargetHand);
          const cb = this.chopOnImpact;
          this.chopOnImpact = null;
          cb?.();
        }
      } else if (this.chopTimer < 0.85) {
        // Phase 3: Blade retracts and jaws unlock
        const p = (this.chopTimer - 0.34) / 0.51;
        clampClosed = 1 - p;
        bladeOffsetY = 52 * (1 - p) - this.armProgress * 22 * p;
      } else {
        this.chopActive = false;
        this.chopTimer = 0;
        clampClosed = 0;
      }
      this.drawClampJaws(clampClosed);
    } else if (this.armed && !this.reducedFlashing) {
      // Subtle high-tension blade hum vibration while armed
      bladeOffsetY += Math.sin(this.clock * 38) * 1.1;
    }

    if (this.bladeGroup) {
      this.bladeGroup.y = this.bladeBaseY + bladeOffsetY;
    }

    // Right-hand lever pull motion + drag tremble + jam double-buck recoil
    const drag = this.handsState?.penalties.leverDragFactor ?? 1;
    const rightUnusable = Boolean(this.handsState?.penalties.rightHandUnusable);
    if (this.jamRecoilTimer > 0) {
      this.jamRecoilTimer = Math.max(0, this.jamRecoilTimer - deltaSec);
    }
    const jamBuck =
      this.jamRecoilTimer > 0 && !this.reducedFlashing
        ? Math.sin(this.jamRecoilTimer * 44) * 7
        : 0;

    if (this.rightHandGroup && this.handsState) {
      const tremor =
        drag > 1.05 && !this.reducedFlashing && this.leverThrow > 0.02
          ? Math.sin(this.clock * 54) * (drag - 1) * 4.5
          : 0;
      this.rightHandGroup.x = this.rightBaseX + tremor + (rightUnusable ? 0 : jamBuck);
      this.rightHandGroup.y = this.rightBaseY + (rightUnusable ? 0 : this.leverThrow * 16);
    }

    // Left-hand reach across toward lever when Right Hand is lost (0 effective fingers), plus chop recoil
    if (this.leftHandGroup) {
      const chopShake =
        this.chopActive &&
        this.chopTargetHand === 'left' &&
        this.chopTimer > 0.08 &&
        this.chopTimer < 0.34 &&
        !this.reducedFlashing
          ? Math.sin(this.clock * 70) * 3
          : 0;
      const reachDistance = rightUnusable
        ? this.leverThrow * Math.min(260, (this.layout.restW - 260) * 0.48)
        : 0;
      this.leftHandGroup.x = this.leftBaseX + reachDistance + (rightUnusable ? jamBuck : 0);
      this.leftHandGroup.y = this.leftBaseY + (chopShake > 0 ? chopShake : 0);
    }

    // Radial amber/red strain lines around gripping hand under heavy drag or jam
    if (this.strainGraphics) {
      const sg = this.strainGraphics;
      sg.clear();
      const showStrain =
        (drag > 1.05 && this.leverThrow > 0.02) || this.jamRecoilTimer > 0;
      if (showStrain && this.handsState) {
        const hx = rightUnusable ? this.leftBaseX + 98 : this.rightBaseX + 98;
        const hy = this.rightBaseY + 42;
        const col = rightUnusable || this.jamRecoilTimer > 0 ? HEX.censorRed : HEX.amber;
        if (this.reducedFlashing) {
          sg.roundRect(hx - 62, hy - 34, 124, 68, 4).stroke({ color: col, width: 2, alpha: 0.7 });
        } else {
          const pulse = 0.6 + Math.sin(this.clock * 32) * 0.35;
          for (let i = 0; i < 6; i += 1) {
            const ang = -Math.PI * 0.88 + (i / 5) * Math.PI * 0.76;
            const r1 = 52;
            const r2 = 66 + (drag - 1) * 14;
            sg.moveTo(hx + Math.cos(ang) * r1, hy + Math.sin(ang) * r1)
              .lineTo(hx + Math.cos(ang) * r2, hy + Math.sin(ang) * r2)
              .stroke({ color: col, width: 2.2, alpha: pulse });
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
