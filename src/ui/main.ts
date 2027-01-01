import './styles.css';
import { AudioBus } from '../audio/audioBus';
import { BunkerStage } from '../scenes/BunkerStage';
import { BunkerOverlay } from '../shaders/bunkerOverlay';
import { HudOverlay } from './HudOverlay';
import { createStubEngineWithControls } from './stubEngine';

async function bootstrap(): Promise<void> {
  const appRoot = document.getElementById('app');
  if (!appRoot) {
    throw new Error('DEADPRESS bootstrap failed: missing #app mount element.');
  }

  const stageHost = document.createElement('div');
  stageHost.className = 'dp-stage-host';
  appRoot.appendChild(stageHost);

  const { engine, controls } = createStubEngineWithControls();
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
    stubControls: controls,
  });

  const audioHooks = audio.createEngineHooks();
  engine.subscribe({
    ...audioHooks,
    onStateChanged: (state) => {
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
