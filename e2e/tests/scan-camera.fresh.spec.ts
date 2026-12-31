import type { Page } from '@playwright/test';
import { test, expect } from './fixtures';

// The camera area of the scan page is always there and says why it has no picture
// (js/pages/scanner.js, ScanCamera.razor). A canvas stands in for the back camera; `answers` are
// what the phone says to each question: how long it takes, and whether it is a yes. The last one repeats.
type Answer = { wait: number; error?: string };
const withCamera = (page: Page, ...answers: Answer[]) => page.addInitScript(given => {
  const canvas = Object.assign(document.createElement('canvas'), { width: 1280, height: 960 });
  const context = canvas.getContext('2d')!;
  setInterval(() => { context.fillStyle = 'gray'; context.fillRect(0, 0, 1280, 960); }, 100);
  const counter = window as unknown as { asked: number };
  counter.asked = 0;
  Object.defineProperty(navigator, 'mediaDevices', { configurable: true, value: { getUserMedia: async () => {
    const { wait, error } = given[Math.min(counter.asked++, given.length - 1)];
    await new Promise(resolve => { setTimeout(resolve, wait); });
    if (error) throw new DOMException('', error);
    return canvas.captureStream();
  } } });
}, answers);

const area = (page: Page) => page.locator('[data-scan-view]');
const allow = (page: Page) => page.getByRole('button', { name: 'Kamera erlauben' });
const asked = (page: Page) => page.evaluate(() => (window as unknown as { asked: number }).asked);
const refresh = async (page: Page) => {
  const answered = page.waitForResponse(r => r.url().endsWith('/scan') && r.request().method() === 'GET');
  await page.evaluate(() => (window as unknown as { dao: { refresh(): void } }).dao.refresh());
  await answered;
  await page.waitForTimeout(500);
};
const leaveAndReturn = (page: Page) => page.evaluate(() => {
  for (const value of ['hidden', 'visible']) {
    Object.defineProperty(document, 'visibilityState', { value, configurable: true });
    document.dispatchEvent(new Event('visibilitychange'));
  }
});
const refusal = { wait: 800, error: 'NotAllowedError' };
const blocked = { wait: 0, error: 'NotAllowedError' };

test('Scan camera: a refresh in place keeps the running picture', async ({ page }) => {
  await withCamera(page, { wait: 0 });
  await page.goto('/scan');
  await expect(area(page)).toHaveAttribute('data-state', 'live');
  // This camera has no light to switch on.
  await expect(page.locator('[data-scan-torch]')).toBeHidden();
  await refresh(page);
  await expect(area(page)).toHaveAttribute('data-state', 'live');
  expect(await asked(page)).toBe(1);
});

test('Scan camera: leaving the app while the camera starts does not lose it', async ({ page }) => {
  await withCamera(page, { wait: 1500 });
  await page.goto('/scan');
  await page.waitForTimeout(500);
  await leaveAndReturn(page);
  await expect(area(page)).toHaveAttribute('data-state', 'live', { timeout: 10_000 });
});

test('Scan camera: a yes counts when the app was left meanwhile, also after an earlier refusal', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('dao-camera-refused', '1'));
  await withCamera(page, { wait: 1500 }, { wait: 0 });
  await page.goto('/scan');
  await allow(page).click();
  await page.waitForTimeout(300);
  await leaveAndReturn(page);
  await expect(area(page)).toHaveAttribute('data-state', 'live', { timeout: 10_000 });
  expect(await page.evaluate(() => localStorage.getItem('dao-camera-refused'))).toBeNull();
});

test('Scan camera: an open question leaves the area visible, and a late yes still counts', async ({ page }) => {
  await withCamera(page, { wait: 6000 });
  await page.goto('/scan');
  await expect(area(page)).toBeVisible();
  await expect(allow(page)).toBeHidden();
  await expect(allow(page)).toBeVisible({ timeout: 5500 });
  await expect(area(page)).toHaveAttribute('data-state', 'live', { timeout: 10_000 });
  await expect(allow(page)).toBeHidden();
});

test('Scan camera: a refusal is not final, but only a tap asks again', async ({ page }) => {
  await withCamera(page, refusal);
  await page.goto('/scan');
  await expect(area(page)).toHaveAttribute('data-state', 'refused');
  await expect(page.getByRole('button', { name: 'Foto machen' })).toBeHidden();
  await refresh(page);
  await expect(allow(page)).toBeVisible();
  expect(await asked(page)).toBe(1);

  // The next visit does not ask by itself.
  await withCamera(page, { wait: 800 });
  await page.reload();
  await expect(allow(page)).toBeVisible();
  await page.waitForTimeout(500);
  expect(await asked(page)).toBe(0);
  await allow(page).click();
  await expect(area(page)).toHaveAttribute('data-state', 'live');

  // Allowed once, the camera starts by itself again.
  await page.reload();
  await expect(area(page)).toHaveAttribute('data-state', 'live');
});

