import { Container, Graphics, Text } from 'pixi.js';
import {
  PRESS_COLS,
  PRESS_ROWS,
  type CensorDecree,
  type DeadpressEngine,
  type EditorLineEvent,
  type FingerStatus,
  type GameState,
  type HandSide,
  type LivingSlugInstance,
  type PressCol,
  type PullResult,
  type QuotaRevealEvent,
} from '../contracts';
import { FONT_STACK, HEX } from '../ui/palette';
import { FirstPersonHands } from './FirstPersonHands';
import { PressAnimator } from './PressAnimator';
import {
  drawBrassPanel,
  makeBrassButton,
  makeText,
  type BunkerWallScene,
  type StageJuiceHooks,
} from './wallUtils';

const ROMAN_COLS = ['I', 'II', 'III', 'IV', 'V'] as const;

const LINOTYPE_KEY_LABELS: readonly string[] = [
  'e', 't', 'a', 'o', 'i', 'n', 's', 'h', 'r', 'd', 'l', 'u', 'c', 'm', 'f',
  'w', 'y', 'p', 'v', 'b', 'g', 'k', 'q', 'j', 'x', 'z', 'E', 'T', 'A', 'O',
  'I', 'N', 'S', 'H', 'R', 'D', 'L', 'U', 'C', 'M', 'F', 'W', 'Y', 'P', 'V',
  'B', 'G', 'K', 'Q', 'J', 'X', 'Z', '1', '2', '3', '4', '5', '6', '7', '8',
  '9', '0', '§', '&', '†', '‡', '❦', '✦', '⁂', '☞', '↯', '—', ';', ':', ',',
  '.', '!', '?', '(', ')', '“', '”', '*', '¶', 'fi', 'fl', 'ff', '—', '-', '■',
];

interface DustMote {
  x: number;
  y: number;
  speedY: number;
  driftX: number;
  radius: number;
  alpha: number;
  phase: number;
}

interface FurnaceEmber {
  x: number;
  y: number;
  vx: number;
  vy: number;
  r: number;
  life: number;
  maxLife: number;
}

interface SteamPuff {
  x: number;
  y: number;
  vx: number;
  vy: number;
  r: number;
  life: number;
  maxLife: number;
}

interface SlugEjectAnim {
  active: boolean;
  timer: number;
  duration: number;
  scored: boolean;
  label: string;
}

function lerpColor(a: number, b: number, t: number): number {
  const k = Math.max(0, Math.min(1, t));
  const ar = (a >> 16) & 0xff;
  const ag = (a >> 8) & 0xff;
  const ab = a & 0xff;
  const br = (b >> 16) & 0xff;
  const bg = (b >> 8) & 0xff;
  const bb = b & 0xff;
  return (
    (Math.round(ar + (br - ar) * k) << 16) |
    (Math.round(ag + (bg - ag) * k) << 8) |
    Math.round(ab + (bb - ab) * k)
  );
}

/**
 * Wall 1 — 1920s Linotype Operator Cockpit.
 *
 * Seated directly at a rigged Brass Linotype typesetting machine:
 * - Slanted brass matrix magazine fan framing the 5×3 matrix drop channels
 * - Giant high-contrast amber-on-black Quota Register bolted across the magazine brow
 * - Glowing orange Molten Lead Pot on the left shoulder (single warm light source)
 * - Right-shoulder Cast-Iron Casting Lever on a curved notched quadrant + giant Pulls drum
 * - Galley ejection chute sliding out hot cast lead slugs with steam & hiss SFX
 * - 90-key Linotype keyboard (black / slate-blue / aged ivory) with 5 big worn HOLD keys
 * - Big weathered ink-stained hands & center Guillotine Clamp with giant Fingers plate
 */
export class Wall1PressScene implements BunkerWallScene {
  public readonly view = new Container();
  private readonly staticLayer = new Container();
  private readonly atmosphereLayer = new Container();
  private readonly slugOverlayLayer = new Container();
  private readonly galleyLayer = new Container();
  private readonly modalLayer = new Container();
  private readonly slugTooltipLayer = new Container();
  private readonly toastLayer = new Container();
  private readonly engine: DeadpressEngine;
  private readonly juice: StageJuiceHooks;
  private readonly pressAnimator: PressAnimator;
  private readonly hands: FirstPersonHands;
  private readonly onPullVisualSettled?: () => void;
  private readonly onViewHeadline?: () => void;
  private readonly unsubscribeEngine: () => void;
  private readonly unsubscribeJam?: () => void;

  private lastState: GameState | null = null;
  private lastWidth = 1440;
  private lastHeight = 900;
  private lastUiScale = 0.78;

  private reactionGroup: Container | null = null;
  private reactionText = '';
  private reactionTone: EditorLineEvent['tone'] = 'neutral';
  private reactionTimer = 0;

  private quotaRevealGroup: Container | null = null;
  private quotaRevealData: QuotaRevealEvent | null = null;
  private quotaRevealTimer = 0;

  private holdRefusalGroup: Container | null = null;
  private holdRefusalText = '';
  private holdRefusalTimer = 0;
  private holdRailPos = { x: 0, y: 0, w: 0 };

  private decreeStampGroup: Container | null = null;
  private decreeStampData: CensorDecree | null = null;
  private decreeStampTimer = 0;
  private lastDecreeStampKey = '';
  private lastMagBottom = 0;

  private pinnedSlugTooltipId: string | null = null;

  private leverArmPivot: Container | null = null;
  private leverPullAnim = 0;
  private pullQueued = false;
  private queuedLamp: Graphics | null = null;
  private queuedText: Text | null = null;
  private queuedLampPos = { x: 0, y: 0, w: 0, h: 24 };

  private gaugeHeroText: Text | null = null;
  private gaugeDueTag: Text | null = null;
  private gaugeUnbankedText: Text | null = null;
  private gaugeCycleTag: Text | null = null;
  private gaugeFill: Graphics | null = null;
  private gaugeBarRect = { x: 0, y: 0, w: 0, h: 0 };
  private gaugeTextAnchor = { x: 0, y: 0, rightLimitX: 0 };
  private rollingBonusImpressions = 0;
  private guillotineChoiceAnnounced = false;
  private baseBankedBeforePull = 0;

  private voidGlintGraphics: Graphics | null = null;
  private voidGlintAnchor = { x: 0, y: 0, armed: false };
  private dustGraphics: Graphics | null = null;
  private dustMotes: DustMote[] = [];

  private potCenter = { x: 0, y: 0, r: 44 };
  private potGlowGraphics: Graphics | null = null;
  private potEmberGraphics: Graphics | null = null;
  private potEmbers: FurnaceEmber[] = [];
  private potSeed = 0x51a7f3;

  private galleyRect = { x: 0, y: 0, w: 0, h: 0 };
  private slugGraphics: Graphics | null = null;
  private slugLabelText: Text | null = null;
  private steamGraphics: Graphics | null = null;
  private steamParticles: SteamPuff[] = [];
  private slugAnim: SlugEjectAnim = {
    active: false,
    timer: 0,
    duration: 1.85,
    scored: false,
    label: '',
  };

  private atmosClock = 0;
  private reducedFlashing = false;

  public constructor(
    engine: DeadpressEngine,
    juice: StageJuiceHooks,
    options?: {
      onPullVisualSettled?: () => void;
      onViewHeadline?: () => void;
    },
  ) {
    this.engine = engine;
    this.juice = juice;
    this.onPullVisualSettled = options?.onPullVisualSettled;
    this.onViewHeadline = options?.onViewHeadline;

    this.pressAnimator = new PressAnimator(
      juice,
      (rollingDelta) => {
        this.rollingBonusImpressions = rollingDelta;
        this.refreshGaugeLive();
      },
      () => {
        this.rollingBonusImpressions = 0;
        if (this.lastState) {
          this.rebuild(this.lastState, this.lastWidth, this.lastHeight);
        }
        if (this.pullQueued) {
          this.pullQueued = false;
          const latest = this.engine.getState();
          if (
            latest.phase === 'press_active' &&
            latest.cycle.pullsRemaining > 0 &&
            !this.hands.isChopping() &&
            !this.pressAnimator.isBusy()
          ) {
            this.requestPull();
            return;
          }
        }
        this.onPullVisualSettled?.();
      },
      (pull) => this.triggerSlugEjection(pull),
    );
    this.hands = new FirstPersonHands();

    this.view.addChild(this.staticLayer);
    this.view.addChild(this.atmosphereLayer);
    this.view.addChild(this.pressAnimator.view);
    this.view.addChild(this.slugOverlayLayer);
    this.view.addChild(this.galleyLayer);
    this.view.addChild(this.hands.view);
    this.view.addChild(this.modalLayer);
    this.view.addChild(this.slugTooltipLayer);
    this.view.addChild(this.toastLayer);

    this.unsubscribeEngine = this.engine.subscribe({
      onCensorDecreeIssued: (decree) => this.showDecreeStamp(decree),
    });
    this.unsubscribeJam = this.engine.subscribeJam?.({
      onCensorDecreeIssued: (decree) => this.showDecreeStamp(decree),
    });
  }

  private getUiScale(width: number, height: number): number {
    return Math.max(0.68, Math.min(1.08, Math.min(width / 1920, height / 1080)));
  }

  private scaleFont(px1080: number, scale = this.lastUiScale): number {
    return Math.max(12, Math.round(px1080 * scale));
  }

  private nextPotRand(): number {
    this.potSeed = (Math.imul(this.potSeed, 1664525) + 1013904223) >>> 0;
    return this.potSeed / 0xffffffff;
  }

  public isBusy(): boolean {
    return this.pressAnimator.isBusy() || this.hands.isChopping();
  }

  /** Shows a brief stamped Chief Editor reaction banner along top-center (never over Quota Register). */
  public showEditorReaction(event: EditorLineEvent): void {
    this.reactionText = event.text;
    this.reactionTone = event.tone;
    this.reactionTimer = 4.2;
    this.juice.audio.playTickerClick();
    this.renderReactionBanner();
  }

  /** Flashes a bold clamp-limit refusal stamp directly above the 5 HOLD keys. */
  public showHoldRefusal(reason: string): void {
    this.holdRefusalText = reason;
    this.holdRefusalTimer = 2.6;
    this.juice.audio.playLeverJam();
    this.juice.triggerCameraJolt(4);
    this.renderHoldRefusalBanner();
  }

  /** Displays the dramatic Edition Quota escalation banner near the magazine brow. */
  public showQuotaReveal(reveal: QuotaRevealEvent): void {
    this.quotaRevealData = reveal;
    this.quotaRevealTimer = 4.2;
    this.juice.audio.playInkStampHit();
    this.juice.triggerCameraJolt(5);
    this.renderQuotaRevealBanner();
  }

  /** Flashes a crimson-and-brass Censor Decree stamp banner near the crown. */
  public showDecreeStamp(decree: CensorDecree): void {
    const key = `${decree.id}:${decree.severity}:${decree.title}`;
    if (key === this.lastDecreeStampKey && this.decreeStampTimer > 2.8) {
      return;
    }
    this.lastDecreeStampKey = key;
    this.decreeStampData = decree;
    this.decreeStampTimer = 4.0;
    this.juice.triggerCameraJolt(6);
    this.renderDecreeStampBanner();
  }

  private renderDecreeStampBanner(): void {
    if (this.decreeStampGroup) {
      this.decreeStampGroup.destroy({ children: true });
      this.decreeStampGroup = null;
    }
    if (!this.decreeStampData || this.decreeStampTimer <= 0) return;

    const d = this.decreeStampData;
    const grp = new Container();
    const isCompact = this.lastWidth <= 1400;
    const fontSize = isCompact ? 10 : Math.max(11.5, Math.round(13.5 * this.lastUiScale));
    const sev = d.severity.toUpperCase();
    const fullRaw = `CENSOR DECREE [${sev}]: ${d.title.toUpperCase()}${d.penaltyTag ? ` -- ${d.penaltyTag}` : ''}`;
    const shortRaw = `DECREE [${sev}]: ${d.title.toUpperCase()}${d.penaltyTag ? ` -- ${d.penaltyTag}` : ''}`;
    const maxW = isCompact
      ? Math.max(320, Math.min(460, this.lastWidth - 820))
      : Math.max(460, Math.min(760, Math.round(this.lastWidth * 0.44)));

    const probe = makeText(
      isCompact ? shortRaw : fullRaw,
      {
        fontFamily: FONT_STACK.serif,
        fontSize,
        fontWeight: 'bold',
        letterSpacing: isCompact ? 0.5 : 0.9,
        fill: d.severity === 'lethal' ? HEX.newsprint : HEX.lampHot,
      },
      0,
      0,
    );
    if (probe.width > maxW - 24) {
      const compactTitle = d.title
        .replace(/\s+(DIRECTIVE|ORDER|EDICT|LAW|DECREE|MANDATE|PROTOCOL)$/i, '')
        .toUpperCase();
      probe.text = `DECREE [${sev}]: ${compactTitle}${d.penaltyTag ? ` -- ${d.penaltyTag}` : ''}`;
    }
    if (probe.width > maxW - 24) {
      const label = probe.text;
      const ratio = (maxW - 28) / Math.max(1, probe.width);
      const cut = Math.max(18, Math.floor(label.length * ratio) - 3);
      probe.text = `${label.slice(0, cut).trimEnd()}...`;
    }

    const w = Math.min(maxW, Math.max(260, Math.ceil(probe.width + 28)));
    const h = isCompact ? 26 : Math.max(28, Math.round(30 * this.lastUiScale));
    const x = Math.round(this.lastWidth * 0.5 - w / 2);
    const stackedBelowQuota = this.reactionTimer > 0 || this.quotaRevealTimer > 0;
    const y = stackedBelowQuota
      ? (this.lastMagBottom > 0 ? this.lastMagBottom + 4 : 6)
      : 6;

    const bgColor = d.severity === 'advisory' ? HEX.ironDark : HEX.censorRedDark;
    const strokeColor = d.severity === 'lethal' ? HEX.censorRed : HEX.amber;

    const g = new Graphics();
    g.roundRect(x, y, w, h, 3)
      .fill({ color: bgColor, alpha: 1 })
      .stroke({ color: strokeColor, width: 2 });
    g.roundRect(x + 2, y + 2, w - 4, h - 4, 2).stroke({
      color: HEX.brass,
      width: 1,
      alpha: 0.6,
    });
    probe.position.set(x + w / 2, y + h / 2);
    grp.addChild(g, probe);
    this.decreeStampGroup = grp;
    this.toastLayer.addChild(grp);
  }

