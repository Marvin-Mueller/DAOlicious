import type { Page } from '@playwright/test';

declare global {
  interface Window { drawBarcode: (code: string) => HTMLCanvasElement; cameraShows?: HTMLCanvasElement }
}

/** `window.drawBarcode`: EAN-13 bars drawn in the page (left digits by parity of the first, guards, right digits). */
export const withBarcodes = (page: Page) => page.addInitScript(() => {
  window.drawBarcode = code => {
    const L = ['0001101', '0011001', '0010011', '0111101', '0100011', '0110001', '0101111', '0111011', '0110111', '0001011'];
    const parity = ['LLLLLL', 'LLGLGG', 'LLGGLG', 'LLGGGL', 'LGLLGG', 'LGGLLG', 'LGGGLL', 'LGLGLG', 'LGLGGL', 'LGGLGL'];
    const R = (d: number) => L[d].replace(/./g, b => (b === '0' ? '1' : '0'));
    const G = (d: number) => [...R(d)].reverse().join('');
    const digits = [...code].map(Number);
    const bits = '101' + digits.slice(1, 7).map((d, i) => (parity[digits[0]][i] === 'L' ? L[d] : G(d))).join('')
      + '01010' + digits.slice(7).map(R).join('') + '101';
    const canvas = Object.assign(document.createElement('canvas'), { width: 600, height: 300 });
    const context = canvas.getContext('2d')!;
    context.fillStyle = 'white';
    context.fillRect(0, 0, 600, 300);
    context.fillStyle = 'black';
    [...bits].forEach((bit, i) => { if (bit === '1') context.fillRect(110 + i * 4, 50, 4, 200); });
    return canvas;
  };
});

/** A canvas stands in for the back camera (the browser of the CI has none); `window.cameras` keeps its streams, `window.cameraShows` is what it looks at. */
export const withCamera = (page: Page) => page.addInitScript(() => {
  const canvas = Object.assign(document.createElement('canvas'), { width: 1280, height: 960 });
  const context = canvas.getContext('2d')!;
  const cameras: MediaStream[] = [];
  Object.assign(window, { cameras });
  setInterval(() => {
    context.fillStyle = 'gray';
    context.fillRect(0, 0, 1280, 960);
    if (window.cameraShows) context.drawImage(window.cameraShows, 340, 330);
  }, 100);
  const getUserMedia = async () => { const stream = canvas.captureStream(); cameras.push(stream); return stream; };
  Object.defineProperty(navigator, 'mediaDevices', { value: { getUserMedia } });
});
