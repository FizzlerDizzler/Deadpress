import './styles.css';
import { AudioBus } from '../audio/audioBus';
import { BunkerStage } from '../scenes/BunkerStage';
import { BunkerOverlay } from '../shaders/bunkerOverlay';
import {
  loadDeadpressEngine,
  loadPersistedSettings,
  savePersistedSettings,
} from './engineLoader';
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
  const initialPrefs = loadPersistedSettings();
  if (Object.keys(initialPrefs).length > 0) {
    engine.updateSettings(initialPrefs);
  }

  const audio = new AudioBus();
  const overlay = new BunkerOverlay(appRoot);

  let hud: HudOverlay | null = null;

  const stage = new BunkerStage(stageHost, engine, audio, (wall) => {
    hud?.setActiveWall(wall);
    audio.playSwivel();
  });

  await stage.init();

  hud = new HudOverlay(appRoot, engine, audio, {
    onSwivelLeft: () => stage.swivelLeft(),
    onSwivelRight: () => stage.swivelRight(),
    onSelectWall: (wall) => stage.goToWall(wall),
    onPullShortcut: () => stage.triggerPullShortcut(),
    onUserGesture: () => audio.unlock(),
    stubControls,
  });

  const audioHooks = audio.createEngineHooks();
  engine.subscribe({
    ...audioHooks,
    onStateChanged: (state) => {
      savePersistedSettings(state.settings);
      audioHooks.onStateChanged?.(state);
      overlay.applySettings(state.settings);
      stage.renderState(state);
      hud?.update(state);
    },
  });

  window.addEventListener(
    'beforeunload',
    () => {
      stage.destroy();
      hud?.destroy();
      overlay.destroy();
      audio.destroy();
    },
    { once: true },
  );
}

void bootstrap();
