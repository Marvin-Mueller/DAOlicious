import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll } from './fixtures';

// One entry for anything (ADR 0095). Runs in the second household of scripts/e2e.sh, whose ingest
// answers with e2e/fixtures/generated-draft.json: every photo is "surely a recipe". The camera is
// Chromium's test picture, the clipboard is stood in for.

const png = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGM4UaEBRAwQCgAp7gWhjAnOiAAAAABJRU5ErkJggg==',
  'base64');

declare global {
  interface Window { drawBarcode: (code: string) => HTMLCanvasElement; cameraShows?: HTMLCanvasElement }
}

// EAN-13 bars drawn in the page: left digits by parity of the first, guards, right digits.
const withBarcodes = (page: Page) => page.addInitScript(() => {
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

// A canvas stands in for the back camera (the browser of the CI has none).
const withCamera = (page: Page) => page.addInitScript(() => {
  const canvas = Object.assign(document.createElement('canvas'), { width: 1280, height: 960 });
  const context = canvas.getContext('2d')!;
  setInterval(() => {
    context.fillStyle = 'gray';
    context.fillRect(0, 0, 1280, 960);
    if (window.cameraShows) context.drawImage(window.cameraShows, 340, 330);
  }, 100);
  Object.defineProperty(navigator, 'mediaDevices', { value: { getUserMedia: async () => canvas.captureStream() } });
});

const withClipboard = (page: Page, text: string) => page.addInitScript(copied => {
  const item = { types: ['text/plain'], getType: async () => new Blob([copied], { type: 'text/plain' }) };
  Object.defineProperty(navigator, 'clipboard', { value: { read: async () => [item] } });
}, text);

test('Scan: one tap opens the camera, its picture becomes a recipe to check, and it can be sorted again', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  await withCamera(page);
  await page.goto('/week');
  await page.getByRole('link', { name: 'Scannen' }).click();
  await expect(page).toHaveURL(/\/scan$/);
  await expect(page.locator('[data-scan-view]')).toBeVisible();
  await expectNoHorizontalScroll(page);

  await page.getByRole('button', { name: 'Foto machen' }).click();
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  await expect(page.getByRole('heading', { name: 'Rezept prüfen' })).toBeVisible();

  const wrong = page.url();
  await page.getByRole('link', { name: /Etwas anderes\?/ }).click();
  await expect(page.getByRole('heading', { name: 'Was ist es?' })).toBeVisible();
  await page.getByRole('button', { name: 'Gericht', exact: true }).click();
  await expect(page.getByLabel('Gericht', { exact: true })).toHaveValue('Spaghetti Carbonara', { timeout: 60_000 });
  // The wrong reading does not stay behind.
  await page.goto(wrong);
  await expect(page.locator('input[name="Form.Title"]')).toHaveCount(0);
});

test('Scan: a photo from the library is recognised', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  await page.goto('/scan');
  await expect(page.getByText('Kamera nicht verfügbar')).toBeVisible();
  await page.locator('[data-scan-files] input[type=file]').setInputFiles({ name: 'karte.png', mimeType: 'image/png', buffer: png });
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  // The household is shared by the specs: leave no open draft behind.
  await page.locator('button[name="Form.Action"][value="discard"]').click();
  await expect(page).not.toHaveURL(/\/import\/draft\//);
});

test('Scan: a pasted barcode, food name and wrong number each find their place', async ({ page }) => {
  await withClipboard(page, '2000000000015');
  await page.goto('/scan');
  await page.getByRole('button', { name: 'Einfügen' }).click();
  await expect(page).toHaveURL(/\/shopping\?scan=2000000000015/);
  await expect(page.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();

  await page.goto('/scan');
  const field = page.getByLabel('Link, Text oder Nummer');
  await field.fill('2000000000016');
  await page.getByRole('button', { name: 'Los', exact: true }).click();
  await expect(page.getByText('Diese Nummer stimmt nicht.')).toBeVisible();
  await field.fill('Tomate');
  await page.getByRole('button', { name: 'Los', exact: true }).click();
  await expect(page).toHaveURL(/\/\?q=Tomate/);
});

test('Scan: a photo of a product is answered from its barcode, without uploading it', async ({ page }) => {
  await withBarcodes(page);
  await page.goto('/scan');
  const photo = await page.evaluate(code => window.drawBarcode(code).toDataURL('image/png').split(',')[1], '2000000000015');

  let uploads = 0;
  page.on('request', r => { if (r.method() === 'POST' && r.postDataBuffer()?.includes('filename="packung')) uploads++; });
  await page.locator('[data-scan-files] input[type=file]')
    .setInputFiles({ name: 'packung.png', mimeType: 'image/png', buffer: Buffer.from(photo, 'base64') });
  await expect(page).toHaveURL(/\/shopping\?scan=2000000000015/);
  expect(uploads).toBe(0);
});

test('Scan: a barcode in the picture gets a frame and its answer without a tap, the hint waits', async ({ page }) => {
  await withBarcodes(page);
  await withCamera(page);
  await page.goto('/scan');
  const view = page.locator('[data-scan-view]');
  await expect(view).toBeVisible();
  const hint = view.getByText('Strichcode näher halten');
  await expect(hint).toHaveCount(0);
  await expect(hint).toBeVisible({ timeout: 10_000 });

  await page.evaluate(() => { window.cameraShows = window.drawBarcode('2000000000015'); });
  const found = view.locator('[data-scan-found]');
  await expect(found).toBeVisible({ timeout: 10_000 });
  await expect(hint).toHaveCount(0);
  await expect(page).toHaveURL(/\/shopping\?scan=2000000000015/);
  await expect(page.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();
});

test('Scan: a pasted shopping list is checked before it goes on ours', async ({ page }) => {
  await withClipboard(page, 'Einkaufsliste:\n- Zahnstocher\n- Backpapier');
  await page.goto('/scan');
  await page.getByRole('button', { name: 'Einfügen' }).click();
  await expect(page.getByRole('heading', { name: 'Auf die Einkaufsliste?' })).toBeVisible();
  await page.getByLabel('Zahnstocher übernehmen').uncheck();
  await page.getByLabel('Eintrag 2').fill('Backpapier breit');
  await page.getByRole('button', { name: 'Auf die Liste' }).click();
  await expect(page).toHaveURL(/\/shopping$/);
  await expect(page.getByText('Backpapier breit').first()).toBeVisible();
  await expect(page.getByText('Zahnstocher')).toHaveCount(0);
});
