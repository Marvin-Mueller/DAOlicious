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
const refusal = { wait: 800, error: 'NotAllowedError' };
const blocked = { wait: 0, error: 'NotAllowedError' };

test('Scan camera: a refresh in place keeps the running picture', async ({ page }) => {
  await withCamera(page, { wait: 0 });
  await page.goto('/scan');
  await expect(area(page)).toHaveAttribute('data-state', 'live');
  await refresh(page);
  await expect(area(page)).toHaveAttribute('data-state', 'live');
  expect(await asked(page)).toBe(1);
});

test('Scan camera: leaving the app while the camera starts does not lose it', async ({ page }) => {
  await withCamera(page, { wait: 1500 });
  await page.goto('/scan');
  await page.waitForTimeout(500);
  await page.evaluate(() => {
    for (const value of ['hidden', 'visible']) {
      Object.defineProperty(document, 'visibilityState', { value, configurable: true });
      document.dispatchEvent(new Event('visibilitychange'));
    }
  });
  await expect(area(page)).toHaveAttribute('data-state', 'live', { timeout: 10_000 });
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

test('Scan camera: where the phone does not ask any more, a tap shows the way to its setting', async ({ page }) => {
  await page.addInitScript(() => Object.defineProperty(navigator, 'userAgent', { value: 'iPhone' }));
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

test('Scan camera: a camera that does not start can be tried again', async ({ page }) => {
  await withCamera(page, { wait: 0, error: 'NotReadableError' }, { wait: 0 });
  await page.goto('/scan');
  await expect(area(page).getByText('Kamera nicht verfügbar')).toBeVisible();
  await area(page).getByRole('button', { name: 'Nochmals versuchen' }).click();
  await expect(area(page)).toHaveAttribute('data-state', 'live');
});
