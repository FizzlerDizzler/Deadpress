import type { AudioBus } from '../audio/audioBus';
import type { GameState, HeadlineReveal, JamRunSnapshot } from '../contracts';

export interface HeadlineBroadsheetCallbacks {
  onDismiss: () => void;
  onOpenShop: () => void;
  onNewShift: () => void;
}

/**
 * Screenshot-worthy 1920s Front-Page Propaganda Newspaper Broadsheet reveal.
 * Displays the absurd headline composed from the Edition's stamped pattern hits
 * with aged newsprint stock, lead-type word slugs, and a censor-red rubber stamp.
 */
export class HeadlineBroadsheet {
  public readonly root: HTMLDivElement;
  private readonly audio: AudioBus;
  private readonly callbacks: HeadlineBroadsheetCallbacks;

  private readonly earLeftEl: HTMLSpanElement;
  private readonly earCenterEl: HTMLSpanElement;
  private readonly earRightEl: HTMLSpanElement;
  private readonly deckPrimaryEl: HTMLDivElement;
  private readonly deckSecondaryEl: HTMLDivElement;
  private readonly slugsRowEl: HTMLDivElement;
  private readonly stampEl: HTMLDivElement;
  private readonly statsEl: HTMLDivElement;
  private readonly primaryBtn: HTMLButtonElement;
  private readonly secondaryBtn: HTMLButtonElement;

  private open = false;
  private isFinal = false;

  public constructor(host: HTMLElement, audio: AudioBus, callbacks: HeadlineBroadsheetCallbacks) {
    this.audio = audio;
    this.callbacks = callbacks;

    this.root = document.createElement('div');
    this.root.className = 'dp-broadsheet-backdrop';
    this.root.hidden = true;
    this.root.setAttribute('role', 'dialog');
    this.root.setAttribute('aria-modal', 'true');
    this.root.setAttribute('aria-label', 'Front Page Headline Reveal');

    const sheet = document.createElement('article');
    sheet.className = 'dp-broadsheet-sheet';

    // Top masthead ears
    const ears = document.createElement('div');
    ears.className = 'dp-broadsheet-ears';
    this.earLeftEl = document.createElement('span');
    this.earLeftEl.className = 'dp-broadsheet-ear';
    this.earCenterEl = document.createElement('span');
    this.earCenterEl.className = 'dp-broadsheet-ear dp-broadsheet-ear-center';
    this.earCenterEl.textContent = 'APPROVED BY THE CHIEF EDITOR';
    this.earRightEl = document.createElement('span');
    this.earRightEl.className = 'dp-broadsheet-ear';
    ears.append(this.earLeftEl, this.earCenterEl, this.earRightEl);

    // Masthead banner
    const masthead = document.createElement('h1');
    masthead.className = 'dp-broadsheet-masthead';
    masthead.textContent = 'THE DEADPRESS CHRONICLE';

    const rule = document.createElement('div');
    rule.className = 'dp-broadsheet-rule';

    // Stacked condensed headline deck
    const deckWrap = document.createElement('div');
    deckWrap.className = 'dp-broadsheet-headline-wrap';
    this.deckPrimaryEl = document.createElement('div');
    this.deckPrimaryEl.className = 'dp-broadsheet-headline-main';
    this.deckSecondaryEl = document.createElement('div');
    this.deckSecondaryEl.className = 'dp-broadsheet-headline-sub';
    deckWrap.append(this.deckPrimaryEl, this.deckSecondaryEl);

    // Lead-type word slug proof strip
    const slugsLabel = document.createElement('div');
    slugsLabel.className = 'dp-broadsheet-slugs-label';
    slugsLabel.textContent = 'TYPESET FROM THIS EDITION’S PROOF HITS';
    this.slugsRowEl = document.createElement('div');
    this.slugsRowEl.className = 'dp-broadsheet-slugs';

    // Angled censor-red rubber stamp
    this.stampEl = document.createElement('div');
    this.stampEl.className = 'dp-broadsheet-stamp';

    // Edition telemetry footer
    this.statsEl = document.createElement('div');
    this.statsEl.className = 'dp-broadsheet-stats';

    // Action buttons
    const actions = document.createElement('div');
    actions.className = 'dp-broadsheet-actions';

    this.primaryBtn = document.createElement('button');
    this.primaryBtn.type = 'button';
    this.primaryBtn.className = 'dp-broadsheet-btn is-primary';
    this.primaryBtn.addEventListener('click', () => {
      this.audio.unlock();
      this.audio.playBreakerSnap();
      if (this.isFinal) {
        this.hide();
        this.callbacks.onNewShift();
      } else {
        this.hide();
        this.callbacks.onDismiss();
      }
    });

    this.secondaryBtn = document.createElement('button');
    this.secondaryBtn.type = 'button';
    this.secondaryBtn.className = 'dp-broadsheet-btn';
    this.secondaryBtn.addEventListener('click', () => {
      this.audio.unlock();
      this.audio.playBreakerSnap();
      if (this.isFinal) {
        this.hide();
        this.callbacks.onDismiss();
      } else {
        this.hide();
        this.callbacks.onOpenShop();
      }
    });

    actions.append(this.primaryBtn, this.secondaryBtn);

    sheet.append(
      ears,
      masthead,
      rule,
      deckWrap,
      slugsLabel,
      this.slugsRowEl,
      this.stampEl,
      this.statsEl,
      actions,
    );
    this.root.appendChild(sheet);
    host.appendChild(this.root);

    window.addEventListener('keydown', this.handleKeyDown, true);
  }

