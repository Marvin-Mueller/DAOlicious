import type { Page } from '@playwright/test';
import { test, expect, addOwnLine, expectNoHorizontalScroll, tickLine } from './fixtures';
import { withClipboard } from './clipboard';
import { showChecks, showPage, showRecipeQr, withBarcodes, withCamera, withoutBarcodeReader, withQrCode } from './camera';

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
  await expect(page.locator('[data-scan-view][data-state="live"]')).toBeVisible();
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
  // Without a camera the field is there at once.
  const field = page.getByLabel('Link, Text oder Nummer');
  await expect(field).toBeVisible();
  await field.fill('2000000000016');
  await page.getByRole('button', { name: 'Los', exact: true }).click();
  await expect(page.getByText('Diese Nummer stimmt nicht.')).toBeVisible();
  await field.fill('Tomate');
  await page.getByRole('button', { name: 'Los', exact: true }).click();
  await expect(page).toHaveURL(/\/recipes\?q=Tomate/);
});

test('Scan: from the shopping list the round button answers a number and keeps the products checked last', async ({ page }) => {
  await page.goto('/shopping');
  await page.locator('.scan-btn').click();
  await expect(page).toHaveURL(/\/scan$/);
  await page.getByLabel('Link, Text oder Nummer').fill('2000000000015');
  await page.getByRole('button', { name: 'Los', exact: true }).click();
  await expect(page).toHaveURL(/\/shopping\?scan=2000000000015/);
  await expect(page.locator('#scan').getByRole('link', { name: 'Nächstes Produkt' })).toBeVisible();

  await page.goto('/scan');
  const recent = page.locator('.scan-recent');
  const product = recent.getByRole('button', { name: /Tomatensauce Demo/ });
  await expect(product).toBeHidden();
  await recent.locator('summary').click();
  await expectNoHorizontalScroll(page);
  await product.click();
  await expect(page).toHaveURL(/\/shopping\?scan=2000000000015/);
});

// On a phone the camera covers the page from the start; beside the rail it is a part of it.
const besideTheRail = { width: 1024, height: 900 };

test('Scan: with a running camera the field for words waits until it is needed', async ({ page }) => {
  await page.setViewportSize(besideTheRail);
  await withCamera(page);
  await page.goto('/scan');
  const view = page.locator('[data-scan-view][data-state="live"]');
  await expect(view).toBeVisible();
  const field = page.getByLabel('Link, Text oder Nummer');
  await expect(field).toBeHidden();
  const type = page.getByRole('button', { name: 'Eintippen' });
  await expect(type).toHaveCSS('opacity', '0');

  // The keyboard reaches it at any time.
  await page.locator('[data-scan-files] input[type=file]').focus();
  for (let i = 0; i < 4 && !(await type.evaluate(el => el === document.activeElement)); i++) await page.keyboard.press('Tab');
  await expect(type).toBeFocused();
  await expect(type).toHaveCSS('opacity', '1');
  await page.keyboard.press('Enter');
  await expect(field).toBeFocused();

  // For everyone else it comes with the hint.
  await page.goto('/scan');
  await expect(view).toBeVisible();
  await expect(type).toHaveCSS('opacity', '0');
  const below = page.locator('.add-recipe__more');
  const before = (await below.boundingBox())!.y;
  await expect(view.getByText('Näher ran und ruhig halten')).toBeVisible({ timeout: 10_000 });
  await expect(type).toHaveCSS('opacity', '1');
  // Nothing moves away under a finger.
  expect((await below.boundingBox())!.y).toBe(before);
  await type.click();
  await expect(field).toBeFocused();
});

test('Scan: the way to type comes back after a refresh in place and a photo that was not sent', async ({ page, context }) => {
  await page.setViewportSize(besideTheRail);
  await withCamera(page);
  await page.goto('/scan');
  const view = page.locator('[data-scan-view][data-state="live"]');
  const hint = view.getByText('Näher ran und ruhig halten');
  const type = page.getByRole('button', { name: 'Eintippen' });
  await expect(hint).toBeVisible({ timeout: 10_000 });

  await page.evaluate(() => (window as unknown as { Blazor: { navigateTo: (to: string) => void } }).Blazor.navigateTo('/scan'));
  await expect(hint).toHaveCount(0);
  await expect(hint).toBeVisible({ timeout: 10_000 });
  await expect(type).toHaveCSS('opacity', '1');

  await context.setOffline(true);
  await page.getByRole('button', { name: 'Foto machen' }).click();
  // The camera goes on here (ADR 0098): the photo leaves again, the page stays.
  await expect(page.locator('[data-scan-any] [data-scan-offline]')).toBeVisible();
  await expect(page.locator('[data-scan-keep]')).toBeHidden();
  await expect(hint).toBeVisible({ timeout: 10_000 });
  await expect(type).toHaveCSS('opacity', '1');
  await context.setOffline(false);
});

