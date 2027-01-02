import type { AccessibilitySettings } from '../contracts';

/**
 * Subtle CSS outer vignette frame layered above the PixiJS WebGL canvas.
 * Halftone/CRT scanlines and 5-bit ordered dither run inside WebGL via
 * `PrintBunkerFilter` so they never double-apply.
 */
export class BunkerOverlay {
  private readonly root: HTMLDivElement;
  private readonly vignetteLayer: HTMLDivElement;

  public constructor(host: HTMLElement) {
    this.root = document.createElement('div');
    this.root.className = 'dp-overlay-stack';
    this.root.setAttribute('aria-hidden', 'true');

    this.vignetteLayer = document.createElement('div');
    this.vignetteLayer.className = 'dp-overlay-vignette';
    this.root.appendChild(this.vignetteLayer);

    host.appendChild(this.root);
  }

  public applySettings(settings: AccessibilitySettings): void {
    this.root.dataset.reducedFlashing = settings.reducedFlashing ? 'true' : 'false';
    this.root.dataset.halftone = settings.crtHalftoneEnabled ? 'true' : 'false';
    this.root.dataset.dither = settings.ditherEnabled ? 'true' : 'false';
  }

  public destroy(): void {
    this.root.remove();
  }
}
