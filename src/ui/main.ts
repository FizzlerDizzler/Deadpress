import './styles.css';
import { AudioBus } from '../audio/audioBus';
import type { BunkerWall, GameState, HeadlineReveal } from '../contracts';
import { BunkerStage } from '../scenes/BunkerStage';
import { BunkerOverlay } from '../shaders/bunkerOverlay';
import {
  loadDeadpressEngine,
  loadPersistedMetaClues,
  loadPersistedSettings,
  savePersistedMetaClues,
  savePersistedSettings,
} from './engineLoader';
import { HeadlineBroadsheet } from './HeadlineBroadsheet';
import { HudOverlay } from './HudOverlay';

async function bootstrap(): Promise<void> {
  const appRoot = document.getElementById('app');
  if (!appRoot) {
    throw new Error('DEADPRESS bootstrap failed: missing #app mount element.');
  }

  const stageHost = document.createElement('div');
  stageHost.className = 'dp-stage-host';
  appRoot.appendChild(stageHost);

  const { engine, stubControls } = await loadDeadpressEngine();
  const persistedMetaClues = new Set<string>(loadPersistedMetaClues());
  engine.hydrateMetaClues?.(Array.from(persistedMetaClues));
  let lastMetaCluesSig = Array.from(persistedMetaClues).sort().join('|');
  const persistNewMetaClues = (clueIds: readonly string[]): void => {
    if (clueIds.length === 0) return;
    let added = false;
    for (const id of clueIds) {
      if (id && !persistedMetaClues.has(id)) {
        persistedMetaClues.add(id);
        added = true;
      }
    }
    if (!added) return;
    const nextSig = Array.from(persistedMetaClues).sort().join('|');
    if (nextSig !== lastMetaCluesSig) {
      lastMetaCluesSig = nextSig;
      savePersistedMetaClues(Array.from(persistedMetaClues));
    }
  };
  persistNewMetaClues(engine.getState().bunkerPuzzle.discoveredClueIds);

  const initialPrefs = loadPersistedSettings();
  if (Object.keys(initialPrefs).length > 0) {
    engine.updateSettings(initialPrefs);
  }

  const audio = new AudioBus();
  const overlay = new BunkerOverlay(appRoot);

  let hud: HudOverlay | null = null;
  let stage: BunkerStage | null = null;
  let lastShownHeadlineKey = '';
  let latestHeadline: HeadlineReveal | null = null;
  let pendingHeadline: HeadlineReveal | null = null;

  const broadsheet = new HeadlineBroadsheet(appRoot, audio, {
    onDismiss: () => {
      // Nothing extra needed; underlying state is already ready.
    },
    onOpenShop: () => {
      stage?.goToWall('pneumatic');
    },
    onNewShift: () => {
      lastShownHeadlineKey = '';
      latestHeadline = null;
      pendingHeadline = null;
      engine.resetRun();
    },
  });

  const syncMusicCue = (wall: BunkerWall, state: GameState): void => {
    if (
      state.phase === 'guillotine_choice' ||
      state.cycle.guillotineArmed ||
      state.cycle.isOvertime
    ) {
      audio.setMusicCue('tension');
    } else if (wall === 'crucible' || wall === 'pneumatic') {
      audio.setMusicCue('shop');
    } else {
      audio.setMusicCue('press');
    }
  };

  const displayHeadlineNow = (reveal: HeadlineReveal): void => {
    const st = engine.getState();
    const isFinal = st.phase === 'true_ending' || st.phase === 'jam_complete';
    audio.duckMusic(1.8);
    audio.playInkStampHit();
    stage?.triggerCameraJolt(9);
    broadsheet.show(reveal, st, isFinal, engine.getJamSnapshot?.());
  };

  const queueOrShowHeadline = (reveal: HeadlineReveal): void => {
    const key = `${reveal.editionNumber}:${reveal.seedStep}:${reveal.headline}`;
    if (key === lastShownHeadlineKey) return;
    lastShownHeadlineKey = key;
    latestHeadline = reveal;
    if (stage?.isPressBusy()) {
      pendingHeadline = reveal;
    } else {
      displayHeadlineNow(reveal);
    }
  };

  stage = new BunkerStage(
    stageHost,
    engine,
    audio,
    (wall) => {
      hud?.setActiveWall(wall);
      audio.playSwivel();
      syncMusicCue(wall, engine.getState());
    },
    {
      onPullVisualSettled: () => {
        if (pendingHeadline) {
          const reveal = pendingHeadline;
          pendingHeadline = null;
          displayHeadlineNow(reveal);
        }
      },
      onViewHeadline: () => {
        const reveal =
          latestHeadline ??
          engine.getJamSnapshot?.().lastHeadline ??
          engine.getState().lastHeadline ??
          null;
        if (reveal) {
          displayHeadlineNow(reveal);
        }
      },
    },
  );

  await stage.init();

  hud = new HudOverlay(appRoot, engine, audio, {
    onSwivelLeft: () => stage?.swivelLeft(),
    onSwivelRight: () => stage?.swivelRight(),
    onSelectWall: (wall) => stage?.goToWall(wall),
    onPullShortcut: () => stage?.triggerPullShortcut(),
    onChooseHandShortcut: (hand) => stage?.chooseGuillotineHandShortcut(hand),
    onUserGesture: () => audio.unlock(),
    jamMode: stage.isJamMode(),
    stubControls,
  });

  let lastQuotaKey = '';
  const handleQuotaReveal = (reveal: { editionNumber: number; oldQuota: number; newQuota: number; jump: number }): void => {
    const key = `${reveal.editionNumber}:${reveal.oldQuota}:${reveal.newQuota}`;
    if (key === lastQuotaKey) return;
    lastQuotaKey = key;
    stage?.showQuotaReveal(reveal);
  };

  const audioHooks = audio.createEngineHooks();
  engine.subscribe({
    ...audioHooks,
    onHeadlineReveal: (reveal) => queueOrShowHeadline(reveal),
    onEditorLine: (line) => stage?.showEditorReaction(line),
    onHoldRefused: (reason) => stage?.showHoldRefusal(reason),
    onQuotaReveal: (reveal) => handleQuotaReveal(reveal),
    onStateChanged: (state) => {
      savePersistedSettings(state.settings);
      persistNewMetaClues(state.bunkerPuzzle.discoveredClueIds);
      audioHooks.onStateChanged?.(state);
      overlay.applySettings(state.settings);
      if (state.pullHistoryCount === 0) {
        lastShownHeadlineKey = '';
        lastQuotaKey = '';
        pendingHeadline = null;
      }
      stage?.renderState(state);
      hud?.update(state);
      syncMusicCue(stage?.getActiveWall() ?? 'press', state);
    },
  });

  const unsubscribeJam = engine.subscribeJam?.({
    onHeadlineReveal: (reveal) => queueOrShowHeadline(reveal),
    onEditorLine: (line) => stage?.showEditorReaction(line),
    onHoldRefused: (reason) => stage?.showHoldRefusal(reason),
    onQuotaReveal: (reveal) => handleQuotaReveal(reveal),
    onCensorDecreeIssued: (decree) => audioHooks.onCensorDecreeIssued?.(decree),
  });

  window.addEventListener(
    'beforeunload',
    () => {
      unsubscribeJam?.();
      broadsheet.destroy();
      stage?.destroy();
      hud?.destroy();
      overlay.destroy();
      audio.destroy();
    },
    { once: true },
  );
}

void bootstrap();