const iphone = (browser: string) => `Mozilla/5.0 (iPhone; CPU iPhone OS 18_7 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) ${browser} Mobile/15E148 Safari/604.1`;
const agent = (page: Page, value: string) =>
  page.addInitScript(given => Object.defineProperty(navigator, 'userAgent', { value: given, configurable: true }), value);

test('Scan camera: where the phone does not ask any more, a tap shows the way to its setting', async ({ page }) => {
  await agent(page, iphone('Version/26.0'));
  await withCamera(page, blocked);
  await page.goto('/scan');
  await expect(area(page)).toHaveAttribute('data-state', 'refused');
  const way = area(page).getByRole('listitem');
  await expect(way.first()).toBeHidden();
  await allow(page).click();
  await expect(way).toHaveText(['Einstellungen', 'Apps', 'Safari', 'Kamera']);
  await expect(allow(page)).toBeFocused();
  await refresh(page);
  await expect(way.first()).toBeVisible();
});

test('Scan camera: the way to the setting names the browser in use, or the installed app', async ({ page }) => {
  await agent(page, iphone('CriOS/143.0.0.0'));
  await withCamera(page, blocked);
  await page.goto('/scan');
  await allow(page).click();
  const way = area(page).getByRole('listitem');
  await expect(way).toHaveText(['Einstellungen', 'Apps', 'Chrome', 'Kamera']);

  await agent(page, 'Mozilla/5.0 (Linux; Android 16) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Mobile Safari/537.36');
  await page.reload();
  await allow(page).click();
  await expect(area(page).getByText('Im Browser')).toBeVisible();
  await expect(way.first()).toBeHidden();

  await page.addInitScript(() => {
    const real = window.matchMedia.bind(window);
    window.matchMedia = query => query === '(display-mode: standalone)' ? { ...real(query), matches: true } : real(query);
  });
  await page.reload();
  await allow(page).click();
  await expect(way).toHaveText(['Einstellungen', 'Apps', 'DAOlicious', 'Kamera']);
});

// The area holds its message and the button at every text size (it grows when it has to).
for (const [text, width] of [['gross', 320], ['sehr-gross', 320], ['sehr-gross', 390]] as const) {
  test(`Scan camera: message and button stay inside the area, text ${text} at ${width} px`, async ({ page, context, baseURL }) => {
    await page.setViewportSize({ width, height: 700 });
    await context.addCookies([{ name: 'dao-text', value: text, url: baseURL! }]);
    await withCamera(page, blocked);
    for (const path of ['/scan', '/shopping?scan=1']) {
      await page.goto(path);
      await allow(page).click();
      const hint = area(page).getByText('Im Browser');
      await expect(hint).toBeVisible();
      const view = (await area(page).boundingBox())!;
      for (const part of [area(page).locator('.scan-gate__sign'), hint, allow(page)]) {
        const box = (await part.boundingBox())!;
        expect(box.y).toBeGreaterThanOrEqual(view.y);
        expect(box.y + box.height).toBeLessThanOrEqual(view.y + view.height);
        expect(box.x).toBeGreaterThanOrEqual(view.x);
        expect(box.x + box.width).toBeLessThanOrEqual(view.x + view.width);
      }
    }
  });
}

test.describe('without the barcode reader', () => {
  test.use({ serviceWorkers: 'block' });

  test('Scan camera: a reader that did not load is said, and tried again', async ({ page }) => {
    await page.addInitScript(() => { delete (window as unknown as { BarcodeDetector?: unknown }).BarcodeDetector; });
    await withCamera(page, { wait: 0 });
    let requests = 0;
    await page.route('**/lib/barcode/**', route => { requests++; return route.fulfill({ contentType: 'text/javascript', body: '' }); });
    await page.goto('/shopping?scan=1');
    await expect(area(page)).toHaveAttribute('data-state', 'failed');
    await page.unroute('**/lib/barcode/**');
    const read = page.waitForResponse(/zxing_reader\.wasm/);
    await area(page).getByRole('button', { name: 'Nochmals versuchen' }).click();
    await read;
    await expect(area(page)).toHaveAttribute('data-state', 'live');

    // The page for anything keeps its picture for photos; a refresh loads the reader again.
    await page.route('**/lib/barcode/**', route => { requests++; return route.fulfill({ contentType: 'text/javascript', body: '' }); });
    requests = 0;
    await page.goto('/scan');
    await expect.poll(() => requests).toBe(1);
    await expect(area(page)).toHaveAttribute('data-state', 'live');
    await page.unroute('**/lib/barcode/**');
    const again = page.waitForResponse(/zxing_reader\.wasm/);
    await refresh(page);
    await again;
    await expect(area(page)).toHaveAttribute('data-state', 'live');
  });
});

test('Scan camera: a camera that does not start can be tried again', async ({ page }) => {
  await withCamera(page, { wait: 0, error: 'NotReadableError' }, { wait: 0 });
  await page.goto('/scan');
  await expect(area(page).getByText('Kamera nicht verfügbar')).toBeVisible();
  await area(page).getByRole('button', { name: 'Nochmals versuchen' }).click();
  await expect(area(page)).toHaveAttribute('data-state', 'live');
});
