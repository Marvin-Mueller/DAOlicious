import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { withClipboard } from './clipboard';
import { showChecks, showPage, showRecipeQr, withBarcodes, withCamera } from './camera';

// One entry for anything (ADR 0095). Runs in the second household of scripts/e2e.sh, whose ingest
// answers with e2e/fixtures/generated-draft.json: every photo is "surely a recipe". The camera is
// Chromium's test picture, the clipboard is stood in for.

const png = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGM4UaEBRAwQCgAp7gWhjAnOiAAAAABJRU5ErkJggg==',
  'base64');

test('Scan: one tap opens the camera, its picture becomes a recipe to check, and it can be sorted again', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  await withCamera(page);
  await page.goto('/week');
  await page.getByRole('link', { name: 'Hinzufügen oder scannen' }).click();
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
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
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
  const hint = view.getByText('Näher ran und ruhig halten');
  await expect(hint).toHaveCount(0);
  await expect(hint).toBeVisible({ timeout: 10_000 });

  await page.evaluate(() => { window.cameraShows = window.drawBarcode('2000000000015'); });
  const found = view.locator('[data-scan-found]');
  await expect(found).toBeVisible({ timeout: 10_000 });
  await expect(hint).toHaveCount(0);
  // Answered below the picture, and the camera goes on (ADR 0098).
  await expect(page.locator('[data-keep-now]').getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();
  await expect(page).toHaveURL(/\/scan$/);
  await expect(page.locator('[data-keep-rows]')).toBeHidden();
  await expect(view).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('Scan: the picture fills the screen, typing brings the page back', async ({ page }) => {
  await withCamera(page);
  await page.goto('/scan');
  const view = page.locator('[data-scan-view]');
  await expect(view).toBeVisible();
  const screen = page.viewportSize()!;
  await expect.poll(() => view.boundingBox()).toEqual({ x: 0, y: 0, ...screen });
  await expect(page.locator('.tabbar')).toBeHidden();
  for (const way of ['[data-scan-files] label', '[data-scan-type]']) {
    const box = (await page.locator(way).boundingBox())!;
    expect(Math.min(box.width, box.height)).toBeGreaterThanOrEqual(44);
  }

  await page.getByRole('button', { name: 'Tippen und mehr' }).click();
  await expect(page.locator('#scan-text')).toBeFocused();
  expect((await view.boundingBox())!.height).toBeLessThan(screen.height * 0.7);
  await expect(view).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('Scan: a page held still is photographed by itself, a cloth is not', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  await withCamera(page);
  await page.goto('/scan');
  const view = page.locator('[data-scan-view]');
  await expect(view).toBeVisible();
  await showChecks(page);
  await page.waitForTimeout(3500);
  await expect(view).not.toHaveAttribute('data-steady', '');
  await expect(page).toHaveURL(/\/scan$/);

  await showPage(page);
  await expect(view).toHaveAttribute('data-steady', '', { timeout: 10_000 });
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  await page.locator('button[name="Form.Action"][value="discard"]').click();
  await expect(page).not.toHaveURL(/\/import\/draft\//);
});

for (const path of ['/scan', '/import']) {
  test(`Scan: a QR code with a link is shown like a pasted link on ${path}`, async ({ page }) => {
    await withCamera(page);
    await page.goto(path);
    await expect(page.locator('[data-scan-view]')).toBeVisible();
    await showRecipeQr(page);
    await expect(page.locator('[data-preview-from]')).toHaveText('example.org', { timeout: 15_000 });
    await expect(page.locator('[data-scan-view]')).toBeHidden();

    // Put away, the same code is not offered again while it is still in the picture.
    await page.locator('[data-preview-back]').click();
    await expect(page.locator('[data-scan-view]')).toBeVisible();
    await page.waitForTimeout(3000);
    await expect(page.locator('[data-preview-from]')).toBeHidden();
  });
}

test('Scan: a pasted shopping list is checked before it goes on ours', async ({ page }) => {
  await withClipboard(page, 'Einkaufsliste:\n- Zahnstocher\n- Backpapier');
  await page.goto('/scan');
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await page.getByRole('button', { name: 'Hinzufügen', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Auf die Einkaufsliste?' })).toBeVisible();
  await page.getByLabel('Zahnstocher übernehmen').uncheck();
  await page.getByLabel('Eintrag 2').fill('Backpapier breit');
  await page.getByRole('button', { name: 'Auf die Liste' }).click();
  await expect(page).toHaveURL(/\/shopping$/);
  await expect(page.getByText('Backpapier breit').first()).toBeVisible();
  await expect(page.getByText('Zahnstocher')).toHaveCount(0);
});