test('Scan: a code read without a connection does not keep the camera from the next one', async ({ page, context }) => {
  await withCamera(page);
  await page.addInitScript(() => {
    Object.assign(window, {
      codeSeen: null,
      BarcodeDetector: class {
        static getSupportedFormats = async () => ['ean_13', 'qr_code'];
        detect = async () => [(window as unknown as { codeSeen: object | null }).codeSeen].filter(Boolean);
      },
    });
  });
  const see = (rawValue: string, format: string) => page.evaluate(
    code => { Object.assign(window, { codeSeen: { ...code, cornerPoints: [] } }); }, { rawValue, format });
  await page.goto('/scan');
  await expect(page.locator('[data-scan-view][data-state="live"]')).toBeVisible();
  await context.setOffline(true);
  await see('https://www.instagram.com/p/abc/', 'qr_code');
  await expect(page.locator('[data-scan-form] [name=text]')).toHaveValue(/instagram/, { timeout: 15_000 });

  await see('2000000000015', 'ean_13');
  await context.setOffline(false);
  await expect(page.locator('[data-keep-now]').getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible({ timeout: 15_000 });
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
  const view = page.locator('[data-scan-view][data-state="live"]');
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

// An iPhone has no reader of its own for a page. Each browser hands over the picture the best way it can.
for (const missing of [[], ['VideoFrame'], ['VideoFrame', 'OffscreenCanvas']]) {
  test(`Scan: the picture is read beside the page, so nothing stutters${missing.map(m => `, without ${m}`).join('')}`, async ({ page }) => {
    await page.addInitScript(names => names.forEach(n => Reflect.deleteProperty(window, n)), ['BarcodeDetector', ...missing]);
    await withBarcodes(page);
    await withCamera(page);
    await page.goto('/scan');
    await expect(page.locator('[data-scan-view][data-state="live"]')).toBeVisible();
    await page.evaluate(() => { window.cameraShows = window.drawBarcode('2000000000015'); });
    await expect(page.locator('[data-keep-now]').getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible({ timeout: 15_000 });
    expect(page.workers().filter(w => /\/js\/pages\/scan-worker\.\w+\.js$/.test(w.url())).length).toBeGreaterThan(0);
    expect(await page.evaluate(() => 'ZXingWASM' in window)).toBe(false);
  });
}

test('Scan: the picture fills the screen, typing brings the page back', async ({ page }) => {
  await withCamera(page);
  await page.goto('/scan');
  const view = page.locator('[data-scan-view]');
  await expect(view).toBeVisible();
  const screen = page.viewportSize()!;
  await expect.poll(() => view.boundingBox()).toEqual({ x: 0, y: 0, ...screen });
  await expect(page.locator('.tabbar')).toBeHidden();
  for (const way of ['[data-scan-files] label', '.scan-any__more']) {
    const box = (await page.locator(way).boundingBox())!;
    expect(Math.min(box.width, box.height)).toBeGreaterThanOrEqual(44);
  }

  // The way to tell a recipe would lie on the shutter: it waits with the other ways of the page.
  const tell = page.getByRole('link', { name: 'Erzählen' });
  await expect(tell).toBeHidden();

  await page.getByRole('button', { name: 'Tippen und mehr' }).click();
  await expect(page.locator('#scan-text')).toBeFocused();
  await expect(tell).toBeVisible();
  expect((await view.boundingBox())!.height).toBeLessThan(screen.height * 0.7);
  await expect(view).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('Scan: what is read appears on the photo while it is read', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  await page.goto('/scan');
  await page.locator('[data-scan-files] input[type=file]').setInputFiles({ name: 'zettel.png', mimeType: 'image/png', buffer: png });
  await expect(page.locator('.scan-reading__items li').first()).toBeVisible({ timeout: 30_000 });
  await expect(page).toHaveURL(/\/scan\//);
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  await page.locator('button[name="Form.Action"][value="discard"]').click();
  await expect(page).not.toHaveURL(/\/import\/draft\//);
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
    await expect(page.locator('[data-scan-view][data-state="live"]')).toBeVisible();
    let looks = 0;
    page.on('request', r => { if (/rezept/.test(r.postData() ?? '')) looks++; });
    await showRecipeQr(page);
    await expect(page.locator('[data-preview-from]')).toHaveText('example.org', { timeout: 15_000 });
    await expect(page.locator('[data-scan-view]')).toBeHidden();
    // Its page is read only once the person adds it.
    expect(looks).toBe(0);

    // Put away, the same code is not offered again while it is still in the picture.
    await page.locator('[data-preview-back]').click();
    await expect(page.locator('[data-scan-view]')).toBeVisible();
    await page.waitForTimeout(3000);
    await expect(page.locator('[data-preview-from]')).toBeHidden();
  });
}

// The link lets somebody into the household: it must never be sent on as words.
const watchPosts = (page: Page) => {
  const sent: string[] = [];
  page.on('request', r => { if (r.method() === 'POST' && /\/(scan|import)(?!\/ready)/.test(r.url())) sent.push(r.url()); });
  return sent;
};

for (const kind of ['invite', 'guest', 'host']) {
  test(`Scan: a pasted /${kind} link is opened, not sent`, async ({ page, baseURL }) => {
    await withClipboard(page, `Komm dazu: ${baseURL}/${kind}/kein-echter-code.`);
    await page.goto('/scan');
    const sent = watchPosts(page);
    await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
    await expect(page).toHaveURL(new RegExp(`/${kind}/kein-echter-code$`));
    expect(sent).toEqual([]);
  });
}

test('Scan: an invitation in front of the camera is opened, not sent', async ({ page, baseURL }) => {
  await withCamera(page);
  await withQrCode(page, `${baseURL}/invite/kein-echter-code`);
  const sent = watchPosts(page);
  await page.goto('/scan');
  await expect(page).toHaveURL(/\/invite\/kein-echter-code$/, { timeout: 15_000 });
  expect(sent).toEqual([]);
});

test('Scan: an Instagram post as a QR code leads to its screenshots, a profile is no find', async ({ page, context }) => {
  await withCamera(page);
  await withQrCode(page, 'https://www.instagram.com/p/abc/');
  await page.goto('/scan');
  await expect(page).toHaveURL(/\/import\?url=/, { timeout: 15_000 });

  const other = await context.newPage();
  await withCamera(other);
  await withQrCode(other, 'https://www.instagram.com/eine_marke/');
  await other.goto('/scan');
  await expect(other.locator('[data-scan-hint]')).not.toBeEmpty({ timeout: 10_000 });
  await expect(other.locator('[data-scan-found]')).toBeHidden();
  await expect(other).toHaveURL(/\/scan$/);
});

for (const path of ['/scan', '/import']) {
  test(`Scan: without the reader of codes the camera still takes photos on ${path}`, async ({ page }) => {
    await withCamera(page);
    await withoutBarcodeReader(page);
    await page.goto(path);
    await expect(page.getByRole('button', { name: 'Foto machen' })).toBeVisible();
    await page.waitForTimeout(1000);
    await expect(page.getByRole('button', { name: 'Foto machen' })).toBeVisible();
    await expect(page.getByText('Kamera nicht verfügbar')).toBeHidden();
  });
}

test('Scan: a pasted shopping list is checked before it goes on ours', async ({ page }) => {
  await withClipboard(page, '- Zahnstocher\n- Backpapier');
  await page.goto('/scan');
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await page.getByRole('button', { name: 'Hinzufügen', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Auf die Einkaufsliste?' })).toBeVisible();
  await page.locator('.list-check__take', { has: page.getByLabel('Zahnstocher übernehmen') }).click();
  await expect(page.getByLabel('Zahnstocher übernehmen')).not.toBeChecked();
  await page.getByLabel('Eintrag 2').fill('Backpapier breit');
  await page.getByRole('button', { name: 'Auf die Liste' }).click();
  await expect(page).toHaveURL(/\/shopping$/);
  await expect(page.getByText('Backpapier breit').first()).toBeVisible();
  await expect(page.getByText('Zahnstocher')).toHaveCount(0);
});

test('Scan: a pasted list with a title is added at once, one message says so and undoes it', async ({ page }) => {
  await withClipboard(page, 'Einkaufsliste:\n- Zahnseide\n- Alufolie');
  await page.goto('/scan');
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await page.getByRole('button', { name: 'Hinzufügen', exact: true }).click();
  const note = page.locator('[data-added-note]');
  await expect(note.getByRole('link', { name: '2 auf der Einkaufsliste' })).toBeVisible();
  // Something more joins the same message instead of a second one.
  await page.evaluate(() => (window as unknown as { dao: { added(part: object): void } }).dao.added(
    { entry: 'x', icon: 'bag', count: 3, name: null, words: '3 auf der Einkaufsliste', href: '/shopping' }));
  await expect(note.getByRole('link', { name: '5 auf der Einkaufsliste' })).toBeVisible();
  await expect(note.getByRole('listitem')).toHaveCount(1);
  await note.getByRole('button', { name: 'Rückgängig' }).click();
  // The entry nobody knows stays, the real one is taken back.
  await expect(note.getByRole('link', { name: '3 auf der Einkaufsliste' })).toBeVisible();
  await expect(note.getByText('Seither geändert')).toBeVisible();
  await page.goto('/shopping');
  await expect(page.getByText('Alufolie')).toHaveCount(0);
});

test('Scan: the message about what was added goes with the cross or a swipe, what it says stays', async ({ page }) => {
  await withClipboard(page, 'Einkaufsliste:\n- Holzspieße');
  const note = page.locator('[data-added-note]');
  const add = async (): Promise<void> => {
    await page.goto('/scan');
    await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
    await page.getByRole('button', { name: 'Hinzufügen', exact: true }).click();
    await expect(note.getByRole('link', { name: '1 auf der Einkaufsliste' })).toBeVisible();
    await expect(page).toHaveURL(/[?&]added=/);
  };

  await add();
  await note.getByRole('button', { name: 'Schließen' }).click();
  await expect(note).toBeHidden();
  await expect(page).not.toHaveURL(/added=/);

  await page.goto('/shopping');
  await expect(page.getByText('Holzspieße').first()).toBeVisible();

  await withClipboard(page, 'Einkaufsliste:\n- Butterbrotpapier');
  await add();
  const box = (await note.boundingBox())!;
  const [x, y] = [box.x + box.width / 2, box.y + box.height / 2];
  await page.mouse.move(x, y);
  await page.mouse.down();
  await page.mouse.move(x + 30, y);
  await page.mouse.up();
  await expect(note).toBeVisible();
  await page.mouse.move(x, y);
  await page.mouse.down();
  await page.mouse.move(x + 90, y, { steps: 3 });
  await page.mouse.up();
  await expect(note).toBeHidden();
  await expect(page).toHaveURL(/\/scan$/);
});

test('Scan: an undo that comes too late says so and leaves the message', async ({ page }) => {
  await withClipboard(page, 'Einkaufsliste:\n- Küchengarn');
  await page.goto('/scan');
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await page.getByRole('button', { name: 'Hinzufügen', exact: true }).click();
  const note = page.locator('[data-added-note]');
  await expect(note.getByRole('link', { name: '1 auf der Einkaufsliste' })).toBeVisible();
  const other = await page.context().newPage();
  await other.goto('/shopping');
  await tickLine(other, 'Küchengarn');
  await other.close();
  await note.getByRole('button', { name: 'Rückgängig' }).click();
  await expect(note.getByText('Seither geändert')).toBeVisible();
  await expect(note.getByRole('link', { name: '1 auf der Einkaufsliste' })).toBeVisible();
  await expect(note.getByRole('button', { name: 'Rückgängig' })).toBeHidden();
});

test.describe('with the live stream', () => {
  test.use({ live: true });

  test('Scan: a change of the household leaves the message as it is', async ({ page }) => {
    await withClipboard(page, 'Einkaufsliste:\n- Backpapier\n- Teelichter');
    await page.goto('/scan');
    await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
    await page.getByRole('button', { name: 'Hinzufügen', exact: true }).click();
    const note = page.locator('[data-added-note]');
    await expect(note.getByRole('link', { name: '2 auf der Einkaufsliste' })).toBeVisible();
    await page.evaluate(() => (window as unknown as { dao: { added(part: object): void } }).dao.added(
      { entry: 'x', icon: 'home', count: 3, name: null, words: '3 zu Hause', href: '/pantry' }));

    const version = page.locator('[data-live-version]').first();
    const refreshed = async (change: () => Promise<void>): Promise<void> => {
      const before = (await version.getAttribute('data-live-version'))!;
      await change();
      await expect(version).not.toHaveAttribute('data-live-version', before);
    };
    await refreshed(async () => {
      const other = await page.context().newPage();
      await other.goto('/shopping');
      const line = other.locator('form[action="/shopping/tick"]', { hasText: 'Backpapier' }).getByRole('button').first();
      // That page follows live too and renders anew for the list itself, which can swallow the tap:
      // it is saved when the page says so after opening it again.
      await expect(async () => {
        if (await line.getAttribute('aria-pressed') !== 'true') await line.click();
        await other.reload();
        await expect(line).toHaveAttribute('aria-pressed', 'true', { timeout: 1000 });
      }).toPass();
      await other.close();
    });
    await expect(note.getByRole('link', { name: '3 zu Hause' })).toBeVisible();

    // The pointer rests on the message, which must not keep its words unseen.
    await refreshed(() => note.getByRole('listitem').first().getByRole('button', { name: 'Rückgängig' }).click());
    await expect(note.getByText('Bleibt: Backpapier')).toBeVisible();
    await expect(note.getByRole('listitem')).toHaveCount(1);
    await expect.poll(() => note.evaluate(e => getComputedStyle(e).opacity)).toBe('1');
  });
});

test('Scan: a pasted list that is a recipe after all is read as one', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  await withClipboard(page, '150 g Hirse\n2 Pastinaken\n1 Prise Salz');
  await page.goto('/scan');
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await page.getByRole('button', { name: 'Hinzufügen', exact: true }).click();
  await page.getByRole('button', { name: /Als Rezept lesen/ }).click();
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  await page.locator('button[name="Form.Action"][value="discard"]').click();
  await expect(page).not.toHaveURL(/\/import\/draft\//);
});

// The model's fixed answer is always "recipe", so each of these corrects it first.
const kinds = [
  // Certain, so it is on the list at once and the message says so.
  { kind: 'Einkaufsliste', field: '', value: '2 auf der Einkaufsliste' },
  { kind: 'Produkt', field: 'Zutaten', value: 'Wasser, Linsen 30 %, Karotten, Salz' },
  { kind: 'Kassenzettel', field: '', value: '1 Zeile gelesen' },
];
for (const { kind, field, value } of kinds) {
  test(`Scan: a photo taken for a recipe is read again as "${kind}"`, { tag: '@ingest' }, async ({ page }) => {
    test.setTimeout(120_000);
    // A receipt is compared with the shopping list, so something has to stand on it.
    if (kind === 'Kassenzettel') {
      await page.goto('/shopping');
      await addOwnLine(page, 'Backpapier');
    }
    await page.goto('/scan');
    await page.locator('[data-scan-files] input[type=file]').setInputFiles({ name: 'zettel.png', mimeType: 'image/png', buffer: png });
    await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
    await page.getByRole('link', { name: /Etwas anderes\?/ }).click();
    await page.getByRole('button', { name: kind, exact: true }).click();
    if (field) await expect(page.getByLabel(field, { exact: true })).toHaveValue(value, { timeout: 60_000 });
    else if (kind === 'Einkaufsliste') {
      await expect(page.getByRole('link', { name: value })).toBeVisible({ timeout: 60_000 });
      // The list belongs to the whole household: what was read must not wait there for the other specs.
      await page.locator('[data-added-note]').getByRole('button', { name: 'Rückgängig' }).click();
      await expect(page.locator('[data-added-note]')).toBeHidden();
      await page.goto('/shopping');
      await expect(page.getByText('2 l Milch')).toHaveCount(0);
    }
    else await expect(page.getByText(value).first()).toBeVisible({ timeout: 60_000 });
  });
}

for (const [where, size] of [['on a phone', null], ['beside the rail', besideTheRail]] as const) test(`Scan: nothing moves while the page finds out about camera and clipboard, ${where}`, async ({ page }) => {
  if (size) await page.setViewportSize(size);
  await page.addInitScript(() => {
    const seen = window as unknown as { shifts: number };
    seen.shifts = 0;
    new PerformanceObserver(list => {
      for (const entry of list.getEntries()) seen.shifts += (entry as unknown as { value: number }).value;
    }).observe({ type: 'layout-shift', buffered: true });
  });
  for (const path of ['/scan', '/import']) {
    await page.goto(path);
    await expect(page.getByText('Kamera nicht verfügbar')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Einfügen', exact: true })).toBeVisible();
    await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))));
    expect(await page.evaluate(() => (window as unknown as { shifts: number }).shifts), path).toBeLessThan(0.001);
  }
});