  /** Triggers the slow-mo Guillotine chop sequence via keyboard (`L` / `R`) or card click. */
  public chooseGuillotineHandShortcut(hand: HandSide): void {
    const state = this.engine.getState();
    if (
      state.phase !== 'guillotine_choice' ||
      state.cycle.pendingGuillotineChops <= 0 ||
      this.hands.isChopping() ||
      this.pressAnimator.isBusy()
    ) {
      return;
    }
    const available = hand === 'left' ? state.hands.leftFingers : state.hands.rightFingers;
    if (available <= 0) return;

    this.modalLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.juice.audio.playGuillotineClampLock();
    this.juice.setCameraPitchOffset(22);
    this.hands.triggerChop(
      hand,
      () => {
        this.juice.audio.playGuillotineImpact();
        this.juice.triggerRedFlash(0.95);
        this.juice.triggerCameraJolt(18);
        this.engine.chooseGuillotineHand(hand);
      },
      () => {
        if (this.lastState) {
          this.rebuild(this.lastState, this.lastWidth, this.lastHeight);
        }
      },
    );
  }

  private renderReactionBanner(): void {
    if (this.reactionGroup) {
      this.reactionGroup.destroy({ children: true });
      this.reactionGroup = null;
    }
    if (!this.reactionText || this.reactionTimer <= 0) return;

    const grp = new Container();
    const fontSize = this.scaleFont(15);
    const clipped =
      this.reactionText.length > 74
        ? `${this.reactionText.slice(0, 71)}…`
        : this.reactionText;
    const maxW = Math.max(320, Math.round(this.lastWidth * 0.52));
    const w = Math.min(maxW, Math.max(280, Math.round(clipped.length * fontSize * 0.62 + 86)));
    const h = Math.max(26, Math.round(30 * this.lastUiScale));
    const x = Math.round(this.lastWidth * 0.5 - w / 2);
    const y = 6;
    const isDanger = this.reactionTone === 'danger';
    const isWarm = this.reactionTone === 'triumph' || this.reactionTone === 'warning';
    const border = isDanger ? HEX.censorRed : isWarm ? HEX.lampHot : HEX.brass;
    const bg = isDanger ? HEX.censorRedDark : isWarm ? HEX.amberDim : HEX.ironDark;

    const g = new Graphics();
    g.roundRect(x, y, w, h, 3)
      .fill({ color: bg, alpha: 0.98 })
      .stroke({ color: border, width: 1.8 });
    grp.addChild(g);
    grp.addChild(
      makeText(
        `EDITOR: ${clipped}`,
        { fontSize, fontWeight: 'bold', letterSpacing: 0.5, fill: HEX.newsprint },
        x + w / 2,
        y + h / 2,
      ),
    );
    this.reactionGroup = grp;
    this.toastLayer.addChild(grp);
  }

  private renderQuotaRevealBanner(): void {
    if (this.quotaRevealGroup) {
      this.quotaRevealGroup.destroy({ children: true });
      this.quotaRevealGroup = null;
    }
    if (!this.quotaRevealData || this.quotaRevealTimer <= 0) return;

    const r = this.quotaRevealData;
    const grp = new Container();
    const isCompact = this.lastWidth <= 1400;
    const fontSize = isCompact ? 11 : Math.max(12, Math.round(15 * this.lastUiScale));
    const text = `QUOTA RAISED: ${r.oldQuota} -> ${r.newQuota} (+${r.jump})`;
    const maxW = isCompact
      ? Math.max(300, Math.min(460, this.lastWidth - 820))
      : Math.max(380, Math.min(620, Math.round(this.lastWidth * 0.42)));
    const w = Math.min(maxW, Math.max(280, Math.round(text.length * fontSize * 0.66 + 44)));
    const h = isCompact ? 26 : Math.max(28, Math.round(32 * this.lastUiScale));
    const x = Math.round(this.lastWidth * 0.5 - w / 2);
    const stackedBelowQuota = this.reactionTimer > 0;
    const y = stackedBelowQuota
      ? (this.lastMagBottom > 0 ? this.lastMagBottom + 4 : 6)
      : 6;

    const g = new Graphics();
    g.roundRect(x, y, w, h, 3)
      .fill({ color: HEX.censorRedDark, alpha: 1 })
      .stroke({ color: HEX.lampHot, width: 2.2 });
    grp.addChild(g);
    grp.addChild(
      makeText(
        text,
        {
          fontFamily: FONT_STACK.serif,
          fontSize,
          fontWeight: 'bold',
          letterSpacing: 1,
          fill: HEX.lampHot,
        },
        x + w / 2,
        y + h / 2,
      ),
    );
    this.quotaRevealGroup = grp;
    this.toastLayer.addChild(grp);
  }

  private renderHoldRefusalBanner(): void {
    if (this.holdRefusalGroup) {
      this.holdRefusalGroup.destroy({ children: true });
      this.holdRefusalGroup = null;
    }
    if (!this.holdRefusalText || this.holdRefusalTimer <= 0) return;

    const grp = new Container();
    const fontSize = this.scaleFont(18);
    const text = this.holdRefusalText.toUpperCase();
    const w = Math.min(Math.max(300, this.holdRailPos.w), Math.round(text.length * fontSize * 0.72 + 54));
    const h = Math.max(30, Math.round(36 * this.lastUiScale));
    const x = Math.round(this.holdRailPos.x + (this.holdRailPos.w - w) / 2);
    const y = Math.max(48, this.holdRailPos.y - h - 8);

    const g = new Graphics();
    g.roundRect(x, y, w, h, 3)
      .fill({ color: HEX.censorRedDark, alpha: 0.98 })
      .stroke({ color: HEX.censorRed, width: 2.2 });
    grp.addChild(g);
    grp.addChild(
      makeText(
        text,
        { fontSize, fontWeight: 'bold', letterSpacing: 1.2, fill: HEX.lampHot },
        x + w / 2,
        y + h / 2,
      ),
    );
    this.holdRefusalGroup = grp;
    this.toastLayer.addChild(grp);
  }

  private triggerSlugEjection(pull: PullResult): void {
    const scored = pull.totalImpressions > 0 && !pull.triggeredBlackout;
    this.juice.audio.playSlugEjectHiss(scored);
    this.slugAnim = {
      active: true,
      timer: 0,
      duration: 1.85,
      scored,
      label: pull.triggeredBlackout
        ? 'BLACKOUT'
        : scored
          ? `+${pull.totalImpressions} IMP`
          : 'BLANK SLUG',
    };
    const count = this.reducedFlashing ? 5 : 14;
    const baseX = this.galleyRect.x + Math.max(24, this.galleyRect.w * 0.14);
    const baseY = this.galleyRect.y + this.galleyRect.h * 0.5;
    for (let i = 0; i < count; i += 1) {
      this.steamParticles.push({
        x: baseX + this.nextPotRand() * Math.max(40, this.galleyRect.w * 0.3),
        y: baseY + (this.nextPotRand() - 0.5) * 8,
        vx: 14 + this.nextPotRand() * 44,
        vy: -36 - this.nextPotRand() * 58,
        r: 5 + this.nextPotRand() * 11,
        life: 0,
        maxLife: 0.8 + this.nextPotRand() * 0.85,
      });
    }
    this.drawSlugAndSteam();
  }

  /** Safe entry point for Spacebar / Casting Lever click honoring animation phase & input queue. */
  public requestPull(): void {
    if (this.hands.isChopping()) return;
    const state = this.engine.getState();
    if (state.phase !== 'press_active') {
      this.pullQueued = false;
      this.refreshQueuedIndicator();
      return;
    }

    if (this.pressAnimator.isBusy()) {
      if (state.cycle.pullsRemaining <= 0) {
        if (this.pressAnimator.getPhase() === 'final_hold') {
          this.pressAnimator.fastForwardHold();
        } else {
          this.juice.audio.playBreakerSnap();
        }
        return;
      }
      if (this.pressAnimator.getPhase() === 'final_hold') {
        this.pullQueued = false;
        this.pressAnimator.fastForwardHold();
        this.baseBankedBeforePull =
          state.cycle.bankedImpressions + state.cycle.unbankedImpressions;
        this.engine.pullLever();
        return;
      }
      this.pullQueued = true;
      this.juice.audio.playBreakerSnap();
      this.refreshQueuedIndicator();
      return;
    }

    if (state.cycle.pullsRemaining <= 0) {
      this.pullQueued = false;
      this.refreshQueuedIndicator();
      return;
    }

    this.pullQueued = false;
    this.refreshQueuedIndicator();
    this.baseBankedBeforePull =
      state.cycle.bankedImpressions + state.cycle.unbankedImpressions;
    this.engine.pullLever();
  }

  public update(state: GameState, width: number, height: number): void {
    if (
      state.phase !== 'press_active' ||
      state.cycle.pullsRemaining <= 0 ||
      state.pullHistoryCount === 0
    ) {
      this.pullQueued = false;
    }
    if (
      (!state.lastPull || state.pullHistoryCount === 0) &&
      this.pressAnimator.getLastPullIndex() > 0
    ) {
      this.pressAnimator.reset();
      this.slugAnim.active = false;
      this.steamParticles = [];
    }
    if (state.pullHistoryCount === 0 && state.hands.totalFingersLost === 0) {
      this.hands.resetStains();
    }
    const prevPullIndex = this.pressAnimator.getLastPullIndex();
    const newPull = state.lastPull;
    const isFreshPull = Boolean(newPull && newPull.pullIndex > prevPullIndex);

    this.lastState = state;
    this.lastWidth = width;
    this.lastHeight = height;
    this.lastUiScale = this.getUiScale(width, height);
    this.reducedFlashing = state.settings.reducedFlashing;

    this.rebuild(state, width, height, isFreshPull);

    if (isFreshPull && newPull) {
      this.leverPullAnim = 1.0;
      if (newPull.leverJammed) {
        this.hands.triggerJamRecoil();
      }
      const maniculeVal = this.engine.getJamSnapshot?.().maniculeValue;
      this.pressAnimator.startPull(newPull, state, maniculeVal);
    }
  }

  private ensureDustMotes(width: number, height: number): void {
    if (this.dustMotes.length === 18) return;
    let seed = 0x1924c7;
    const next = (): number => {
      seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
      return seed / 0xffffffff;
    };
    this.dustMotes = [];
    for (let i = 0; i < 18; i += 1) {
      this.dustMotes.push({
        x: width * (0.14 + next() * 0.68),
        y: height * (0.06 + next() * 0.72),
        speedY: 4 + next() * 9,
        driftX: (next() - 0.5) * 6,
        radius: 0.9 + next() * 1.5,
        alpha: 0.14 + next() * 0.24,
        phase: next() * Math.PI * 2,
      });
    }
  }

  private drawDarkBunkerVoid(
    width: number,
    height: number,
    cabinetX: number,
    magY: number,
    cabinetW: number,
    bodyY: number,
    bodyH: number,
    potX: number,
    potY: number,
    armed: boolean,
  ): void {
    const g = new Graphics();
    // Infinite true-black void
    g.rect(0, 0, width, height).fill({ color: HEX.trueBlack });

    // Overhead Linotype distributor bar & brass pneumatic pipes fading into black void
    const tubeXs = [cabinetX + cabinetW * 0.2, cabinetX + cabinetW * 0.8];
    for (const tx of tubeXs) {
      const steps = 5;
      for (let s = 0; s < steps; s += 1) {
        const yBottom = magY + 4 - s * (magY / steps);
        const segH = magY / steps + 2;
        const fade = Math.max(0, 0.36 - s * 0.085);
        if (fade <= 0.01) continue;
        g.rect(tx - 16, yBottom - segH, 32, segH).fill({ color: HEX.brassDark, alpha: fade });
        g.rect(tx - 5, yBottom - segH, 7, segH).fill({ color: HEX.amber, alpha: fade * 0.28 });
      }
    }

    // Warm furnace wash spilling rightward from the Molten Lead Pot across the machine
    const glowColor = armed ? HEX.censorRed : HEX.moltenOrange;
    g.ellipse(potX, potY, cabinetW * 0.38, bodyH * 0.82).fill({
      color: glowColor,
      alpha: 0.075,
    });
    g.ellipse(cabinetX + cabinetW * 0.44, bodyY + bodyH * 0.44, cabinetW * 0.62, bodyH * 0.72).fill({
      color: armed ? HEX.censorRed : HEX.amber,
      alpha: 0.045,
    });

    // Subtle cast shadow under the machine base onto keyboard deck
    g.ellipse(cabinetX + cabinetW * 0.5, bodyY + bodyH + 10, cabinetW * 0.56, 20).fill({
      color: HEX.trueBlack,
      alpha: 0.85,
    });

    this.staticLayer.addChild(g);

    // Atmosphere layer: faint Chief Editor transom glint in the dark + floating furnace dust motes
    this.atmosphereLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.voidGlintGraphics = new Graphics();
    this.voidGlintAnchor = { x: width * 0.5, y: Math.max(12, magY * 0.42), armed };
    this.atmosphereLayer.addChild(this.voidGlintGraphics);
    this.drawVoidGlint();

    this.potGlowGraphics = new Graphics();
    this.atmosphereLayer.addChild(this.potGlowGraphics);
    this.potEmberGraphics = new Graphics();
    this.atmosphereLayer.addChild(this.potEmberGraphics);

    this.ensureDustMotes(width, height);
    this.dustGraphics = new Graphics();
    this.atmosphereLayer.addChild(this.dustGraphics);
    this.drawDustMotes();
  }

  private drawVoidGlint(): void {
    const vg = this.voidGlintGraphics;
    if (!vg) return;
    vg.clear();
    const { x, y, armed } = this.voidGlintAnchor;
    const pulse = this.reducedFlashing ? 0.06 : 0.04 + Math.sin(this.atmosClock * 0.9) * 0.025;
    const tint = armed ? HEX.censorRed : HEX.amber;
    vg.rect(x - 66, y, 132, 1.5).fill({ color: tint, alpha: pulse * 0.65 });
    vg.rect(x - 16, y + 6, 10, 1.8).fill({ color: tint, alpha: pulse });
    vg.rect(x + 6, y + 6, 10, 1.8).fill({ color: tint, alpha: pulse });
  }

  private drawDustMotes(): void {
    const dg = this.dustGraphics;
    if (!dg) return;
    dg.clear();
    const tint = this.voidGlintAnchor.armed ? HEX.censorRed : HEX.moltenCore;
    for (const m of this.dustMotes) {
      dg.circle(m.x, m.y, m.radius).fill({ color: tint, alpha: m.alpha });
    }
  }

