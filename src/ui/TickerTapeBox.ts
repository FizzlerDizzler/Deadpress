import type { AudioBus } from '../audio/audioBus';
import type { GameState, TickerMessage } from '../contracts';

/**
 * Tactile 1920s Brass Ticker-Tape Printer & Expandable Paper-Tape Dialogue Box.
 *
 * - Displays the latest Ticker-Tape line with typewriter reveal & telegraph clicks.
 * - `TAPE LOG [T]` unfurls an aged-newsprint paper-tape feed of recent messages
 *   alongside the active Living Slugs Roster read dynamically from `state.livingSlugs`.
 */
export class TickerTapeBox {
  public readonly root: HTMLElement;
  private readonly audio: AudioBus;
  private readonly speakerEl: HTMLSpanElement;
  private readonly textEl: HTMLSpanElement;
  private readonly logBtn: HTMLButtonElement;
  private readonly drawerEl: HTMLElement;
  private readonly slugsListEl: HTMLDivElement;
  private readonly messagesEl: HTMLDivElement;

  private lastTickerId: string | null = null;
  private reducedFlashing = false;
  private logOpen = false;
  private typewriterTimer: number | null = null;
  private lastLogSignature = '';

  public constructor(audio: AudioBus, jamMode = false) {
    this.audio = audio;

    this.root = document.createElement('footer');
    this.root.className = 'dp-ticker-bar';

    const tag = document.createElement('span');
    tag.className = 'dp-ticker-tag';
    tag.textContent = 'TICKER';

    this.speakerEl = document.createElement('span');
    this.speakerEl.className = 'dp-ticker-speaker';

    this.textEl = document.createElement('span');
    this.textEl.className = 'dp-ticker-text';
    this.textEl.setAttribute('role', 'status');
    this.textEl.setAttribute('aria-live', 'polite');

    this.logBtn = document.createElement('button');
    this.logBtn.type = 'button';
    this.logBtn.className = 'dp-tape-log-btn';
    this.logBtn.textContent = 'TAPE LOG [T]';
    this.logBtn.setAttribute('aria-expanded', 'false');
    this.logBtn.addEventListener('click', () => this.toggleLog());

    const keyHint = document.createElement('span');
    keyHint.className = 'dp-key-hint';
    keyHint.textContent = jamMode
      ? 'A / D SWIVEL · 1-3 WALL · SPACE PULL'
      : 'A / D SWIVEL · 1-4 WALL · SPACE PULL';

    this.root.append(tag, this.speakerEl, this.textEl, this.logBtn, keyHint);

    // Expandable aged-newsprint paper-tape drawer mounted directly above footer
    this.drawerEl = document.createElement('section');
    this.drawerEl.className = 'dp-tape-drawer';
    this.drawerEl.hidden = true;
    this.drawerEl.setAttribute('aria-label', 'Ticker-Tape Log and Living Slugs');

    const header = document.createElement('div');
    header.className = 'dp-tape-header';
    const title = document.createElement('span');
    title.className = 'dp-tape-title';
    title.textContent = 'PAPER-TAPE TRANSCRIPT & LIVING SLUGS';
    const closeBtn = document.createElement('button');
    closeBtn.type = 'button';
    closeBtn.className = 'dp-tape-close';
    closeBtn.textContent = 'CLOSE [T]';
    closeBtn.addEventListener('click', () => this.toggleLog());
    header.append(title, closeBtn);

    this.slugsListEl = document.createElement('div');
    this.slugsListEl.className = 'dp-slugs-roster';

    this.messagesEl = document.createElement('div');
    this.messagesEl.className = 'dp-tape-messages';

    this.drawerEl.append(header, this.slugsListEl, this.messagesEl);
    this.root.appendChild(this.drawerEl);
  }

  public isLogOpen(): boolean {
    return this.logOpen;
  }

  public closeLog(): void {
    if (!this.logOpen) return;
    this.logOpen = false;
    this.drawerEl.hidden = true;
    this.logBtn.classList.remove('is-active');
    this.logBtn.setAttribute('aria-expanded', 'false');
  }

