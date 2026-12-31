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
    const shown = window.cameraShows;
    if (shown) context.drawImage(shown, (1280 - shown.width) / 2, (960 - shown.height) / 2);
  }, 100);
  const getUserMedia = async () => { const stream = canvas.captureStream(); cameras.push(stream); return stream; };
  Object.defineProperty(navigator, 'mediaDevices', { value: { getUserMedia } });
});

/** The camera looks at a QR code with the link https://example.org/rezept (its 25 rows of modules, as hex). */
export const showRecipeQr = (page: Page) => page.evaluate(() => {
  const rows = ('1fddb7f,105c541,175605d,175ad5d,1740f5d,1053041,1fd557f,9400,19c362f,90d69a,752eec,1b866a6,14550ef,'
    + '1ab9b12,252bbc,593236,1a543fc,1ad10,1fca550,105a51f,175c1fc,17460e7,174bbca,105b07e,1fd52c7').split(',');
  const canvas = Object.assign(document.createElement('canvas'), { width: 330, height: 330 });
  const context = canvas.getContext('2d')!;
  context.fillStyle = 'white';
  context.fillRect(0, 0, 330, 330);
  context.fillStyle = 'black';
  rows.forEach((row, y) => [...parseInt(row, 16).toString(2).padStart(25, '0')]
    .forEach((bit, x) => { if (bit === '1') context.fillRect(40 + x * 10, 40 + y * 10, 10, 10); }));
  window.cameraShows = canvas;
});

/** The camera looks at a printed recipe. */
export const showPage = (page: Page) => page.evaluate(() => {
  const canvas = Object.assign(document.createElement('canvas'), { width: 1000, height: 900 });
  const context = canvas.getContext('2d')!;
  context.fillStyle = '#faf6ec';
  context.fillRect(0, 0, 1000, 900);
  context.fillStyle = '#222';
  context.font = '40px Georgia, serif';
  ['Hirse-Pfanne mit Pastinake', '150 g Hirse', '2 Pastinaken, gewürfelt', '1 EL Rapsöl', '1 Prise Salz', 'Hirse in Wasser weich garen.',
    'Pastinaken im heissen Öl anbraten.', 'Alles mischen und salzen.'].forEach((line, i) => context.fillText(line, 80, 110 + i * 100));
  window.cameraShows = canvas;
});

/** The camera looks at a checked table cloth. */
export const showChecks = (page: Page) => page.evaluate(() => {
  const canvas = Object.assign(document.createElement('canvas'), { width: 1280, height: 960 });
  const context = canvas.getContext('2d')!;
  context.fillStyle = 'white';
  context.fillRect(0, 0, 1280, 960);
  context.fillStyle = 'rgba(180, 30, 30, .5)';
  for (let i = 0; i < 1280; i += 60) { context.fillRect(i, 0, 30, 960); context.fillRect(0, i, 1280, 30); }
  window.cameraShows = canvas;
});

/** The browser's own reader finds this QR code in every picture. */
export const withQrCode = (page: Page, text: string) => page.addInitScript(link => {
  Object.assign(window, {
    BarcodeDetector: class {
      static getSupportedFormats = async () => ['ean_13', 'qr_code'];
      detect = async () => [{ rawValue: link, format: 'qr_code', cornerPoints: [] }];
    },
  });
}, text);

/** The reader of codes in /lib/barcode/ does not start, and the browser has none of its own. */
export const withoutBarcodeReader = (page: Page) => page.addInitScript(() => {
  Reflect.deleteProperty(window, 'BarcodeDetector');
  Object.assign(window, { ZXingWASM: { prepareZXingModule: () => { throw new Error('reader blocked'); } } });
});