  /** Draws the iconic slanted brass Linotype matrix magazine fan framing the 5×3 reel chutes. */
  private drawMatrixMagazineCrown(
    state: GameState,
    cabinetX: number,
    magY: number,
    cabinetW: number,
    magH: number,
  ): void {
    const g = new Graphics();
    const fanHalfExtra = Math.round(cabinetW * 0.055);
    const topLeft = cabinetX - fanHalfExtra;
    const topRight = cabinetX + cabinetW + fanHalfExtra;
    const botLeft = cabinetX - 6;
    const botRight = cabinetX + cabinetW + 6;
    const magBottom = magY + magH;

    // Outer cast-iron magazine frame trapezoid
    g.poly([topLeft, magY, topRight, magY, botRight, magBottom, botLeft, magBottom])
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brassDark, width: 2.5 });

    // Brushed brass slanted magazine face
    g.poly([
      topLeft + 10,
      magY + 4,
      topRight - 10,
      magY + 4,
      botRight - 8,
      magBottom - 2,
      botLeft + 8,
      magBottom - 2,
    ]).fill({ color: HEX.ironPanel, alpha: 0.96 });

    // Fluted converging brass matrix channels fanning down into the 5 column chutes
    const channelCount = 25;
    for (let i = 0; i <= channelCount; i += 1) {
      const frac = i / channelCount;
      const xTop = topLeft + 16 + frac * (topRight - topLeft - 32);
      const xBot = botLeft + 24 + frac * (botRight - botLeft - 48);
      const isMajor = i % 5 === 0;
      g.moveTo(xTop, magY + 4)
        .lineTo(xBot, magBottom - 2)
        .stroke({
          color: isMajor ? HEX.brass : HEX.brassDark,
          width: isMajor ? 2 : 1.1,
          alpha: isMajor ? 0.65 : 0.38,
        });
    }

    // Left molten-pot rim reflection grazing the brass fan shoulder
    g.moveTo(topLeft + 2, magY + 4)
      .lineTo(botLeft + 2, magBottom - 2)
      .stroke({ color: HEX.moltenOrange, width: 3, alpha: 0.52 });

    // Top horizontal distributor cross-rail
    g.rect(topLeft - 4, magY - 2, topRight - topLeft + 8, 6)
      .fill({ color: HEX.brassDark })
      .stroke({ color: HEX.lampHot, width: 1, alpha: 0.45 });

    this.staticLayer.addChild(g);

    // Subtle brass stamp label on top lip above the giant Quota Register
    this.staticLayer.addChild(
      makeText(
        'LINOTYPE MATRIX MAGAZINE  ·  CHANNELS I – V',
        {
          fontSize: Math.max(10, Math.round(12 * this.lastUiScale)),
          fontWeight: 'bold',
          letterSpacing: 1.6,
          fill: HEX.brassLight,
        },
        cabinetX + cabinetW / 2,
        magY + Math.max(9, Math.round(magH * 0.11)),
      ),
    );

    // Bolt the GIANT QUOTA REGISTER across the front lower brow of the magazine
    const regW = cabinetW - 20;
    const regH = Math.round(magH * 0.74);
    const regX = cabinetX + 10;
    const regY = magBottom - regH - 2;
    this.drawQuotaRegister(state, regX, regY, regW, regH);
  }

  /** Giant amber-on-black diegetic Quota Register — largest readout on screen. */
  private drawQuotaRegister(
    state: GameState,
    x: number,
    y: number,
    w: number,
    h: number,
  ): void {
    const q = state.quota;
    const frame = new Graphics();
    // Heavy riveted brass bezel housing deep #000000 Nixie/enamel register
    frame
      .roundRect(x - 3, y - 3, w + 6, h + 6, 4)
      .fill({ color: HEX.brassDark })
      .stroke({ color: state.cycle.isOvertime ? HEX.censorRed : HEX.lampHot, width: 2.2 });
    frame
      .roundRect(x, y, w, h, 3)
      .fill({ color: HEX.trueBlack })
      .stroke({ color: HEX.brass, width: 1.2 });
    // Corner brass bolts
    for (const [bx, by] of [
      [x + 8, y + 8],
      [x + w - 8, y + 8],
      [x + 8, y + h - 8],
      [x + w - 8, y + h - 8],
    ]) {
      frame.circle(bx, by, 2.6).fill({ color: HEX.brassLight });
    }
    this.staticLayer.addChild(frame);

    const barH = Math.max(9, Math.round(14 * this.lastUiScale));
    const barX = x + 16;
    const barW = w - 32;
    const barY = y + h - barH - 6;
    this.gaugeBarRect = { x: barX, y: barY, w: barW, h: barH };

    const barBg = new Graphics();
    barBg
      .roundRect(barX, barY, barW, barH, 2)
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brassDark, width: 1.2 });
    this.staticLayer.addChild(barBg);

    const fill = new Graphics();
    this.gaugeFill = fill;
    this.staticLayer.addChild(fill);

    // Proof Check crimson marker pins (25% / 60% from engine quota data)
    const c1X = barX + Math.round(barW * q.proofCheckCycle1Ratio);
    const c2X = barX + Math.round(barW * q.proofCheckCycle2Ratio);
    const ticks = new Graphics();
    ticks.rect(c1X - 2, barY - 3, 4, barH + 6).fill({ color: HEX.censorRed });
    ticks.rect(c2X - 2, barY - 3, 4, barH + 6).fill({ color: HEX.censorRed });
    this.staticLayer.addChild(ticks);

    const textMidY = y + Math.round((barY - y) * 0.52);

    // Left tag: Edition & Cycle
    this.gaugeCycleTag = makeText(
      '',
      {
        fontSize: this.scaleFont(18),
        fontWeight: 'bold',
        letterSpacing: 1,
        fill: HEX.brassLight,
      },
      x + 18,
      textMidY,
      0,
      0.5,
    );
    this.staticLayer.addChild(this.gaugeCycleTag);

    // Hero centered-left giant amber readout (`liveTotal / target`)
    const heroX = x + Math.round(w * 0.25);
    const rightX = x + w - 18;
    this.gaugeTextAnchor = { x: heroX, y: textMidY, rightLimitX: rightX };

    this.gaugeHeroText = makeText(
      '',
      {
        fontFamily: FONT_STACK.mono,
        fontSize: this.scaleFont(46),
        fontWeight: 'bold',
        letterSpacing: 1.5,
        fill: HEX.lampHot,
      },
      heroX,
      textMidY,
      0,
      0.5,
    );
    this.staticLayer.addChild(this.gaugeHeroText);

    this.gaugeDueTag = makeText(
      'DUE',
      {
        fontSize: this.scaleFont(20),
        fontWeight: 'bold',
        letterSpacing: 1.2,
        fill: HEX.amber,
      },
      heroX + 180,
      textMidY + 3,
      0,
      0.5,
    );
    this.staticLayer.addChild(this.gaugeDueTag);

    this.gaugeUnbankedText = makeText(
      '',
      {
        fontSize: this.scaleFont(20),
        fontWeight: 'bold',
        fill: HEX.moltenCore,
      },
      heroX + 240,
      textMidY + 3,
      0,
      0.5,
    );
    this.staticLayer.addChild(this.gaugeUnbankedText);

    // Right side: FINAL quota
    this.staticLayer.addChild(
      makeText(
        `FINAL ${q.finalQuota}`,
        {
          fontSize: this.scaleFont(24),
          fontWeight: 'bold',
          letterSpacing: 1,
          fill: HEX.newsprint,
        },
        rightX,
        textMidY,
        1,
        0.5,
      ),
    );

    this.refreshGaugeLive();
  }

  private refreshGaugeLive(): void {
    const state = this.lastState;
    if (
      !state ||
      !this.gaugeFill ||
      !this.gaugeHeroText ||
      !this.gaugeDueTag ||
      !this.gaugeUnbankedText ||
      !this.gaugeCycleTag
    ) {
      return;
    }
    const { x, y, w, h } = this.gaugeBarRect;
    const target = Math.max(1, state.cycle.currentCheckpointTarget);
    const safeBanked = state.cycle.bankedImpressions;
    const liveTotal =
      this.pressAnimator.isBusy() && this.rollingBonusImpressions > 0
        ? Math.min(
            safeBanked + state.cycle.unbankedImpressions,
            this.baseBankedBeforePull + this.rollingBonusImpressions,
          )
        : safeBanked + state.cycle.unbankedImpressions;
    const unbankedVisible = Math.max(0, liveTotal - safeBanked);
    const bankedRatio = Math.min(1, safeBanked / target);
    const totalRatio = Math.min(1, liveTotal / target);

    this.gaugeFill.clear();
    if (totalRatio > 0) {
      this.gaugeFill
        .roundRect(x + 2, y + 2, Math.max(4, (w - 4) * totalRatio), h - 4, 1.5)
        .fill({ color: unbankedVisible > 0 ? HEX.moltenOrange : HEX.amber });
    }
    if (bankedRatio > 0) {
      this.gaugeFill
        .roundRect(x + 2, y + 2, Math.max(4, (w - 4) * bankedRatio), h - 4, 1.5)
        .fill({ color: HEX.amber });
    }

    const cycleTag = state.cycle.isOvertime ? 'OVERTIME' : `C${state.cycle.cycleNumber}`;
    this.gaugeCycleTag.text = `ED.${state.quota.editionNumber} · ${cycleTag}`;
    this.gaugeCycleTag.style.fill = state.cycle.isOvertime ? HEX.censorRed : HEX.brassLight;

    this.gaugeHeroText.text = `${liveTotal}/${target}`;
    this.gaugeHeroText.style.fill = state.cycle.isOvertime
      ? HEX.censorRed
      : liveTotal >= target
        ? HEX.amber
        : HEX.lampHot;

    const afterHeroX = this.gaugeTextAnchor.x + Math.max(70, this.gaugeHeroText.width + 14);
    this.gaugeDueTag.position.set(afterHeroX, this.gaugeTextAnchor.y + 3);

    if (unbankedVisible > 0) {
      this.gaugeUnbankedText.visible = true;
      this.gaugeUnbankedText.text = `(+${unbankedVisible})`;
      this.gaugeUnbankedText.position.set(
        afterHeroX + this.gaugeDueTag.width + 10,
        this.gaugeTextAnchor.y + 3,
      );
    } else {
      this.gaugeUnbankedText.visible = false;
    }
  }

  /** Left Shoulder: Glowing Molten Lead Pot (single warm light source) + BIG Mult & Stamps/Clamps plates. */
  private drawLeftShoulder(
    state: GameState,
    x: number,
    y: number,
    w: number,
    h: number,
  ): void {
    const gap = Math.round(10 * this.lastUiScale);
    const potH = Math.round(h * 0.44);
    const multH = Math.round(h * 0.26);
    const stampsH = h - potH - multH - gap * 2;

    // 1. Cast-Iron Molten Lead Furnace Pot
    drawBrassPanel(this.staticLayer, x, y, w, potH, {
      fill: HEX.ironDark,
      border: HEX.moltenOrange,
      borderWidth: 2,
      rivets: true,
    });
    const potCx = x + w * 0.48;
    const potCy = y + potH * 0.56;
    const potR = Math.max(30, Math.min(Math.round(w * 0.28), Math.round(potH * 0.34)));
    this.potCenter = { x: potCx, y: potCy, r: potR };

    const g = new Graphics();
    // Riveted flue chimney rising toward void
    g.rect(potCx - potR * 0.42, y - 22, potR * 0.84, potCy - potR + 22)
      .fill({ color: HEX.ironPlate })
      .stroke({ color: HEX.brassDark, width: 1.5 });
    // Transfer spout pipe running right into Linotype casting mold
    g.rect(potCx + potR * 0.6, potCy - 10, x + w + 18 - (potCx + potR * 0.6), 20)
      .fill({ color: HEX.ironPlate })
      .stroke({ color: HEX.moltenOrange, width: 1.4 });
    g.rect(potCx + potR * 0.6, potCy - 3, x + w + 18 - (potCx + potR * 0.6), 6).fill({
      color: HEX.moltenOrange,
      alpha: 0.42,
    });

    // Cauldron outer cast-iron lip
    g.circle(potCx, potCy, potR + 10)
      .fill({ color: HEX.ironMid })
      .stroke({ color: HEX.brassDark, width: 2.5 });
    g.circle(potCx, potCy, potR + 3).fill({ color: HEX.ironDark });

    // Glowing molten orange-amber lead pool
    g.circle(potCx, potCy, potR).fill({ color: HEX.moltenDeep });
    g.circle(potCx, potCy, potR * 0.82).fill({ color: HEX.moltenOrange });
    g.circle(potCx - potR * 0.08, potCy - potR * 0.06, potR * 0.56).fill({
      color: HEX.moltenCore,
    });
    g.ellipse(potCx - potR * 0.14, potCy - potR * 0.16, potR * 0.28, potR * 0.14).fill({
      color: HEX.newsprint,
      alpha: 0.42,
    });
    // Floating dark slag crust specks
    g.ellipse(potCx + potR * 0.3, potCy + potR * 0.25, potR * 0.18, potR * 0.08).fill({
      color: HEX.ironDark,
      alpha: 0.65,
    });
    this.staticLayer.addChild(g);

    this.staticLayer.addChild(
      makeText(
        'MOLTEN POT',
        {
          fontSize: this.scaleFont(14),
          fontWeight: 'bold',
          letterSpacing: 1.1,
          fill: HEX.lampHot,
        },
        x + w / 2,
        y + Math.max(14, Math.round(18 * this.lastUiScale)),
      ),
    );

    // 2. Big MULT & Blood-Ink / Manicule plate
    const multY = y + potH + gap;
    const hasBlood = state.hands.totalFingersLost > 0;
    drawBrassPanel(this.staticLayer, x, multY, w, multH, {
      fill: HEX.ironDark,
      border: hasBlood ? HEX.censorRed : HEX.brass,
      borderWidth: 2,
    });
    const mWin = new Graphics();
    mWin
      .roundRect(x + 12, multY + 8, w - 24, multH - 16, 3)
      .fill({ color: HEX.trueBlack })
      .stroke({ color: HEX.brassDark, width: 1 });
    this.staticLayer.addChild(mWin);
    this.staticLayer.addChild(
      makeText(
        'MULT',
        {
          fontSize: this.scaleFont(18),
          fontWeight: 'bold',
          letterSpacing: 1.2,
          fill: HEX.brassLight,
        },
        x + w / 2,
        multY + multH * 0.24,
      ),
    );
    this.staticLayer.addChild(
      makeText(
        `×${state.economy.editionMult.toFixed(2)}`,
        {
          fontSize: this.scaleFont(30),
          fontWeight: 'bold',
          fill: hasBlood ? HEX.censorRed : HEX.lampHot,
        },
        x + w / 2,
        multY + multH * 0.56,
      ),
    );
    const jamSnap = this.engine.getJamSnapshot?.();
    const multSub =
      typeof jamSnap?.maniculeValue === 'number'
        ? `BLOOD ×${state.hands.bloodInkMult.toFixed(2)} · ☞ ${jamSnap.maniculeValue}`
        : `BLOOD ×${state.hands.bloodInkMult.toFixed(2)}`;
    this.staticLayer.addChild(
      makeText(
        multSub,
        {
          fontFamily: FONT_STACK.glyph,
          fontSize: this.scaleFont(15),
          fontWeight: 'bold',
          fill: hasBlood ? HEX.amber : HEX.newsprintDim,
        },
        x + w / 2,
        multY + multH * 0.83,
      ),
    );

    // 3. Big STAMPS Tray + CLAMPS & PRESSURE Plate
    const stampsY = multY + multH + gap;
    drawBrassPanel(this.staticLayer, x, stampsY, w, stampsH, {
      fill: HEX.deskDark,
      border: HEX.brass,
      borderWidth: 2,
    });
    const stG = new Graphics();
    stG
      .roundRect(x + 12, stampsY + 8, w - 24, stampsH - 16, 3)
      .fill({ color: HEX.trueBlack })
      .stroke({ color: HEX.brassDark, width: 1 });
    // Mini stacked brass punch tokens along left rim
    const shown = Math.min(4, state.economy.brassStamps);
    for (let i = 0; i < shown; i += 1) {
      stG
        .roundRect(x + 20 + i * 11, stampsY + stampsH * 0.43, 8, 12, 1.5)
        .fill({ color: HEX.brass })
        .stroke({ color: HEX.lampHot, width: 0.8 });
    }
    this.staticLayer.addChild(stG);

    this.staticLayer.addChild(
      makeText(
        `STAMPS`,
        {
          fontSize: this.scaleFont(15),
          fontWeight: 'bold',
          letterSpacing: 1.2,
          fill: HEX.brassLight,
        },
        x + w / 2,
        stampsY + stampsH * 0.22,
      ),
    );
    this.staticLayer.addChild(
      makeText(
        `★ ${state.economy.brassStamps}`,
        {
          fontSize: this.scaleFont(26),
          fontWeight: 'bold',
          fill: HEX.lampHot,
        },
        x + w * (shown > 0 ? 0.6 : 0.5),
        stampsY + stampsH * 0.52,
      ),
    );
    const pressure = state.cycle.pressure + state.cycle.pityValvePressure;
    const clampsOwned = jamSnap?.clampsOwned ?? jamSnap?.maxHeldColumns;
    const clampsMax = jamSnap?.clampsMax;
    const clampsLabel =
      typeof clampsOwned === 'number' && typeof clampsMax === 'number'
        ? `CLAMPS ${clampsOwned}/${clampsMax} · P:${pressure}`
        : `PRESSURE ${pressure}`;
    this.staticLayer.addChild(
      makeText(
        clampsLabel,
        {
          fontSize: this.scaleFont(15),
          fontWeight: 'bold',
          fill: HEX.amber,
        },
        x + w / 2,
        stampsY + stampsH * 0.82,
      ),
    );
  }

  /** Right Shoulder: Cast-Iron Linotype Casting Lever on curved quadrant + Giant PULLS Drum. */
  private drawRightShoulder(
    state: GameState,
    x: number,
    y: number,
    w: number,
    h: number,
  ): void {
    const housing = drawBrassPanel(this.staticLayer, x, y, w, h, {
      fill: HEX.ironDark,
      border: HEX.brass,
      borderWidth: 2.2,
    });

    // Giant PULLS flip-drum counter
    const drumH = Math.round(Math.max(66, 94 * this.lastUiScale));
    const drumBg = new Graphics();
    drumBg
      .roundRect(x + 12, y + 12, w - 24, drumH, 3)
      .fill({ color: HEX.trueBlack })
      .stroke({ color: HEX.lampHot, width: 1.8 });
    this.staticLayer.addChild(drumBg);
    this.staticLayer.addChild(
      makeText(
        'PULLS',
        {
          fontSize: this.scaleFont(18),
          fontWeight: 'bold',
          letterSpacing: 1.2,
          fill: HEX.brassLight,
        },
        x + w / 2,
        y + 12 + drumH * 0.27,
      ),
    );
    this.staticLayer.addChild(
      makeText(
        `${state.cycle.pullsRemaining}/${state.cycle.pullsTotal}`,
        {
          fontSize: this.scaleFont(36),
          fontWeight: 'bold',
          fill: state.cycle.pullsRemaining <= 1 ? HEX.censorRed : HEX.lampHot,
        },
        x + w / 2,
        y + 12 + drumH * 0.68,
      ),
    );

    // QUEUED / READY brass lamp
    const lampH = Math.max(22, Math.round(28 * this.lastUiScale));
    const lampY = y + drumH + 20;
    this.queuedLampPos = { x: x + 14, y: lampY, w: w - 28, h: lampH };
    const lamp = new Graphics();
    this.queuedLamp = lamp;
    this.staticLayer.addChild(lamp);
    const qText = makeText(
      'READY',
      {
        fontSize: this.scaleFont(16),
        fontWeight: 'bold',
        letterSpacing: 1.2,
        fill: HEX.ironDark,
      },
      x + w / 2,
      lampY + lampH / 2,
    );
    this.queuedText = qText;
    this.staticLayer.addChild(qText);
    this.refreshQueuedIndicator();

    const drag = state.hands.penalties.leverDragFactor;
    const strainActive = drag > 1.05 || state.hands.penalties.leverJamChance > 0;
    const strainColor =
      state.hands.penalties.rightHandUnusable || state.hands.penalties.leverJamChance > 0
        ? HEX.censorRed
        : HEX.amber;
    if (strainActive) {
      const barY = lampY + lampH + 8;
      const barW = w - 30;
      const fillRatio = Math.min(1, (drag - 0.85) / 1.15);
      const sg = new Graphics();
      sg.roundRect(x + 15, barY, barW, 10, 2)
        .fill({ color: HEX.charcoal })
        .stroke({ color: strainColor, width: 1 });
      sg.roundRect(x + 16, barY + 1, Math.max(4, (barW - 2) * fillRatio), 8, 1).fill({
        color: strainColor,
      });
      this.staticLayer.addChild(sg);
    }

    // Curved notched brass Linotype casting lever quadrant arc
    const btnH = Math.max(38, Math.round(48 * this.lastUiScale));
    const btnY = y + h - btnH - 12;
    const arcTop = lampY + lampH + (strainActive ? 26 : 14);
    const arcBottom = btnY - 12;
    const arcH = Math.max(88, arcBottom - arcTop);
    const fulcrumX = x + w * 0.52;
    const fulcrumY = arcTop + arcH * 0.82;
    const armLen = Math.max(66, arcH * 0.7);

    const quad = new Graphics();
    quad
      .arc(fulcrumX, fulcrumY, armLen * 0.78, -Math.PI * 0.82, -Math.PI * 0.18)
      .stroke({ color: HEX.brassDark, width: 10 });
    quad
      .arc(fulcrumX, fulcrumY, armLen * 0.78, -Math.PI * 0.82, -Math.PI * 0.18)
      .stroke({ color: HEX.brass, width: 2 });
    // Fulcrum mount hub
    quad
      .circle(fulcrumX, fulcrumY, 15)
      .fill({ color: HEX.ironPlate })
      .stroke({ color: HEX.brass, width: 2 });
    this.staticLayer.addChild(quad);

    // Cast-iron lever throw arm + crimson bakelite ball knob
    const pivot = new Container();
    pivot.position.set(fulcrumX, fulcrumY);
    const arm = new Graphics();
    arm
      .rect(-7, -armLen, 14, armLen)
      .fill({ color: HEX.brassDark })
      .stroke({ color: HEX.brassLight, width: 1.2 });
    arm.rect(-3, -armLen + 2, 4, armLen - 4).fill({ color: HEX.lampHot, alpha: 0.36 });
    arm
      .circle(0, -armLen - 10, 22)
      .fill({
        color: state.phase === 'guillotine_choice' ? HEX.censorRedDark : HEX.censorRed,
      })
      .stroke({ color: HEX.newsprint, width: 1.8 });
    arm.ellipse(-7, -armLen - 17, 7, 4).fill({ color: HEX.lampHot, alpha: 0.5 });
    pivot.addChild(arm);
    this.staticLayer.addChild(pivot);
    this.leverArmPivot = pivot;

    const cycleLocked =
      state.phase === 'cycle_select' || state.phase === 'between_cycles';
    const disabled =
      state.phase === 'guillotine_choice' ||
      state.phase === 'game_over' ||
      state.phase === 'true_ending' ||
      state.phase === 'jam_complete' ||
      cycleLocked;
    const btnLabel = cycleLocked
      ? 'PICK CYCLE'
      : state.hands.penalties.rightHandUnusable
        ? 'LEFT PULL'
        : 'PULL [SPC]';
    this.staticLayer.addChild(
      makeBrassButton(btnLabel, x + 10, btnY, w - 20, btnH, {
        active: !disabled,
        disabled,
        fontSize: this.scaleFont(18),
        onClick: () => this.requestPull(),
      }),
    );

    if (!disabled) {
      housing.eventMode = 'static';
      housing.cursor = 'pointer';
      housing.on('pointertap', () => this.requestPull());
      pivot.eventMode = 'static';
      pivot.cursor = 'pointer';
      pivot.on('pointertap', () => this.requestPull());
    }
  }

  /** Draws the bottom sloped 90-key Linotype keyboard (black / slate-blue / aged ivory) + 5 big HOLD keys. */
  private drawLinotypeKeyboard(
    state: GameState,
    matrixX: number,
    colW: number,
    colGap: number,
    cabinetW: number,
    kbdY: number,
    kbdBottom: number,
    disableHoldKeys: boolean,
  ): void {
    const kbdZoneH = Math.max(120, kbdBottom - kbdY);
    const holdH = Math.round(Math.max(34, Math.min(48, kbdZoneH * 0.16)));
    const holdY = kbdY + 2;
    this.holdRailPos = {
      x: matrixX,
      y: holdY,
      w: PRESS_COLS * colW + (PRESS_COLS - 1) * colGap,
    };

    // 1. Sloped 90-key cast-iron keyboard frame widening toward camera
    const bedTop = holdY + holdH + 6;
    const bedBot = kbdBottom - 2;
    const topHalf = cabinetW * 0.56;
    const botHalf = Math.min(this.lastWidth * 0.49, cabinetW * 0.72);
    const cx = this.lastWidth * 0.5;
    const bed = new Graphics();
    bed
      .poly([
        cx - topHalf,
        kbdY - 2,
        cx + topHalf,
        kbdY - 2,
        cx + botHalf,
        bedBot + 2,
        cx - botHalf,
        bedBot + 2,
      ])
      .fill({ color: HEX.ironDark })
      .stroke({ color: HEX.brassDark, width: 2 });
    // Warm molten-pot rim highlight across left edge of keyboard deck
    bed
      .moveTo(cx - topHalf + 2, kbdY)
      .lineTo(cx - botHalf + 2, bedBot)
      .stroke({ color: HEX.moltenOrange, width: 2.5, alpha: 0.45 });
    this.staticLayer.addChild(bed);

    // 2. 5 Big Worn Mechanical HOLD Keys aligned 1:1 with Columns I–V
    const jamSnap = this.engine.getJamSnapshot?.();
    const holdDisabled = state.hands.penalties.columnHoldDisabled || disableHoldKeys;

    for (let col = 0; col < PRESS_COLS; col += 1) {
      const kx = matrixX + col * (colW + colGap) + 2;
      const kw = colW - 4;
      const isHeld = state.cycle.heldColumns[col];
      const keyWrap = new Container();
      keyWrap.position.set(kx, holdY + (isHeld ? 3 : 0));

      const kg = new Graphics();
      // Key well shadow collar
      kg.roundRect(-2, -1, kw + 4, holdH + 2, 4).fill({ color: HEX.trueBlack });
      // Raised beveled keycap (amber lit when HELD, dark iron when released)
      kg.roundRect(0, 0, kw, holdH - (isHeld ? 3 : 0), 4)
        .fill({
          color: holdDisabled
            ? HEX.ironDark
            : isHeld
              ? HEX.amber
              : HEX.ironPlate,
        })
        .stroke({
          color: holdDisabled
            ? HEX.brassDark
            : isHeld
              ? HEX.lampHot
              : HEX.brass,
          width: isHeld ? 2.4 : 1.6,
        });
      // Keycap specular top bevel
      if (!isHeld) {
        kg.rect(5, 3, kw - 10, 4).fill({ color: HEX.brassLight, alpha: 0.25 });
      }
      keyWrap.addChild(kg);

      const labelText = state.hands.penalties.columnHoldDisabled
        ? 'LOCKED'
        : isHeld
          ? `HELD ${ROMAN_COLS[col]}`
          : `HOLD ${ROMAN_COLS[col]}`;
      keyWrap.addChild(
        makeText(
          labelText,
          {
            fontSize: this.scaleFont(17),
            fontWeight: 'bold',
            letterSpacing: 1,
            fill: holdDisabled
              ? HEX.newsprintDim
              : isHeld
                ? HEX.trueBlack
                : HEX.newsprint,
          },
          kw / 2,
          (holdH - (isHeld ? 3 : 0)) / 2,
        ),
      );

      if (!holdDisabled) {
        keyWrap.eventMode = 'static';
        keyWrap.cursor = 'pointer';
        keyWrap.on('pointertap', () => {
          this.juice.audio.playKeyClack();
          this.engine.toggleColumnHold(col as PressCol);
        });
      }
      this.staticLayer.addChild(keyWrap);
    }

    // 3. Authentic 90-key color-coded Linotype key bank (6 rows × 15 cols: 6 black, 3 blue, 6 ivory)
    const rows = 6;
    const cols = 15;
    const keysG = new Graphics();
    const keyH = Math.max(12, Math.floor((bedBot - bedTop - 16) / rows) - 4);
    for (let r = 0; r < rows; r += 1) {
      const t = (r + 0.5) / rows;
      const rowY = bedTop + 6 + r * ((bedBot - bedTop - 12) / rows);
      const rowHalfW = (topHalf + (botHalf - topHalf) * t) * 0.9;
      const rowLeft = cx - rowHalfW;
      const stepX = (rowHalfW * 2) / cols;
      const keyW = stepX * 0.84;

      for (let c = 0; c < cols; c += 1) {
        const keyCx = rowLeft + (c + 0.5) * stepX;
        const idx = r * cols + c;
        const isBlack = c < 6;
        const isBlue = c >= 6 && c < 9;
        const fill = isBlack
          ? HEX.keyBlack
          : isBlue
            ? HEX.keyBlue
            : HEX.keyIvory;
        const hi = isBlack
          ? HEX.keyBlackHi
          : isBlue
            ? HEX.keyBlueHi
            : HEX.keyIvoryShadow;
        const stroke = isBlack
          ? HEX.brassDark
          : isBlue
            ? HEX.brass
            : HEX.ironDark;

        // Round vintage Linotype key cap + brass bezel ring
        keysG
          .roundRect(keyCx - keyW / 2, rowY, keyW, keyH, Math.min(keyW, keyH) * 0.36)
          .fill({ color: fill })
          .stroke({ color: stroke, width: 1.1 });
        // Top highlight lip catching warm light
        keysG
          .roundRect(
            keyCx - keyW * 0.34,
            rowY + 2,
            keyW * 0.68,
            Math.max(3, keyH * 0.28),
            2,
          )
          .fill({ color: hi, alpha: isBlack ? 0.65 : 0.45 });

        // Warm orange furnace reflection kissing left & center keys
        if (c < 9) {
          keysG
            .roundRect(keyCx - keyW / 2, rowY, keyW, keyH, Math.min(keyW, keyH) * 0.36)
            .fill({
              color: HEX.moltenOrange,
              alpha: Math.max(0.03, 0.14 - c * 0.014),
            });
        }

        // Subtle stamped character legend on visible middle rows
        if (r < 4 && keyH >= 18) {
          const ch = LINOTYPE_KEY_LABELS[idx] ?? '';
          if (ch) {
            this.staticLayer.addChild(
              makeText(
                ch,
                {
                  fontFamily: FONT_STACK.glyph,
                  fontSize: Math.max(10, Math.round(keyH * 0.46)),
                  fontWeight: 'bold',
                  fill: isBlack
                    ? HEX.newsprintDim
                    : isBlue
                      ? HEX.newsprint
                      : HEX.ironDark,
                },
                keyCx,
                rowY + keyH * 0.56,
              ),
            );
          }
        }
      }
    }
    this.staticLayer.addChild(keysG);

    // Avoid unused variable warning for jamSnap when not rendering clamp toast
    void jamSnap;
  }

  private drawGalleyChute(
    state: GameState,
    x: number,
    y: number,
    w: number,
    h: number,
  ): void {
    this.galleyRect = { x, y, w, h };
    const g = new Graphics();
    // Recessed dark steel galley tray with beveled brass guide rails
    g.roundRect(x, y, w, h, 3)
      .fill({ color: HEX.trueBlack })
      .stroke({ color: HEX.brassDark, width: 1.8 });
    g.rect(x + 4, y + 3, w - 8, 3).fill({ color: HEX.brass, alpha: 0.45 });
    g.rect(x + 4, y + h - 6, w - 8, 3).fill({ color: HEX.brassDark, alpha: 0.65 });
    // Left hot casting mouth glowing faintly where molten lead enters the tray
    g.roundRect(x + 2, y + 4, 24, h - 8, 2).fill({ color: HEX.moltenDeep, alpha: 0.72 });
    g.rect(x + 2, y + 8, 6, h - 16).fill({ color: HEX.moltenCore, alpha: 0.65 });
    this.staticLayer.addChild(g);

    // Right-side clamp / jam heat telemetry inside the galley chute
    const snap = this.engine.getJamSnapshot?.();
    const held = snap?.heldColumnCount ?? state.cycle.heldColumns.filter(Boolean).length;
    const maxClamps = snap?.clampsOwned ?? snap?.maxHeldColumns;
    const jamPct =
      typeof snap?.holdJamChance === 'number'
        ? Math.round(snap.holdJamChance * 100)
        : null;
    const chuteInfo =
      typeof maxClamps === 'number'
        ? `CLAMPS ${held}/${maxClamps}${jamPct !== null ? ` · JAM ${jamPct}%` : ''}`
        : `HELD ${held} · GALLEY TRAY`;

    this.staticLayer.addChild(
      makeText(
        chuteInfo,
        {
          fontSize: this.scaleFont(14),
          fontWeight: 'bold',
          letterSpacing: 0.8,
          fill: jamPct !== null && jamPct >= 20 ? HEX.censorRed : HEX.brassLight,
        },
        x + w - 14,
        y + h / 2,
        1,
        0.5,
      ),
    );

    // Rebuild dynamic slug & steam overlay layer
    this.galleyLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.slugGraphics = new Graphics();
    this.slugLabelText = makeText(
      '',
      {
        fontSize: this.scaleFont(18),
        fontWeight: 'bold',
        letterSpacing: 1,
        fill: HEX.trueBlack,
      },
      x + w * 0.3,
      y + h / 2,
    );
    this.slugLabelText.visible = false;
    this.steamGraphics = new Graphics();
    this.galleyLayer.addChild(this.slugGraphics, this.slugLabelText, this.steamGraphics);
    this.drawSlugAndSteam();
  }

  private drawSlugAndSteam(): void {
    const sg = this.slugGraphics;
    const sl = this.slugLabelText;
    const stg = this.steamGraphics;
    if (!sg || !sl || !stg) return;

    sg.clear();
    stg.clear();

    const { x, y, w, h } = this.galleyRect;
    if (this.slugAnim.active) {
      const p = Math.min(1, this.slugAnim.timer / this.slugAnim.duration);
      const slide = 1 - Math.pow(1 - Math.min(1, p / 0.28), 3);
      const slugW = Math.min(Math.round(w * 0.38), 240);
      const slugH = Math.max(24, h - 14);
      const targetX = x + Math.max(30, Math.round(w * 0.14));
      const sx = x - slugW * 0.2 + (targetX - (x - slugW * 0.2)) * slide;
      const sy = y + (h - slugH) / 2;

      const coolT = Math.max(0, Math.min(1, (p - 0.12) / 0.88));
      const slugColor = this.slugAnim.scored
        ? lerpColor(HEX.moltenCore, HEX.leadCool, coolT)
        : lerpColor(HEX.moltenOrange, HEX.ironPlate, Math.min(1, coolT * 1.4));
      const edgeGlow = this.slugAnim.scored
        ? lerpColor(HEX.newsprint, HEX.brass, coolT)
        : HEX.brassDark;
      const fadeOut = p > 0.78 ? Math.max(0, 1 - (p - 0.78) / 0.22) : 1;

      sg.roundRect(sx, sy, slugW, slugH, 3)
        .fill({ color: slugColor, alpha: fadeOut })
        .stroke({ color: edgeGlow, width: 1.8, alpha: fadeOut });
      // Hot bevel along cast slug edge
      sg.rect(sx + 6, sy + 3, slugW - 12, 3).fill({
        color: HEX.newsprint,
        alpha: 0.45 * (1 - coolT) * fadeOut,
      });

      sl.visible = true;
      sl.text = this.slugAnim.label;
      sl.style.fill = coolT > 0.65 ? HEX.lampHot : HEX.trueBlack;
      sl.alpha = fadeOut;
      sl.position.set(sx + slugW / 2, sy + slugH / 2);
    } else {
      sl.visible = false;
    }

    for (const puff of this.steamParticles) {
      const a = Math.max(0, (1 - puff.life / puff.maxLife) * 0.34);
      stg.circle(puff.x, puff.y, puff.r).fill({ color: HEX.newsprint, alpha: a });
    }
  }

  private drawPotGlowAndEmbers(): void {
    const pg = this.potGlowGraphics;
    const eg = this.potEmberGraphics;
    if (!pg || !eg) return;
    pg.clear();
    eg.clear();

    const { x, y, r } = this.potCenter;
    const pulse = this.reducedFlashing ? 0.14 : 0.13 + Math.sin(this.atmosClock * 3.1) * 0.04;
    pg.circle(x, y, r * 1.9).fill({ color: HEX.moltenOrange, alpha: pulse * 0.45 });
    pg.circle(x, y, r * 1.25).fill({ color: HEX.moltenCore, alpha: pulse * 0.65 });

    for (const e of this.potEmbers) {
      const alpha = Math.max(0, (1 - e.life / e.maxLife) * 0.85);
      eg.circle(e.x, e.y, e.r).fill({ color: HEX.moltenCore, alpha });
    }
  }

  private rebuild(
    state: GameState,
    width: number,
    height: number,
    suppressModals = false,
  ): void {
    this.staticLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.slugOverlayLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.slugTooltipLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.modalLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    this.leverArmPivot = null;
    this.queuedLamp = null;
    this.queuedText = null;
    this.gaugeHeroText = null;
    this.gaugeDueTag = null;
    this.gaugeUnbankedText = null;
    this.gaugeCycleTag = null;
    this.gaugeFill = null;

    const busy = suppressModals || this.pressAnimator.isBusy() || this.hands.isChopping();
    const showGuillotineChoice =
      state.phase === 'guillotine_choice' &&
      state.cycle.pendingGuillotineChops > 0 &&
      !busy;

    const armed =
      state.cycle.guillotineArmed ||
      state.cycle.pendingGuillotineChops > 0 ||
      showGuillotineChoice;

    if (showGuillotineChoice) {
      this.juice.setCameraPitchOffset(14);
      if (!this.guillotineChoiceAnnounced) {
        this.guillotineChoiceAnnounced = true;
        this.juice.audio.playGuillotineArm();
      }
    } else {
      this.guillotineChoiceAnnounced = false;
      this.juice.setCameraPitchOffset(0);
    }

    // Unified responsive operator cockpit geometry (clears 40px top/bottom bars + 74px swivel arrows)
    const usableH = height - 80;
    const safeW = width - 148;
    const cabinetW = Math.round(Math.min(960, Math.max(620, safeW * 0.56)));
    const cabinetX = Math.round((width - cabinetW) / 2);
    const availSide = cabinetX - 74;
    const leftFlankW = Math.round(Math.min(272, Math.max(192, availSide - 18)));
    const rightFlankW = Math.round(Math.min(252, Math.max(182, availSide - 18)));
    const leftFlankX = cabinetX - leftFlankW - 12;
    const rightFlankX = cabinetX + cabinetW + 12;

    const magY = height <= 760 ? 46 : 42;
    const magH = Math.round(Math.max(84, Math.min(140, usableH * 0.14)));
    this.lastMagBottom = magY + magH;
    const bodyY = magY + magH + 4;
    const bodyH = Math.round(Math.max(286, Math.min(482, usableH * 0.48)));
    const kbdY = bodyY + bodyH + 6;
    const kbdBottom = height - 40;
    const kbdZoneH = kbdBottom - kbdY;

    const potAnchorX = leftFlankX + leftFlankW * 0.48;
    const potAnchorY = bodyY + bodyH * 0.25;

    // 1. Pitch-black bunker void & furnace light wash
    this.drawDarkBunkerVoid(
      width,
      height,
      cabinetX,
      magY,
      cabinetW,
      bodyY,
      bodyH,
      potAnchorX,
      potAnchorY,
      armed,
    );

    // 2. Slanted Brass Matrix Magazine Fan + Giant Amber-on-Black Quota Register
    this.drawMatrixMagazineCrown(state, cabinetX, magY, cabinetW, magH);

    // 3. Cast-Iron Linotype Matrix Chassis framing the 5×3 reel drop channels
    const chassisShadow = new Graphics();
    chassisShadow
      .roundRect(cabinetX - 8, bodyY + 6, cabinetW + 16, bodyH + 10, 6)
      .fill({ color: HEX.trueBlack, alpha: 0.86 });
    this.staticLayer.addChild(chassisShadow);

    drawBrassPanel(this.staticLayer, cabinetX, bodyY, cabinetW, bodyH, {
      fill: HEX.ironPanel,
      border: armed ? HEX.censorRedDark : HEX.brass,
      borderWidth: 3,
    });
    // Warm molten-pot rim highlight kissing left vertical edge of chassis
    const rim = new Graphics();
    rim.rect(cabinetX + 2, bodyY + 6, 3.5, bodyH - 12).fill({
      color: HEX.moltenOrange,
      alpha: 0.52,
    });
    this.staticLayer.addChild(rim);

    // 4. 5×3 Matrix Drop Channels geometry + Galley Ejection Chute apron
    const galleyH = Math.round(Math.max(40, Math.min(64, bodyH * 0.14)));
    const matrixTop = bodyY + 10;
    const matrixBottom = bodyY + bodyH - galleyH - 12;
    const headerH = Math.max(20, Math.round(28 * this.lastUiScale));
    const cellAreaY = matrixTop + headerH;
    const cellAreaH = Math.max(120, matrixBottom - cellAreaY);
    const matrixX = cabinetX + 20;
    const matrixW = cabinetW - 40;
    const colGap = 10;
    const colW = (matrixW - colGap * (PRESS_COLS - 1)) / PRESS_COLS;
    const rowGap = 6;
    const cellH = (cellAreaH - rowGap * (PRESS_ROWS - 1)) / PRESS_ROWS;

    for (let col = 0; col < PRESS_COLS; col += 1) {
      const cx = matrixX + col * (colW + colGap);
      const isHeld = state.cycle.heldColumns[col];
      const hasGraft = state.columnGrafts.some((gr) => gr.col === col);
      const plate = new Graphics();
      plate
        .roundRect(cx, matrixTop, colW, headerH - 3, 2)
        .fill({ color: isHeld || hasGraft ? HEX.amberDim : HEX.ironDark })
        .stroke({ color: isHeld || hasGraft ? HEX.lampHot : HEX.brassDark, width: 1.2 });
      this.staticLayer.addChild(plate);
      this.staticLayer.addChild(
        makeText(
          hasGraft ? `COL ${ROMAN_COLS[col]} · GRAFT` : `COL ${ROMAN_COLS[col]}`,
          {
            fontSize: this.scaleFont(15),
            fontWeight: 'bold',
            letterSpacing: 1,
            fill: isHeld || hasGraft ? HEX.newsprint : HEX.brassLight,
          },
          cx + colW / 2,
          matrixTop + (headerH - 3) / 2,
        ),
      );
    }

    const maniculeVal = this.engine.getJamSnapshot?.().maniculeValue;
    this.pressAnimator.build(
      state,
      {
        x: matrixX,
        y: matrixTop,
        colW,
        colGap,
        cellAreaY,
        cellAreaH,
        cellH,
        rowGap,
      },
      maniculeVal,
    );

    // Galley Ejection Chute right below the 5×3 channels
    this.drawGalleyChute(
      state,
      matrixX,
      bodyY + bodyH - galleyH - 6,
      matrixW,
      galleyH,
    );

    // 5. Left Shoulder — Molten Lead Pot + BIG Mult/Blood + Stamps/Clamps
    this.drawLeftShoulder(state, leftFlankX, bodyY, leftFlankW, bodyH);

    // 5b. Upper-left wing Censor Decree Plaque (clears slanted magazine fan, Quota Register, reels, and Molten Pot)
    const activeDecree =
      state.quota.activeDecree ?? this.engine.getJamSnapshot?.().activeDecree;
    if (activeDecree) {
      const fanTopLeft = cabinetX - Math.round(cabinetW * 0.055);
      const plaqueW = Math.max(
        168,
        Math.min(leftFlankW, fanTopLeft - leftFlankX - 10),
      );
      this.drawCensorDecreePlaque(
        activeDecree,
        leftFlankX,
        magY + 4,
        plaqueW,
        magH - 6,
      );
    }

    // 6. Right Shoulder — Cast-Iron Casting Lever + Giant PULLS Drum + QUEUED lamp
    this.drawRightShoulder(state, rightFlankX, bodyY, rightFlankW, bodyH);

    // 7. Bottom Operator Station — 5 Big Worn HOLD Keys + Sloped 90-Key Linotype Keyboard
    this.drawLinotypeKeyboard(
      state,
      matrixX,
      colW,
      colGap,
      cabinetW,
      kbdY,
      kbdBottom,
      showGuillotineChoice || busy,
    );

    // 8. Big Weathered First-Person Hands & Tabletop Guillotine Clamp (giant FINGERS plate)
    const handsReserve = Math.round(Math.min(238, Math.max(158, kbdZoneH * 0.72)));
    const restW = Math.min(cabinetW + 280, width - 40);
    const restX = Math.round(width * 0.5 - restW / 2);
    const restY = kbdBottom - handsReserve;
    this.hands.rebuild(
      state.hands,
      { restX, restY, restW, restH: handsReserve, centerX: width * 0.5 },
      armed,
      state.settings.reducedFlashing,
    );

    this.drawPotGlowAndEmbers();

    // 9. Modals confined strictly inside (cabinetX, bodyY, cabinetW, bodyH) so giant Quota Register stays visible
    const needsCycleCommit =
      (state.phase === 'cycle_select' || state.phase === 'between_cycles') && !busy;
    const anyModalOpen =
      showGuillotineChoice ||
      needsCycleCommit ||
      state.phase === 'true_ending' ||
      state.phase === 'jam_complete' ||
      state.phase === 'game_over';

    // 8b. Living Slugs brass cell frames above pressAnimator and below modalLayer
    if (!busy && !anyModalOpen) {
      const slugs = state.activeSlugs ?? state.livingSlugs;
      this.drawLivingSlugOverlays(slugs, matrixX, cellAreaY, colW, colGap, cellH, rowGap);
    } else {
      this.pinnedSlugTooltipId = null;
    }

    if (showGuillotineChoice) {
      this.drawGuillotineChoiceModal(state, cabinetX, bodyY, cabinetW, bodyH);
    } else if (needsCycleCommit) {
      this.drawCycleCommitModal(state, cabinetX, bodyY, cabinetW, bodyH);
    } else if (state.phase === 'true_ending' || state.phase === 'jam_complete') {
      const isForbiddenEnding =
        state.phase === 'true_ending' && state.bunkerPuzzle.finalOverrideArmed === true;
      const modalTitle = isForbiddenEnding
        ? 'FORBIDDEN FINAL EDITION — CHIEF EDITOR SHUT DOWN'
        : state.phase === 'jam_complete'
          ? 'SHIFT SURVIVED — BUNKER OVERRIDE UNSOLVED'
          : 'FINAL EDITION APPROVED — SHIFT SURVIVED';
      const showViewFrontPage = Boolean(this.onViewHeadline);
      const ow = Math.min(640, cabinetW - 36);
      const oh = Math.min(184, bodyH - 36);
      const ox = cabinetX + (cabinetW - ow) / 2;
      const oy = bodyY + (bodyH - oh) / 2;
      drawBrassPanel(this.modalLayer, ox, oy, ow, oh, {
        fill: HEX.ironDark,
        border: HEX.amber,
        borderWidth: 3,
      });
      this.modalLayer.addChild(
        makeText(
          modalTitle,
          {
            fontFamily: FONT_STACK.serif,
            fontSize: this.scaleFont(22),
            fontWeight: 'bold',
            fill: HEX.amber,
            letterSpacing: 1.3,
            wordWrap: true,
            wordWrapWidth: ow - 40,
            align: 'center',
          },
          ox + ow / 2,
          oy + oh * 0.3,
        ),
      );
      if (showViewFrontPage) {
        const bw = Math.min(230, (ow - 60) / 2);
        this.modalLayer.addChild(
          makeBrassButton('VIEW FRONT PAGE', ox + ow / 2 - bw - 10, oy + oh * 0.6, bw, 42, {
            active: false,
            fontSize: this.scaleFont(17),
            onClick: () => this.onViewHeadline?.(),
          }),
        );
        this.modalLayer.addChild(
          makeBrassButton('BEGIN NEW SHIFT', ox + ow / 2 + 10, oy + oh * 0.6, bw, 42, {
            active: true,
            fontSize: this.scaleFont(17),
            onClick: () => this.engine.resetRun(),
          }),
        );
      } else {
        this.modalLayer.addChild(
          makeBrassButton('BEGIN NEW SHIFT', ox + ow / 2 - 120, oy + oh * 0.6, 240, 42, {
            active: true,
            fontSize: this.scaleFont(18),
            onClick: () => this.engine.resetRun(),
          }),
        );
      }
    } else if (state.phase === 'game_over') {
      const ow = Math.min(600, cabinetW - 36);
      const oh = Math.min(164, bodyH - 36);
      const ox = cabinetX + (cabinetW - ow) / 2;
      const oy = bodyY + (bodyH - oh) / 2;
      drawBrassPanel(this.modalLayer, ox, oy, ow, oh, {
        fill: HEX.ironDark,
        border: HEX.censorRed,
        borderWidth: 3,
      });
      this.modalLayer.addChild(
        makeText(
          'OPERATOR UNFIT — DISPATCHING REPLACEMENT',
          {
            fontFamily: FONT_STACK.serif,
            fontSize: this.scaleFont(22),
            fontWeight: 'bold',
            fill: HEX.censorRed,
            letterSpacing: 1.3,
            wordWrap: true,
            wordWrapWidth: ow - 40,
            align: 'center',
          },
          ox + ow / 2,
          oy + oh * 0.34,
        ),
      );
      this.modalLayer.addChild(
        makeBrassButton('BEGIN NEW SHIFT', ox + ow / 2 - 120, oy + oh * 0.62, 240, 42, {
          active: true,
          fontSize: this.scaleFont(18),
          onClick: () => this.engine.resetRun(),
        }),
      );
    }

    // Re-anchor any active transient toasts cleanly on resize
    if (this.reactionTimer > 0) this.renderReactionBanner();
    if (this.quotaRevealTimer > 0) this.renderQuotaRevealBanner();
    if (this.decreeStampTimer > 0) this.renderDecreeStampBanner();
    if (this.holdRefusalTimer > 0) this.renderHoldRefusalBanner();
  }

  /** Renders the upper-left Censor Decree brass-and-crimson plaque with hover expansion tooltip. */
  private drawCensorDecreePlaque(
    decree: CensorDecree,
    x: number,
    y: number,
    w: number,
    h: number,
  ): void {
    const plaque = new Container();
    plaque.position.set(x, y);

    const isLethal = decree.severity === 'lethal';
    const isStrict = decree.severity === 'strict';
    const borderCol = isLethal || isStrict ? HEX.censorRed : HEX.brass;
    const headerBg = isLethal ? HEX.censorRed : isStrict ? HEX.censorRedDark : HEX.brassDark;
    const headerFg = isLethal ? HEX.newsprint : isStrict ? HEX.amber : HEX.newsprint;

    const bg = new Graphics();
    bg.roundRect(2, 3, w, h, 3).fill({ color: HEX.trueBlack, alpha: 0.78 });
    bg.roundRect(0, 0, w, h, 3)
      .fill({ color: HEX.charcoal, alpha: 0.96 })
      .stroke({ color: borderCol, width: isLethal ? 2.2 : 1.8 });
    bg.roundRect(3, 3, w - 6, h - 6, 2).stroke({
      color: HEX.brassDark,
      width: 1,
      alpha: 0.7,
    });
    const compact = h < 100;
    const bandH = compact
      ? Math.max(13, Math.min(16, Math.round(h * 0.19)))
      : Math.max(15, Math.min(22, Math.round(h * 0.22)));
    bg.roundRect(2, 2, w - 4, bandH, 2).fill({ color: headerBg });
    // Corner brass rivets
    for (const [rx, ry] of [
      [7, h - 7],
      [w - 7, h - 7],
    ]) {
      bg.circle(rx, ry, 2).fill({ color: HEX.brassDark });
      bg.circle(rx - 0.5, ry - 0.5, 0.8).fill({ color: HEX.brassLight });
    }
    plaque.addChild(bg);

    const clip = new Graphics();
    clip.rect(4, 2, w - 8, h - 4).fill({ color: 0xffffff });
    const content = new Container();
    content.mask = clip;
    plaque.addChild(clip, content);

    content.addChild(
      makeText(
        `DECREE: ${decree.severity.toUpperCase()}`,
        {
          fontSize: compact ? 8.5 : Math.max(9, Math.min(11, Math.round(11 * this.lastUiScale))),
          fontWeight: 'bold',
          letterSpacing: compact ? 0.6 : 0.9,
          fill: headerFg,
        },
        w / 2,
        2 + bandH / 2,
      ),
    );

    const titleText = makeText(
      decree.title.toUpperCase(),
      {
        fontFamily: FONT_STACK.serif,
        fontSize: compact ? 9 : Math.max(10, Math.min(13, Math.round(13 * this.lastUiScale))),
        fontWeight: 'bold',
        letterSpacing: compact ? 0.1 : 0.5,
        fill: HEX.amber,
        wordWrap: true,
        wordWrapWidth: w - 12,
        align: 'center',
        lineHeight: compact ? 10 : 14,
      },
      w / 2,
      2 + bandH + (compact ? 2 : 5),
      0.5,
      0,
    );
    content.addChild(titleText);

    const tagH = decree.penaltyTag ? (compact ? 13 : 18) : 0;
    const tagTop = decree.penaltyTag ? h - tagH - 3 : h - 3;
    const summaryTop = titleText.y + titleText.height + (compact ? 2 : 4);
    const summaryMaxH = Math.max(16, tagTop - summaryTop - 2);
    const clippedRule =
      compact && decree.ruleSummary.length > 105
        ? `${decree.ruleSummary.slice(0, 102).trimEnd()}...`
        : decree.ruleSummary;
    content.addChild(
      makeText(
        clippedRule,
        {
          fontSize: compact ? 8.5 : Math.max(9, Math.min(10.5, Math.round(10.5 * this.lastUiScale))),
          fill: HEX.newsprint,
          wordWrap: true,
          wordWrapWidth: w - 14,
          align: 'center',
          lineHeight: compact ? 9.5 : 13,
        },
        w / 2,
        summaryTop + summaryMaxH / 2,
        0.5,
        0.5,
      ),
    );

    if (decree.penaltyTag) {
      const py = tagTop;
      const pg = new Graphics();
      pg.roundRect(10, py, w - 20, tagH, 2)
        .fill({ color: HEX.censorRedDark, alpha: 0.92 })
        .stroke({ color: HEX.censorRed, width: 1 });
      content.addChild(pg);
      content.addChild(
        makeText(
          decree.penaltyTag.toUpperCase(),
          {
            fontSize: compact ? 8 : Math.max(8, Math.min(10, Math.round(9.5 * this.lastUiScale))),
            fontWeight: 'bold',
            letterSpacing: compact ? 0.3 : 0.5,
            fill: HEX.newsprint,
          },
          w / 2,
          py + tagH / 2,
        ),
      );
    }

    // Hover expands full decree details inside a brass tooltip plaque
    plaque.eventMode = 'static';
    plaque.cursor = 'help';
    plaque.on('pointerover', () => {
      this.showDecreeTooltip(decree, x, y + h + 8);
    });
    plaque.on('pointerout', () => {
      this.slugTooltipLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    });

    this.staticLayer.addChild(plaque);
  }

  private showDecreeTooltip(decree: CensorDecree, anchorX: number, anchorY: number): void {
    this.slugTooltipLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    const tipW = 280;
    const tipH = decree.penaltyTag ? 118 : 96;
    const tx = Math.max(12, Math.min(this.lastWidth - tipW - 12, anchorX));
    const ty = Math.max(46, Math.min(this.lastHeight - tipH - 46, anchorY));

    drawBrassPanel(this.slugTooltipLayer, tx, ty, tipW, tipH, {
      fill: HEX.charcoal,
      border: decree.severity === 'advisory' ? HEX.brass : HEX.censorRed,
      borderWidth: 2,
    });
    this.slugTooltipLayer.addChild(
      makeText(
        `DECREE [${decree.severity.toUpperCase()}]: ${decree.title.toUpperCase()}`,
        {
          fontFamily: FONT_STACK.serif,
          fontSize: 12,
          fontWeight: 'bold',
          fill: HEX.amber,
          wordWrap: true,
          wordWrapWidth: tipW - 24,
        },
        tx + 12,
        ty + 14,
        0,
        0,
      ),
    );
    this.slugTooltipLayer.addChild(
      makeText(
        decree.ruleSummary,
        {
          fontSize: 11,
          fill: HEX.newsprint,
          wordWrap: true,
          wordWrapWidth: tipW - 24,
          lineHeight: 14,
        },
        tx + 12,
        ty + 42,
        0,
        0,
      ),
    );
    if (decree.penaltyTag) {
      this.slugTooltipLayer.addChild(
        makeText(
          `PENALTY: ${decree.penaltyTag.toUpperCase()}`,
          {
            fontSize: 10.5,
            fontWeight: 'bold',
            fill: HEX.censorRed,
          },
          tx + 12,
          ty + tipH - 22,
          0,
          0,
        ),
      );
    }
  }

  /** Renders riveted brass cell frames and mood badges for Living Slugs bound to 5x3 cells. */
  private drawLivingSlugOverlays(
    slugs: readonly LivingSlugInstance[],
    matrixX: number,
    cellAreaY: number,
    colW: number,
    colGap: number,
    cellH: number,
    rowGap: number,
  ): void {
    this.slugOverlayLayer.eventMode = 'passive';
    let pinnedStillPresent: { slug: LivingSlugInstance; cx: number; cy: number } | null = null;

    for (const slug of slugs) {
      if (!slug.cell) continue;
      const { col, row } = slug.cell;
      if (col < 0 || col >= PRESS_COLS || row < 0 || row >= PRESS_ROWS) continue;

      const cellX = matrixX + col * (colW + colGap);
      const cellY = cellAreaY + row * (cellH + rowGap);
      const isAngered = slug.angered || slug.mood === 'angered';
      const moodLabel = isAngered ? 'ANGERED' : slug.mood.toUpperCase();
      const frameColor = isAngered
        ? HEX.censorRed
        : slug.mood === 'uneasy'
          ? HEX.amber
          : slug.mood === 'mocking'
            ? HEX.brassLight
            : HEX.brass;

      const wrap = new Container();
      wrap.position.set(cellX, cellY);

      const g = new Graphics();
      // Subtle translucent interior hit target + crisp double riveted brass bezel
      g.roundRect(1, 1, colW - 2, cellH - 2, 3)
        .fill({ color: HEX.trueBlack, alpha: 0.001 })
        .stroke({ color: frameColor, width: isAngered ? 3 : 2.4 });
      g.roundRect(4, 4, colW - 8, cellH - 8, 2).stroke({
        color: HEX.brassDark,
        width: 1,
        alpha: 0.85,
      });

      // Corner rivets
      const rPad = 7;
      for (const [rx, ry] of [
        [rPad, rPad],
        [colW - rPad, rPad],
        [rPad, cellH - rPad],
        [colW - rPad, cellH - rPad],
      ]) {
        g.circle(rx, ry, 2.2).fill({ color: HEX.brassDark });
        g.circle(rx - 0.5, ry - 0.5, 0.9).fill({ color: HEX.brassLight });
      }

      // Top-left SlugMood badge inside the frame
      const badgeFont = Math.max(9, Math.min(11, Math.round(10.5 * this.lastUiScale)));
      const badgeW = Math.min(colW - 16, Math.max(48, Math.round(moodLabel.length * badgeFont * 0.72 + 12)));
      const badgeH = Math.max(14, Math.round(17 * this.lastUiScale));
      g.roundRect(6, 5, badgeW, badgeH, 2)
        .fill({ color: isAngered ? HEX.censorRedDark : HEX.charcoal, alpha: 0.96 })
        .stroke({ color: frameColor, width: 1.2 });
      wrap.addChild(g);

      wrap.addChild(
        makeText(
          moodLabel,
          {
            fontSize: badgeFont,
            fontWeight: 'bold',
            letterSpacing: 0.6,
            fill: isAngered ? HEX.newsprint : frameColor,
          },
          6 + badgeW / 2,
          5 + badgeH / 2,
        ),
      );

      wrap.eventMode = 'static';
      wrap.cursor = 'pointer';
      wrap.on('pointerover', () => {
        this.showLivingSlugTooltip(slug, cellX + colW + 8, cellY);
      });
      wrap.on('pointerout', () => {
        if (this.pinnedSlugTooltipId !== slug.slugId) {
          this.slugTooltipLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
        }
      });
      wrap.on('pointertap', () => {
        this.juice.audio.playTickerClick();
        if (this.pinnedSlugTooltipId === slug.slugId) {
          this.pinnedSlugTooltipId = null;
          this.slugTooltipLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
        } else {
          this.pinnedSlugTooltipId = slug.slugId;
          this.showLivingSlugTooltip(slug, cellX + colW + 8, cellY);
        }
      });

      if (this.pinnedSlugTooltipId === slug.slugId) {
        pinnedStillPresent = { slug, cx: cellX + colW + 8, cy: cellY };
      }

      this.slugOverlayLayer.addChild(wrap);
    }

    if (pinnedStillPresent) {
      this.showLivingSlugTooltip(
        pinnedStillPresent.slug,
        pinnedStillPresent.cx,
        pinnedStillPresent.cy,
      );
    } else if (this.pinnedSlugTooltipId !== null) {
      this.pinnedSlugTooltipId = null;
    }
  }

  private showLivingSlugTooltip(
    slug: LivingSlugInstance,
    preferredX: number,
    preferredY: number,
  ): void {
    this.slugTooltipLayer.removeChildren().forEach((c) => c.destroy({ children: true }));
    const isAngered = slug.angered || slug.mood === 'angered';
    const moodLabel = isAngered ? 'ANGERED' : slug.mood.toUpperCase();
    const effectText = isAngered
      ? slug.def.angeredEffectDescription
      : slug.def.effectDescription;
    const tipW = 290;
    const hasSpeech = Boolean(slug.speechLine);
    const tipH = hasSpeech ? 136 : 104;

    const tx =
      preferredX + tipW <= this.lastWidth - 16
        ? preferredX
        : Math.max(16, preferredX - tipW - 150);
    const ty = Math.max(46, Math.min(this.lastHeight - tipH - 46, preferredY));

    drawBrassPanel(this.slugTooltipLayer, tx, ty, tipW, tipH, {
      fill: HEX.charcoal,
      border: isAngered ? HEX.censorRed : HEX.brass,
      borderWidth: 2,
    });

    const colTag = slug.cell
      ? `COL ${ROMAN_COLS[slug.cell.col] ?? slug.cell.col + 1} ROW ${slug.cell.row + 1}`
      : 'UNBOUND';
    this.slugTooltipLayer.addChild(
      makeText(
        slug.def.name.toUpperCase(),
        {
          fontFamily: FONT_STACK.serif,
          fontSize: 13,
          fontWeight: 'bold',
          letterSpacing: 0.7,
          fill: HEX.amber,
        },
        tx + 12,
        ty + 14,
        0,
        0,
      ),
    );
    this.slugTooltipLayer.addChild(
      makeText(
        `${moodLabel}  |  ${colTag}`,
        {
          fontSize: 10,
          fontWeight: 'bold',
          letterSpacing: 0.7,
          fill: isAngered ? HEX.censorRed : HEX.brassLight,
        },
        tx + 12,
        ty + 33,
        0,
        0,
      ),
    );
    this.slugTooltipLayer.addChild(
      makeText(
        effectText,
        {
          fontSize: 11,
          fill: HEX.newsprint,
          wordWrap: true,
          wordWrapWidth: tipW - 24,
          lineHeight: 14,
        },
        tx + 12,
        ty + 52,
        0,
        0,
      ),
    );
    if (slug.speechLine) {
      this.slugTooltipLayer.addChild(
        makeText(
          `"${slug.speechLine}"`,
          {
            fontFamily: FONT_STACK.serif,
            fontSize: 11,
            fontStyle: 'italic',
            fill: HEX.amber,
            wordWrap: true,
            wordWrapWidth: tipW - 24,
            lineHeight: 14,
          },
          tx + 12,
          ty + 96,
          0,
          0,
        ),
      );
    }
  }

  private refreshQueuedIndicator(): void {
    const lamp = this.queuedLamp;
    const label = this.queuedText;
    if (!lamp || !label) return;
    const { x, y, w, h } = this.queuedLampPos;
    lamp.clear();
    if (this.pullQueued) {
      lamp
        .roundRect(x, y, w, h, 3)
        .fill({ color: HEX.lampHot })
        .stroke({ color: HEX.newsprint, width: 1.4 });
      label.visible = true;
      label.text = 'QUEUED';
      label.style.fill = HEX.trueBlack;
    } else {
      lamp
        .roundRect(x, y, w, h, 3)
        .fill({ color: HEX.trueBlack, alpha: 0.72 })
        .stroke({ color: HEX.brassDark, width: 1.2 });
      label.visible = true;
      label.text = 'READY';
      label.style.fill = HEX.brassLight;
    }
  }

  private drawCycleCommitModal(
    state: GameState,
    cabinetX: number,
    bodyY: number,
    cabinetW: number,
    bodyH: number,
  ): void {
    const dim = new Graphics();
    dim.rect(cabinetX, bodyY, cabinetW, bodyH).fill({ color: HEX.trueBlack, alpha: 0.78 });
    this.modalLayer.addChild(dim);

    const mw = Math.min(720, cabinetW - 36);
    const mh = Math.min(286, bodyH - 28);
    const mx = cabinetX + (cabinetW - mw) / 2;
    const my = bodyY + (bodyH - mh) / 2;

    // Physical Editor's Work-Order Sheet resting inside press bed
    const sheet = new Graphics();
    sheet.roundRect(mx + 6, my + 8, mw, mh, 3).fill({ color: HEX.trueBlack, alpha: 0.75 });
    sheet
      .roundRect(mx, my, mw, mh, 2)
      .fill({ color: HEX.newsprint })
      .stroke({ color: HEX.brassDark, width: 2.5 });
    sheet.rect(mx + 10, my + 12, mw - 20, mh - 22).stroke({
      color: HEX.ironDark,
      width: 1,
      alpha: 0.45,
    });
    sheet
      .roundRect(mx + mw / 2 - 64, my - 10, 128, 20, 3)
      .fill({ color: HEX.brass })
      .stroke({ color: HEX.ironDark, width: 1.8 });
    sheet.rect(mx + mw / 2 - 52, my - 7, 104, 4).fill({ color: HEX.lampHot, alpha: 0.55 });
    this.modalLayer.addChild(sheet);

    const snap = this.engine.getJamSnapshot?.();
    const isOpening = state.pullHistoryCount === 0 && state.editionNumber === 1;
    const missedLastCheck =
      snap?.lastProofCheckPassed === false &&
      state.phase === 'cycle_select' &&
      state.pullHistoryCount > 0;
    const passedLastCheck =
      state.phase === 'between_cycles' && snap?.lastProofCheckPassed !== false;
    const surplus =
      typeof snap?.lastSurplusScrip === 'number' &&
      snap.lastSurplusScrip > 0 &&
      state.cycle.cycleNumber === 1
        ? snap.lastSurplusScrip
        : 0;

    const headerTitle = missedLastCheck
      ? `PROOF CHECK MISSED — CYCLE ${state.cycle.cycleNumber} ORDER`
      : passedLastCheck
        ? `PROOF CHECK PASSED — CYCLE ${state.cycle.cycleNumber} ORDER`
        : `${state.quota.editionTitle} — CYCLE ${state.cycle.cycleNumber} ORDER`;

    const subtitle = missedLastCheck
      ? `DUE: ${state.cycle.currentCheckpointTarget} IMP | REGROUP AT BENCH OR COMMIT`
      : passedLastCheck
        ? `DUE: ${state.cycle.currentCheckpointTarget} IMP | CRUCIBLE & SHOP OPEN`
        : surplus > 0
          ? `DUE: ${state.cycle.currentCheckpointTarget} IMP | +${surplus} SCRIP SURPLUS`
          : isOpening
            ? 'MATCH GLYPHS ON 5x3 PRESS | MISS A CHECK, FEED A FINGER'
            : `DUE: ${state.cycle.currentCheckpointTarget} IMP | SIGN ORDER TO UNLOCK LEVER`;

    this.modalLayer.addChild(
      makeText(
        headerTitle,
        {
          fontFamily: FONT_STACK.serif,
          fontSize: this.scaleFont(20),
          fontWeight: 'bold',
          letterSpacing: 1,
          fill: missedLastCheck ? HEX.censorRedDark : HEX.ironDark,
          wordWrap: true,
          wordWrapWidth: mw - 36,
          align: 'center',
        },
        mx + mw / 2,
        my + Math.round(mh * 0.11),
      ),
    );
    this.modalLayer.addChild(
      makeText(
        subtitle,
        {
          fontSize: this.scaleFont(14),
          fontWeight: 'bold',
          fill: HEX.censorRedDark,
          letterSpacing: 0.4,
          wordWrap: true,
          wordWrapWidth: mw - 42,
          align: 'center',
        },
        mx + mw / 2,
        my + Math.round(mh * 0.21),
      ),
    );

    // Active Clamp Jam-Heat Readout Bar (strictly from engine snapshot, standby when undefined)
    const clampParts: string[] = [];
    if (typeof snap?.clampsOwned === 'number' && typeof snap?.clampsMax === 'number') {
      clampParts.push(`CLAMPS ${snap.clampsOwned}/${snap.clampsMax}`);
    } else if (typeof snap?.clampsOwned === 'number') {
      clampParts.push(`CLAMPS ${snap.clampsOwned}`);
    }
    if (typeof snap?.holdHeatPerClamp === 'number') {
      clampParts.push(`+${Math.round(snap.holdHeatPerClamp * 100)}% HEAT/CLAMP`);
    }
    if (typeof snap?.holdJamChance === 'number') {
      clampParts.push(`JAM ${Math.round(snap.holdJamChance * 100)}%`);
    }
    const clampText =
      clampParts.length > 0
        ? clampParts.join('  |  ')
        : snap?.clampReadout
          ? snap.clampReadout.replace(/\u2014/g, '--')
          : 'CLAMP HEAT: STANDBY';
    const clampIsHot = typeof snap?.holdJamChance === 'number' && snap.holdJamChance >= 0.2;

    const clampBarY = my + Math.round(mh * 0.28);
    const clampBarH = Math.max(22, Math.round(28 * this.lastUiScale));
    const clampG = new Graphics();
    clampG
      .roundRect(mx + 24, clampBarY, mw - 48, clampBarH, 2)
      .fill({ color: clampIsHot ? HEX.censorRedDark : HEX.charcoal })
      .stroke({ color: clampIsHot ? HEX.censorRed : HEX.brass, width: 1.5 });
    this.modalLayer.addChild(clampG);
    this.modalLayer.addChild(
      makeText(
        clampText,
        {
          fontSize: this.scaleFont(13),
          fontWeight: 'bold',
          letterSpacing: 0.8,
          fill: clampParts.length > 0 || snap?.clampReadout ? (clampIsHot ? HEX.newsprint : HEX.amber) : HEX.brassLight,
        },
        mx + mw / 2,
        clampBarY + clampBarH / 2,
      ),
    );

    const modes = state.cycle.availableModes;
    const gap = 18;
    const cardW = (mw - 48 - gap * Math.max(0, modes.length - 1)) / Math.max(1, modes.length);
    const cardY = clampBarY + clampBarH + 8;
    const cardH = mh - (cardY - my) - 12;

    modes.forEach((cfg, idx) => {
      const cx = mx + 24 + idx * (cardW + gap);
      const isShort = cfg.mode === 'short_edition';
      const extraInk = isShort ? state.hands.penalties.shortEditionExtraInkPerPull : 0;
      const totalInk = cfg.inkCostPerPull + extraInk;
      const cap = state.hands.penalties.maxPullsPerCycleCap;
      const pulls = cap !== null ? Math.min(cfg.pulls, cap) : cfg.pulls;

      const cg = new Graphics();
      cg.roundRect(cx, cardY, cardW, cardH, 3)
        .fill({ color: HEX.gauzeDirty, alpha: 0.96 })
        .stroke({
          color: isShort ? HEX.censorRedDark : HEX.ironDark,
          width: isShort ? 2.2 : 1.8,
        });
      const stripH = Math.max(18, Math.round(22 * this.lastUiScale));
      cg.roundRect(cx + 1, cardY + 1, cardW - 2, stripH, 2).fill({
        color: isShort ? HEX.censorRedDark : HEX.ironDark,
      });
      this.modalLayer.addChild(cg);

      this.modalLayer.addChild(
        makeText(
          isShort ? 'SHORT EDITION -- HIGH RISK' : 'FULL PRESS -- STANDARD RUN',
          {
            fontSize: this.scaleFont(11.5),
            fontWeight: 'bold',
            letterSpacing: 0.7,
            fill: isShort ? HEX.newsprint : HEX.amber,
          },
          cx + cardW / 2,
          cardY + 1 + stripH / 2,
        ),
      );

      this.modalLayer.addChild(
        makeText(
          `${pulls} PULLS  |  +${cfg.stampReward} STAMP${cfg.stampReward === 1 ? '' : 'S'}`,
          { fontSize: this.scaleFont(17), fontWeight: 'bold', fill: HEX.ironDark },
          cx + cardW / 2,
          cardY + Math.round(cardH * 0.29),
        ),
      );
      this.modalLayer.addChild(
        makeText(
          extraInk > 0
            ? `INK: ${totalInk}/PULL (+${extraInk} HAND)`
            : `INK: ${totalInk}/PULL`,
          {
            fontSize: this.scaleFont(13),
            fontWeight: 'bold',
            fill: extraInk > 0 ? HEX.censorRedDark : HEX.brassDark,
          },
          cx + cardW / 2,
          cardY + Math.round(cardH * 0.44),
        ),
      );
      this.modalLayer.addChild(
        makeText(
          cfg.riskNote,
          {
            fontSize: this.scaleFont(12.5),
            fill: isShort || extraInk > 0 ? HEX.censorRedDark : HEX.ironPanel,
            wordWrap: true,
            wordWrapWidth: cardW - 20,
            align: 'center',
            lineHeight: 13,
          },
          cx + cardW / 2,
          cardY + Math.round(cardH * 0.59),
        ),
      );
      const btnH = Math.max(30, Math.round(40 * this.lastUiScale));
      this.modalLayer.addChild(
        makeBrassButton(cfg.label, cx + 14, cardY + cardH - btnH - 8, cardW - 28, btnH, {
          active: true,
          danger: isShort,
          fontSize: this.scaleFont(17),
          onClick: () => this.engine.selectCycleMode(cfg.mode),
        }),
      );
    });
  }

  private drawGuillotineChoiceModal(
    state: GameState,
    cabinetX: number,
    bodyY: number,
    cabinetW: number,
    bodyH: number,
  ): void {
    const dim = new Graphics();
    dim.rect(cabinetX, bodyY, cabinetW, bodyH).fill({ color: HEX.trueBlack, alpha: 0.84 });
    this.modalLayer.addChild(dim);

    const mw = Math.min(700, cabinetW - 36);
    const mh = Math.min(276, bodyH - 28);
    const mx = cabinetX + (cabinetW - mw) / 2;
    const my = bodyY + (bodyH - mh) / 2;
    drawBrassPanel(this.modalLayer, mx, my, mw, mh, {
      fill: HEX.charcoal,
      border: HEX.censorRed,
      borderWidth: 3,
    });

    this.modalLayer.addChild(
      makeText(
        'PROOF CHECK MISSED — FEED THE CLAMP',
        {
          fontFamily: FONT_STACK.serif,
          fontSize: this.scaleFont(22),
          fontWeight: 'bold',
          letterSpacing: 1.5,
          fill: HEX.censorRed,
          wordWrap: true,
          wordWrapWidth: mw - 36,
          align: 'center',
        },
        mx + mw / 2,
        my + Math.round(mh * 0.16),
      ),
    );
    const bloodPct = Math.round(state.hands.bloodInkPerFinger * 100);
    this.modalLayer.addChild(
      makeText(
        `CHOPS: ${state.cycle.pendingGuillotineChops} · BLOOD INK +${bloodPct}% MULT / FINGER`,
        {
          fontSize: this.scaleFont(17),
          fontWeight: 'bold',
          fill: HEX.amber,
          letterSpacing: 0.6,
        },
        mx + mw / 2,
        my + Math.round(mh * 0.31),
      ),
    );

    const cardW = (mw - 56) / 2;
    const cardY = my + Math.round(mh * 0.42);
    const cardH = mh - (cardY - my) - 18;

    this.drawChoiceHandCard(
      mx + 20,
      cardY,
      cardW,
      cardH,
      '[L] LEFT HAND',
      state.hands.leftDigitStatuses,
      `${state.hands.leftFingers}/5 · LOCKS DIES`,
      state.hands.leftFingers <= 0,
      () => this.chooseGuillotineHandShortcut('left'),
    );
    this.drawChoiceHandCard(
      mx + 36 + cardW,
      cardY,
      cardW,
      cardH,
      '[R] RIGHT HAND',
      state.hands.rightDigitStatuses,
      `${state.hands.rightFingers}/5 · DRAGS LEVER`,
      state.hands.rightFingers <= 0,
      () => this.chooseGuillotineHandShortcut('right'),
    );
  }

  private drawChoiceHandCard(
    x: number,
    y: number,
    w: number,
    h: number,
    buttonLabel: string,
    statuses: readonly FingerStatus[],
    warningText: string,
    disabled: boolean,
    onClick: () => void,
  ): void {
    const g = new Graphics();
    g.roundRect(x, y, w, h, 3)
      .fill({ color: HEX.ironDark })
      .stroke({ color: disabled ? HEX.brassDark : HEX.censorRedDark, width: 1.8 });
    this.modalLayer.addChild(g);

    const pipGap = Math.max(20, Math.round(28 * this.lastUiScale));
    const pipStartX = x + w / 2 - pipGap * 2;
    const pipY = y + Math.round(h * 0.2);
    const pipG = new Graphics();
    statuses.forEach((st, i) => {
      const px = pipStartX + i * pipGap;
      if (st === 'intact') {
        pipG
          .circle(px, pipY, 7)
          .fill({ color: HEX.skinLight })
          .stroke({ color: HEX.amber, width: 1.4 });
      } else if (st === 'brass_splint') {
        pipG
          .roundRect(px - 6, pipY - 7, 12, 14, 2)
          .fill({ color: HEX.brass })
          .stroke({ color: HEX.lampHot, width: 1.4 });
      } else {
        pipG
          .moveTo(px - 6, pipY - 6)
          .lineTo(px + 6, pipY + 6)
          .stroke({ color: HEX.censorRed, width: 2.4 });
        pipG
          .moveTo(px + 6, pipY - 6)
          .lineTo(px - 6, pipY + 6)
          .stroke({ color: HEX.censorRed, width: 2.4 });
      }
    });
    this.modalLayer.addChild(pipG);

    this.modalLayer.addChild(
      makeText(
        warningText,
        {
          fontSize: this.scaleFont(16),
          fontWeight: 'bold',
          fill: disabled ? HEX.newsprintDim : HEX.brassLight,
        },
        x + w / 2,
        y + Math.round(h * 0.44),
      ),
    );
    const btnH = Math.max(32, Math.round(42 * this.lastUiScale));
    this.modalLayer.addChild(
      makeBrassButton(buttonLabel, x + 16, y + h - btnH - 10, w - 32, btnH, {
        danger: true,
        disabled,
        fontSize: this.scaleFont(18),
        onClick,
      }),
    );
  }

  public tick(deltaSec: number): void {
    this.atmosClock += deltaSec;

    // Gentle void presence glint, dust motes, and molten-pot heat embers
    if (!this.reducedFlashing) {
      this.drawVoidGlint();
      for (const m of this.dustMotes) {
        m.y -= m.speedY * deltaSec;
        m.x += Math.sin(this.atmosClock * 0.6 + m.phase) * m.driftX * deltaSec;
        if (m.y < 14) {
          m.y = this.lastHeight * 0.78;
        }
      }
      this.drawDustMotes();

      if (this.potEmbers.length < 10 && this.nextPotRand() < deltaSec * 6) {
        this.potEmbers.push({
          x: this.potCenter.x + (this.nextPotRand() - 0.5) * this.potCenter.r * 1.1,
          y: this.potCenter.y + (this.nextPotRand() - 0.5) * this.potCenter.r * 0.4,
          vx: (this.nextPotRand() - 0.5) * 14,
          vy: -26 - this.nextPotRand() * 34,
          r: 1.4 + this.nextPotRand() * 2.2,
          life: 0,
          maxLife: 0.75 + this.nextPotRand() * 0.7,
        });
      }
      const aliveEmbers: FurnaceEmber[] = [];
      for (const e of this.potEmbers) {
        e.life += deltaSec;
        e.x += e.vx * deltaSec;
        e.y += e.vy * deltaSec;
        if (e.life < e.maxLife) aliveEmbers.push(e);
      }
      this.potEmbers = aliveEmbers;
      this.drawPotGlowAndEmbers();
    }

    // Update hot cast lead slug ejection animation & billowing steam puffs
    let redrawGalley = false;
    if (this.slugAnim.active) {
      this.slugAnim.timer += deltaSec;
      redrawGalley = true;
      if (this.slugAnim.timer >= this.slugAnim.duration) {
        this.slugAnim.active = false;
      }
    }
    if (this.steamParticles.length > 0) {
      redrawGalley = true;
      const aliveSteam: SteamPuff[] = [];
      for (const puff of this.steamParticles) {
        puff.life += deltaSec;
        puff.x += puff.vx * deltaSec;
        puff.y += puff.vy * deltaSec;
        puff.r += deltaSec * 9;
        if (puff.life < puff.maxLife) aliveSteam.push(puff);
      }
      this.steamParticles = aliveSteam;
    }
    if (redrawGalley) {
      this.drawSlugAndSteam();
    }

    if (this.leverPullAnim > 0) {
      const drag = this.lastState?.hands.penalties.leverDragFactor ?? 1;
      this.leverPullAnim = Math.max(0, this.leverPullAnim - (deltaSec * 2.6) / drag);
      const swing = Math.sin(this.leverPullAnim * Math.PI);
      if (this.leverArmPivot) {
        this.leverArmPivot.rotation = swing * 0.85;
      }
      this.hands.setLeverThrow(swing);
    } else if (this.pullQueued) {
      if (this.leverArmPivot) {
        this.leverArmPivot.rotation = 0.18;
      }
      if (this.queuedLamp && !this.reducedFlashing) {
        this.queuedLamp.alpha = 0.78 + Math.sin(this.atmosClock * 14) * 0.22;
      }
      this.hands.setLeverThrow(0.14);
    } else {
      if (this.leverArmPivot) {
        this.leverArmPivot.rotation = 0;
      }
      if (this.queuedLamp) {
        this.queuedLamp.alpha = 1;
      }
      this.hands.setLeverThrow(0);
    }

    if (this.reactionTimer > 0) {
      this.reactionTimer = Math.max(0, this.reactionTimer - deltaSec);
      if (this.reactionGroup) this.reactionGroup.alpha = Math.min(1, this.reactionTimer / 0.6);
      if (this.reactionTimer <= 0 && this.reactionGroup) {
        this.reactionGroup.destroy({ children: true });
        this.reactionGroup = null;
      }
    }
    if (this.quotaRevealTimer > 0) {
      this.quotaRevealTimer = Math.max(0, this.quotaRevealTimer - deltaSec);
      if (this.quotaRevealGroup) {
        this.quotaRevealGroup.alpha = Math.min(1, this.quotaRevealTimer / 0.6);
      }
      if (this.quotaRevealTimer <= 0 && this.quotaRevealGroup) {
        this.quotaRevealGroup.destroy({ children: true });
        this.quotaRevealGroup = null;
      }
    }
    if (this.decreeStampTimer > 0) {
      this.decreeStampTimer = Math.max(0, this.decreeStampTimer - deltaSec);
      if (this.decreeStampGroup) {
        this.decreeStampGroup.alpha = Math.min(1, this.decreeStampTimer / 0.6);
      }
      if (this.decreeStampTimer <= 0 && this.decreeStampGroup) {
        this.decreeStampGroup.destroy({ children: true });
        this.decreeStampGroup = null;
      }
    }
    if (this.holdRefusalTimer > 0) {
      this.holdRefusalTimer = Math.max(0, this.holdRefusalTimer - deltaSec);
      if (this.holdRefusalGroup) {
        this.holdRefusalGroup.alpha = Math.min(1, this.holdRefusalTimer / 0.45);
      }
      if (this.holdRefusalTimer <= 0 && this.holdRefusalGroup) {
        this.holdRefusalGroup.destroy({ children: true });
        this.holdRefusalGroup = null;
      }
    }

    this.pressAnimator.tick(deltaSec);
    this.hands.tick(deltaSec);
  }

  public destroy(): void {
    this.unsubscribeEngine();
    this.unsubscribeJam?.();
    this.pressAnimator.destroy();
    this.hands.destroy();
    this.view.destroy({ children: true });
  }
}