  public isOpen(): boolean {
    return this.open;
  }

  public show(
    reveal: HeadlineReveal,
    state: GameState,
    isFinal: boolean,
    jamSnapshot?: JamRunSnapshot,
  ): void {
    this.isFinal = isFinal;
    this.open = true;

    const digitsLeft =
      state.hands.effectiveLeftFingers + state.hands.effectiveRightFingers;
    this.earLeftEl.textContent = `EDITION NO. ${reveal.editionNumber}`;
    this.earRightEl.textContent = `DIGITS LEFT: ${digitsLeft}/10`;

    // Split naturally across em-dash or semicolon for a true broadsheet deck layout
    const parts = reveal.headline.split(/\s*[—;]\s*/).filter(Boolean);
    this.deckPrimaryEl.textContent = parts[0] ?? reveal.headline;
    if (parts.length > 1) {
      this.deckSecondaryEl.hidden = false;
      this.deckSecondaryEl.textContent = parts.slice(1).join(' — ');
    } else {
      this.deckSecondaryEl.hidden = true;
      this.deckSecondaryEl.textContent = '';
    }

    this.slugsRowEl.replaceChildren();
    for (const word of reveal.words) {
      const chip = document.createElement('span');
      chip.className = 'dp-broadsheet-slug';
      chip.textContent = word.toUpperCase();
      this.slugsRowEl.appendChild(chip);
    }

    if (isFinal) {
      if (state.bunkerPuzzle.finalOverrideArmed && state.phase === 'true_ending') {
        this.stampEl.textContent = 'FORBIDDEN EDITION — CHIEF EDITOR SHUT DOWN';
        this.earCenterEl.textContent = 'MASTER OVERRIDE EXECUTED';
      } else if (state.phase === 'jam_complete') {
        this.stampEl.textContent = 'SHIFT SURVIVED — STILL TRAPPED IN BUNKER';
        this.earCenterEl.textContent = 'QUOTA MET — OVERRIDE UNSOLVED';
      } else {
        this.stampEl.textContent = 'FINAL EDITION — SHIFT SURVIVED';
        this.earCenterEl.textContent = 'APPROVED BY THE CHIEF EDITOR';
      }
    } else {
      this.stampEl.textContent = 'CLEARED FOR DISTRIBUTION';
      this.earCenterEl.textContent = 'APPROVED BY THE CHIEF EDITOR';
    }

    const extras: string[] = [];
    if (jamSnapshot?.lastSurplusScrip && jamSnapshot.lastSurplusScrip > 0) {
      extras.push(`SURPLUS: +${jamSnapshot.lastSurplusScrip} SCRIP`);
    }
    if (jamSnapshot?.lastQuotaReveal && jamSnapshot.lastQuotaReveal.jump > 0) {
      extras.push(
        `NEXT QUOTA: ${jamSnapshot.lastQuotaReveal.newQuota} (+${jamSnapshot.lastQuotaReveal.jump})`,
      );
    }
    const activeDecree = state.quota.activeDecree ?? jamSnapshot?.activeDecree;
    if (activeDecree) {
      extras.push(`DECREE: ${activeDecree.title.toUpperCase()}`);
    }
    this.statsEl.textContent =
      `FINGERS LOST: ${state.hands.totalFingersLost}/10  |  ` +
      `BRASS: ${state.economy.brassStamps} STAMPS  |  ` +
      `EDITION MULT: x${state.economy.editionMult.toFixed(2)}` +
      (extras.length > 0 ? `  |  ${extras.join('  |  ')}` : '');

    if (isFinal) {
      this.primaryBtn.textContent = 'BEGIN NEW SHIFT [ENTER]';
      this.secondaryBtn.textContent = 'INSPECT DESK [ESC]';
    } else {
      this.primaryBtn.textContent = `CONTINUE TO EDITION ${reveal.editionNumber + 1} [SPACE]`;
      this.secondaryBtn.textContent = 'OPEN DUMBWAITER SHOP [D]';
    }

    this.root.hidden = false;
    this.root.classList.remove('is-stamped');
    void this.root.offsetWidth;
    this.root.classList.add('is-stamped');
    this.primaryBtn.focus();
  }

  public hide(): void {
    this.open = false;
    this.root.hidden = true;
    this.root.classList.remove('is-stamped');
  }

  private readonly handleKeyDown = (event: KeyboardEvent): void => {
    if (!this.open) return;
    const key = event.key.toLowerCase();
    if (event.key === 'Enter' || event.code === 'Space') {
      event.preventDefault();
      event.stopImmediatePropagation();
      this.audio.unlock();
      this.audio.playBreakerSnap();
      if (this.isFinal) {
        this.hide();
        this.callbacks.onNewShift();
      } else {
        this.hide();
        this.callbacks.onDismiss();
      }
    } else if (event.key === 'Escape') {
      event.preventDefault();
      event.stopImmediatePropagation();
      this.audio.unlock();
      this.hide();
      this.callbacks.onDismiss();
    } else if (!this.isFinal && key === 'd') {
      event.preventDefault();
      event.stopImmediatePropagation();
      this.audio.unlock();
      this.audio.playBreakerSnap();
      this.hide();
      this.callbacks.onOpenShop();
    }
  };

  public destroy(): void {
    window.removeEventListener('keydown', this.handleKeyDown, true);
    this.root.remove();
  }
}
