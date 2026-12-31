import type { Page } from '@playwright/test';

/** A canvas stands in for the back camera (the browser of the CI has none); `window.cameras` keeps its streams. */
export const withCamera = (page: Page) => page.addInitScript(() => {
  const canvas = Object.assign(document.createElement('canvas'), { width: 1280, height: 960 });
  const context = canvas.getContext('2d')!;
  const cameras: MediaStream[] = [];
  Object.assign(window, { cameras });
  setInterval(() => { context.fillStyle = 'gray'; context.fillRect(0, 0, 1280, 960); }, 100);
  const getUserMedia = async () => { const stream = canvas.captureStream(); cameras.push(stream); return stream; };
  Object.defineProperty(navigator, 'mediaDevices', { value: { getUserMedia } });
});
