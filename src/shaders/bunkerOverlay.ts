import type { AccessibilitySettings } from '../contracts';

/**
 * Sprint 1 Halftone / CRT Scanline & Ordered-Dither Overlay Controller.
 * Applies toggleable atmospheric print-bunker screen grain via CSS layers so
 * Settings toggles work immediately; Sprint 2/4 will extend this with PixiJS
 * WebGL post-processing filters.
 */
export class BunkerOverlay {
  private readonly root: HTMLDivElement;
  private readonly scanlineLayer: HTMLDivElement;
  private readonly ditherLayer: HTMLDivElement;
  private readonly vignetteLayer: HTMLDivElement;

  public constructor(host: HTMLElement) {
    this.root = document.createElement('div');
    this.root.className = 'dp-overlay-stack';
    this.root.setAttribute('aria-hidden', 'true');

    this.scanlineLayer = document.createElement('div');
    this.scanlineLayer.className = 'dp-overlay-scanlines';

    this.ditherLayer = document.createElement('div');
    this.ditherLayer.className = 'dp-overlay-dither';

    this.vignetteLayer = document.createElement('div');
    this.vignetteLayer.className = 'dp-overlay-vignette';

    this.root.appendChild(this.ditherLayer);
    this.root.appendChild(this.scanlineLayer);
    this.root.appendChild(this.vignetteLayer);
    host.appendChild(this.root);
  }

  public applySettings(settings: AccessibilitySettings): void {
    this.scanlineLayer.style.display = settings.crtHalftoneEnabled ? 'block' : 'none';
    this.ditherLayer.style.display = settings.ditherEnabled ? 'block' : 'none';
    this.root.dataset.reducedFlashing = settings.reducedFlashing ? 'true' : 'false';
  }

  public destroy(): void {
    this.root.remove();
  }
}