  public toggleLog(): void {
    this.audio.unlock();
    this.audio.playTickerClick();
    this.logOpen = !this.logOpen;
    this.drawerEl.hidden = !this.logOpen;
    this.logBtn.classList.toggle('is-active', this.logOpen);
    this.logBtn.setAttribute('aria-expanded', String(this.logOpen));
    if (this.logOpen) {
      this.messagesEl.scrollTop = this.messagesEl.scrollHeight;
    }
  }

  public update(state: GameState): void {
    this.reducedFlashing = state.settings.reducedFlashing;

    const latest: TickerMessage | undefined = state.tickerLog[state.tickerLog.length - 1];
    if (latest && latest.id !== this.lastTickerId) {
      this.lastTickerId = latest.id;
      this.speakerEl.textContent = `${latest.speakerLabel}:`;
      this.root.dataset.tone = latest.tone;
      this.playTypewriter(latest.text);
    } else if (!latest) {
      const fb = this.deriveFallback(state);
      const fbKey = `fb:${fb.speaker}:${fb.text}`;
      if (fbKey !== this.lastTickerId) {
        this.lastTickerId = fbKey;
        this.speakerEl.textContent = `${fb.speaker}:`;
        this.root.dataset.tone = fb.tone;
        this.playTypewriter(fb.text);
      }
    }

    const sig = `${state.tickerLog.length}:${latest?.id ?? this.lastTickerId ?? ''}:${state.livingSlugs
      .map((s) => `${s.slugId}-${s.mood}-${s.angered}`)
      .join(',')}`;
    if (sig !== this.lastLogSignature) {
      this.lastLogSignature = sig;
      this.renderSlugsRoster(state);
      this.renderTapeMessages(state.tickerLog);
    }
  }

  private deriveFallback(state: GameState): {
    speaker: string;
    text: string;
    tone: TickerMessage['tone'];
  } {
    if (state.phase === 'cycle_select') {
      return {
        speaker: 'CHIEF EDITOR',
        text: `${state.quota.editionTitle} — COMMIT CYCLE ${state.cycle.cycleNumber} (${state.cycle.currentCheckpointTarget} IMP CHECK).`,
        tone: 'neutral',
      };
    }
    if (state.phase === 'between_cycles') {
      return {
        speaker: 'LINOTYPE',
        text: `PROOF CHECK PASSED. SWIVEL OPEN OR COMMIT CYCLE ${state.cycle.cycleNumber}.`,
        tone: 'triumph',
      };
    }
    if (state.phase === 'guillotine_choice') {
      return {
        speaker: 'GUILLOTINE CLAMP',
        text: 'PROOF CHECK MISSED. SELECT LEFT OR RIGHT HAND.',
        tone: 'danger',
      };
    }
    if (state.phase === 'game_over') {
      return {
        speaker: 'CHIEF EDITOR',
        text: 'OPERATOR UNFIT — DISPATCHING REPLACEMENT.',
        tone: 'danger',
      };
    }
    if (state.phase === 'true_ending') {
      return {
        speaker: 'MASTER OVERRIDE',
        text: 'FINAL EDITION PRINTED — CHIEF EDITOR DISCONNECTED.',
        tone: 'triumph',
      };
    }
    const pull = state.lastPull;
    if (!pull) {
      return {
        speaker: 'LINOTYPE',
        text: `CYCLE ${state.cycle.cycleNumber} READY — ${state.cycle.pullsRemaining} PULLS REMAINING.`,
        tone: 'neutral',
      };
    }
    if (pull.leverJammed) {
      return { speaker: 'IMPRESSION LEVER', text: 'LEVER JAMMED — PULL AGAIN.', tone: 'warning' };
    }
    if (pull.triggeredBlackout) {
      return {
        speaker: pull.blackoutBypassedByDieId ? 'BYPASS FUSE' : 'CENSOR BLACKOUT',
        text: pull.blackoutBypassedByDieId
          ? 'BLACKOUT ABSORBED — BONUS PULLS GRANTED.'
          : `${pull.impressionsBurned} UNBANKED IMPRESSIONS BURNED.`,
        tone: pull.blackoutBypassedByDieId ? 'warning' : 'danger',
      };
    }
    if (pull.patternHits.length > 0) {
      return {
        speaker: 'PROOF SHEET',
        text: `+${pull.totalImpressions} IMP ACROSS ${pull.patternHits.length} PATTERN${pull.patternHits.length > 1 ? 'S' : ''}.`,
        tone: 'triumph',
      };
    }
    return {
      speaker: 'LINOTYPE',
      text:
        pull.pityValveBonus > 0
          ? `DEAD PULL. STEAM RELIEF +${pull.pityValveBonus} PRESSURE.`
          : 'DEAD PULL — NO PATTERNS.',
      tone: 'neutral',
    };
  }

  private renderSlugsRoster(state: GameState): void {
    this.slugsListEl.replaceChildren();
    if (state.livingSlugs.length === 0) {
      const empty = document.createElement('div');
      empty.className = 'dp-slug-empty';
      empty.textContent = 'NO LIVING SLUGS SLOTTED — Check Wall 3 Dispatch routes.';
      this.slugsListEl.appendChild(empty);
      return;
    }
    for (const slug of state.livingSlugs) {
      const card = document.createElement('div');
      card.className = `dp-slug-card${slug.angered ? ' is-angered' : ''}`;
      const nameRow = document.createElement('div');
      nameRow.className = 'dp-slug-name-row';
      const name = document.createElement('span');
      name.className = 'dp-slug-name';
      name.textContent = slug.def.name.toUpperCase();
      const mood = document.createElement('span');
      mood.className = 'dp-slug-mood';
      mood.textContent = slug.angered ? 'ANGERED' : slug.mood.toUpperCase();
      nameRow.append(name, mood);

      const desc = document.createElement('div');
      desc.className = 'dp-slug-desc';
      desc.textContent = slug.angered
        ? slug.def.angeredEffectDescription
        : slug.def.effectDescription;

      card.append(nameRow, desc);
      this.slugsListEl.appendChild(card);
    }
  }

  private renderTapeMessages(log: readonly TickerMessage[]): void {
    this.messagesEl.replaceChildren();
    for (const msg of log) {
      const line = document.createElement('div');
      line.className = 'dp-tape-line';
      line.dataset.tone = msg.tone;

      const sp = document.createElement('span');
      sp.className = 'dp-tape-line-speaker';
      sp.textContent = msg.speakerLabel;

      const body = document.createElement('span');
      body.className = 'dp-tape-line-text';
      body.textContent = msg.text;

      line.append(sp, body);
      this.messagesEl.appendChild(line);
    }
    if (this.logOpen) {
      this.messagesEl.scrollTop = this.messagesEl.scrollHeight;
    }
  }

  private playTypewriter(fullText: string): void {
    if (this.typewriterTimer !== null) {
      window.clearInterval(this.typewriterTimer);
      this.typewriterTimer = null;
    }
    if (this.reducedFlashing || fullText.length === 0) {
      this.textEl.textContent = fullText;
      return;
    }
    let cursor = 0;
    let tickCount = 0;
    this.textEl.textContent = '';
    this.typewriterTimer = window.setInterval(() => {
      cursor = Math.min(fullText.length, cursor + 2);
      this.textEl.textContent = fullText.slice(0, cursor);
      tickCount += 1;
      if (tickCount % 3 === 1) {
        this.audio.playTickerClick();
      }
      if (cursor >= fullText.length && this.typewriterTimer !== null) {
        window.clearInterval(this.typewriterTimer);
        this.typewriterTimer = null;
      }
    }, 18);
  }

  public destroy(): void {
    if (this.typewriterTimer !== null) {
      window.clearInterval(this.typewriterTimer);
      this.typewriterTimer = null;
    }
    this.root.remove();
  }
}
