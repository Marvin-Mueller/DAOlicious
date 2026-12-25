import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Check a product" on the shopping list. Playwright has no camera, so the sheet
// falls back to the number field, which is also the path for people who cannot or do not want
// to use the camera. The demo DB seeds three products (ingest/sample_products): a red one
// (tomato for the histamine-sensitive "Standard" person), a green one and one with lines the
// knowledge base does not know ("not sure"). Phone run only: the sheet is a phone tool.
// "Today for" is pinned to "Standard": parallel specs add people to the shared demo household
// for a moment (scanner-traces avoids traces of nuts), and the whole household would then
// turn the green product red.

test('Check a product: number field, answer, next product, wrong number', { tag: '@ingest' }, async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await context.addCookies([{ name: 'dao-fuer', value: 'standard', url: baseURL! }]);
  await page.goto('/shopping');
  await page.getByRole('button', { name: 'Produkt prüfen' }).click();
  const sheet = page.locator('#scan');
  await expect(sheet).toBeVisible();
  // No camera in the test browser: the hint says so and the field stays.
  await expect(sheet.getByText('Kamera nicht verfügbar')).toBeVisible();
  const field = sheet.getByLabel('Oder Nummer eintippen');
  await field.fill('2000 0000 0001 5');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());

  // The answer for "Today for", in the same sheet, with the reason and the source.
  await expect(sheet).toBeVisible();
  await expect(page).toHaveURL(/scan=2000000000015/);
  await expect(sheet.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();
  const panel = sheet.locator('.verdict-panel');
  await expect(panel).toContainText('Passt nicht');
  await expect(panel.locator('.why__item')).toContainText('Tomate');
  await expect(sheet.getByText(/Daten: Open Food Facts, Stand/)).toBeVisible();
  await expectNoHorizontalScroll(page);

  // "Next product" goes back to the number field; a fully known product is green.
  await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
  await expect(sheet).toBeVisible();
  await field.fill('2000000000022');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());
  await expect(sheet.locator('.verdict-panel')).toContainText('Passt');
  await expect(sheet.locator('.verdict-panel')).not.toContainText('Passt nicht');

  // Lines the knowledge base does not know: never green, it says what is missing.
  await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
  await field.fill('2000000000039');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());
  await expect(sheet.getByText('Nicht sicher bewertbar')).toBeVisible();
  await expect(sheet.locator('.verdict-panel')).toHaveCount(0);

  // A wrong check digit comes back to the field with a hint and the typed number.
  await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
  await field.fill('2000000000016');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());
  await expect(sheet.getByText('Diese Nummer stimmt nicht.')).toBeVisible();
  await expect(field).toHaveValue('2000000000016');

  // Closing takes the step out of the address: a reload does not open the sheet again.
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect(sheet).toBeHidden();
  await expect(page).not.toHaveURL(/scan=/);
});

test('Check a product: a product checked before is one tap away, with its answer', { tag: '@ingest' }, async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await context.addCookies([{ name: 'dao-fuer', value: 'standard', url: baseURL! }]);
  await page.goto('/shopping?scan=1');
  const sheet = page.locator('#scan');
  await sheet.getByLabel('Oder Nummer eintippen').fill('2000000000015');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen', exact: true }).click());
  await expect(sheet.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();
  // The list belongs to the first step, not to an answer.
  const recent = sheet.getByRole('region', { name: 'Zuletzt geprüft' });
  await expect(recent).toHaveCount(0);
  await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());

  // Other specs check products in the same household: only this row counts.
  const row = recent.getByRole('button', { name: /Tomatensauce Demo/ });
  await expect(row).toContainText('Passt nicht');
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => row.click());
  await expect(sheet).toBeVisible();
  await expect(page).toHaveURL(/scan=2000000000015/);
  await expect(sheet.locator('.verdict-panel')).toContainText('Passt nicht');
});

test('Check a product: the app-icon shortcut opens the sheet right away', { tag: '@ingest' }, async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.goto('/shopping?scan=1');
  await expect(page.locator('#scan')).toBeVisible();
  await expect(page.getByLabel('Oder Nummer eintippen')).toBeVisible();
});

test('Check a product: an unknown barcode is looked up in the background', { tag: '@ingest' }, async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.goto('/shopping?scan=1');
  const sheet = page.locator('#scan');
  // An in-store barcode no demo product carries (0046 is the demo oat bar). The E2E run sends
  // lookups to a closed local port (scripts/e2e.sh), so the lookup fails; the sheet ends calm, never blank.
  await sheet.getByLabel('Oder Nummer eintippen').fill('2000000000091');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());
  await expect(page).toHaveURL(/scan=2000000000091/);
  await expect(sheet.getByText(/Produkt nicht gefunden|Nachschlagen hat nicht geklappt/)).toBeVisible({ timeout: 45_000 });
  await expect(sheet).toBeVisible();
});

test('Check a product: the self-hosted barcode reader loads and runs under the CSP', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.addInitScript(() => {
    (window as unknown as { cspViolations: string[] }).cspViolations = [];
    document.addEventListener('securitypolicyviolation', e => {
      (window as unknown as { cspViolations: string[] }).cspViolations.push(`${e.effectiveDirective} ${e.blockedURI}`);
    });
  });
  await page.goto('/shopping');
  const found = await page.evaluate(async () => {
    await new Promise<void>((resolve, reject) => {
      const script = document.createElement('script');
      script.src = '/lib/barcode/zxing-reader.min.js';
      script.onload = () => resolve();
      script.onerror = () => reject(new Error('reader script missing'));
      document.head.append(script);
    });
    type Reader = {
      prepareZXingModule: (o: object) => void;
      readBarcodes: (d: ImageData, o: object) => Promise<unknown[]>;
    };
    const zxing = (window as unknown as { ZXingWASM: Reader }).ZXingWASM;
    zxing.prepareZXingModule({
      overrides: { locateFile: (path: string, prefix: string) => path.endsWith('.wasm') ? `/lib/barcode/${path}` : prefix + path },
      fireImmediately: true,
    });
    return (await zxing.readBarcodes(new ImageData(64, 64), { formats: ['EAN13'] })).length;
  });
  expect(found).toBe(0);
  expect(await page.evaluate(() => (window as unknown as { cspViolations: string[] }).cspViolations)).toEqual([]);
});

// A stand-in camera: a grey canvas stream that answers after a short delay, like a real one,
// so the starts of an in-place re-render (`toggle` and `enhancedload`) really overlap. Every
// track handed out is kept, so the test can see whether one is left running.
type FakeCamera = { tracks: MediaStreamTrack[]; calls: number; hidden: boolean };
const fakeCamera = () => {
  const cam: FakeCamera = { tracks: [], calls: 0, hidden: false };
  (window as unknown as { cam: FakeCamera }).cam = cam;
  Object.defineProperty(document, 'visibilityState', { get: () => (cam.hidden ? 'hidden' : 'visible') });
  const getUserMedia = async () => {
    cam.calls++;
    await new Promise(r => setTimeout(r, 250));
    const canvas = document.createElement('canvas');
    canvas.width = 320;
    canvas.height = 240;
    const context = canvas.getContext('2d')!;
    setInterval(() => { context.fillStyle = '#888'; context.fillRect(0, 0, 320, 240); }, 100);
    const stream = canvas.captureStream(10);
    cam.tracks.push(...stream.getTracks());
    return stream;
  };
  Object.defineProperty(navigator, 'mediaDevices', { value: { getUserMedia }, configurable: true });
};

const liveTracks = (page: import('@playwright/test').Page) =>
  page.evaluate(() => (window as unknown as { cam: FakeCamera }).cam.tracks.filter(t => t.readyState === 'live').length);

test('Check a product: the camera keeps working after "Next product" and after the background', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.addInitScript(fakeCamera);
  await page.goto('/shopping?scan=2000000000015');
  const sheet = page.locator('#scan');
  await expect(sheet.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();

  // Next product: back on the camera step with exactly one running camera, no "no camera" hint.
  await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
  const view = sheet.locator('[data-scan-view][data-state="live"]');
  await expect(view).toBeVisible();
  await expect(sheet.getByText('Kamera nicht verfügbar')).toBeHidden();
  await expect.poll(() => liveTracks(page)).toBe(1);
  // Overlapping starts are settled, not stacked: still one camera a moment later.
  await page.waitForTimeout(600);
  expect(await liveTracks(page)).toBe(1);
  await expect(view).toBeVisible();

  // App in the background frees the camera; back in front it comes back on its own.
  await page.evaluate(() => {
    (window as unknown as { cam: FakeCamera }).cam.hidden = true;
    document.dispatchEvent(new Event('visibilitychange'));
  });
  await expect.poll(() => liveTracks(page)).toBe(0);
  await page.evaluate(() => {
    (window as unknown as { cam: FakeCamera }).cam.hidden = false;
    document.dispatchEvent(new Event('visibilitychange'));
  });
  await expect.poll(() => liveTracks(page)).toBe(1);
  await expect(view).toBeVisible();
  await expect(sheet.getByText('Kamera nicht verfügbar')).toBeHidden();

  // Closing stops it.
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect.poll(() => liveTracks(page)).toBe(0);
});

test('Check a product: after a page change the camera plays in a video this page made itself', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  // iOS 27 never paints a camera picture in a <video> that came out of a DOMParser document, as
  // every one does after an enhanced navigation. Chromium paints it anyway, so mark those instead.
  await page.addInitScript(fakeCamera);
  await page.addInitScript(() => {
    const parse = DOMParser.prototype.parseFromString;
    DOMParser.prototype.parseFromString = function (...args) {
      const parsed = parse.apply(this, args);
      parsed.querySelectorAll('video').forEach(v => Object.assign(v, { parsedElsewhere: true }));
      return parsed;
    };
  });
  await page.goto('/week');
  await page.locator('.tabbar').getByRole('link', { name: 'Einkauf' }).click();
  await expect(page).toHaveURL(/\/shopping/);
  const video = page.locator('#scan video');
  const parsedElsewhere = () => video.evaluate(v => 'parsedElsewhere' in v);
  await expect.poll(parsedElsewhere).toBe(true);

  await page.getByRole('button', { name: 'Produkt prüfen' }).click();
  await expect(page.locator('#scan [data-scan-view][data-state="live"]')).toBeVisible();
  expect(await parsedElsewhere()).toBe(false);
  expect(await video.evaluate((v: HTMLVideoElement) => v.muted && v.playsInline && !v.paused && v.srcObject !== null)).toBe(true);
  expect(await liveTracks(page)).toBe(1);
});

test('Check a product: tapping a product checked before stops the camera', async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await context.addCookies([{ name: 'dao-fuer', value: 'standard', url: baseURL! }]);
  await page.goto('/shopping?scan=1');
  const sheet = page.locator('#scan');
  await sheet.getByLabel('Oder Nummer eintippen').fill('2000000000046');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen', exact: true }).click());

  // The camera is reading a frame when the row is tapped, and finds another product in it.
  await page.addInitScript(fakeCamera);
  await page.addInitScript(() => {
    const reader = { reading: false, tapped: () => {}, checks: 0 };
    const tapped = new Promise<void>(resolve => { reader.tapped = resolve; });
    Object.assign(window, { reader, BarcodeDetector: class {
      static getSupportedFormats = async () => ['ean_13'];
      detect = async () => {
        reader.reading = true;
        await tapped;
        return [{ rawValue: '2000000000015', format: 'ean_13' }];
      };
    } });
    document.addEventListener('submit', () => {
      reader.checks++;
      reader.tapped();
    });
  });
  await page.goto('/shopping?scan=1');
  await expect.poll(() => page.evaluate(() => (window as unknown as { reader: { reading: boolean } }).reader.reading)).toBe(true);
  await afterPost(page, () => sheet.locator('.scan-recent button[value="2000000000046"]').click());

  await expect(page).toHaveURL(/scan=2000000000046/);
  await expect.poll(() => liveTracks(page)).toBe(0);
  expect(await page.evaluate(() => (window as unknown as { reader: { checks: number } }).reader.checks)).toBe(1);
});

// A stand-in barcode reader next to the stand-in camera: it finds what the test holds in front of it.
type HeldCode = { held: string | null; submits: number };
const fakeReader = () => {
  const reader: HeldCode = { held: null, submits: 0 };
  Object.assign(window, { reader, BarcodeDetector: class {
    static getSupportedFormats = async () => ['ean_13'];
    detect = async () => (reader.held ? [{ rawValue: reader.held, format: 'ean_13' }] : []);
  } });
  window.addEventListener('submit', () => { reader.submits++; }, true);
};
const holdUp = (page: import('@playwright/test').Page, code: string | null) =>
  page.evaluate(held => { (window as unknown as { reader: HeldCode }).reader.held = held; }, code);
const submits = (page: import('@playwright/test').Page) =>
  page.evaluate(() => (window as unknown as { reader: HeldCode }).reader.submits);

test('Check a product: without a connection the camera goes on, and the code is sent once it is back', { tag: '@ingest' }, async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await context.addCookies([{ name: 'dao-fuer', value: 'standard', url: baseURL! }]);
  await page.goto('/shopping?scan=1');
  const sheet = page.locator('#scan');
  const field = sheet.getByLabel('Oder Nummer eintippen');
  await field.fill('2000000000046');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen', exact: true }).click());

  await page.addInitScript(fakeCamera);
  await page.addInitScript(fakeReader);
  await page.goto('/shopping?scan=1');
  const view = sheet.locator('[data-scan-view][data-state="live"]');
  const hint = sheet.getByText('Ohne Verbindung kann ich keine Produkte nachschlagen.');
  await expect(view).toBeVisible();
  await expect(hint).toBeHidden();

  // The connection goes while the sheet is open: a tapped row and a typed number are not sent.
  await context.setOffline(true);
  await expect(hint).toBeVisible();
  await sheet.locator('.scan-recent button[value="2000000000046"]').click();
  await expect(page.locator('.notice--client')).toBeVisible();
  expect(await liveTracks(page)).toBe(1);
  await field.fill('2000000000022');
  await sheet.getByRole('button', { name: 'Prüfen', exact: true }).click();
  await expect.poll(() => submits(page)).toBe(2);
  expect(await liveTracks(page)).toBe(1);

  // The typed number is still waiting: the camera does not put another product in its place.
  await holdUp(page, '2000000000015');
  await page.waitForTimeout(800);
  await expect(field).toHaveValue('2000000000022');
  expect(await submits(page)).toBe(2);
  // Nor while the person is still in the emptied field.
  await field.fill('');
  await page.waitForTimeout(800);
  await expect(field).toHaveValue('');
  expect(await submits(page)).toBe(2);

  // A code read by the camera is tried once, not with every frame, and stays in the field.
  await field.blur();
  await expect(field).toHaveValue('2000000000015');
  await page.waitForTimeout(800);
  expect(await submits(page)).toBe(3);
  expect(await liveTracks(page)).toBe(1);
  await expect(view).toBeVisible();

  // Back online with the package still in front of the camera: the answer comes by itself.
  await context.setOffline(false);
  await expect(sheet.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();
  await expect.poll(() => liveTracks(page)).toBe(0);
  expect(await submits(page)).toBe(4);
});

test('Check a product: with a full list the sheet stays on the screen, also with an error in it', { tag: '@ingest' }, async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  // A small phone and every demo product, so the sheet is too tall whatever other specs checked before.
  await page.setViewportSize({ width: 390, height: 700 });
  const sheet = page.locator('#scan');
  const field = sheet.getByLabel('Oder Nummer eintippen');
  await page.addInitScript(fakeCamera);
  await page.addInitScript(fakeReader);
  await page.goto('/shopping?scan=1');
  for (const code of ['2000000000022', '2000000000039', '2000000000046', '2000000000053', '2000000000015']) {
    await field.fill(code);
    await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen', exact: true }).click());
    await expect(page).toHaveURL(new RegExp(`scan=${code}`));
    await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
  }
  await expect(sheet.locator('[data-scan-view][data-state="live"]')).toBeVisible();
  const top = () => sheet.evaluate(el => el.getBoundingClientRect().top);
  expect(await top()).toBeGreaterThan(0);

  await context.setOffline(true);
  await expect(sheet.getByText('Ohne Verbindung kann ich keine Produkte nachschlagen.')).toBeVisible();
  await field.fill('2000000000022');
  await sheet.getByRole('button', { name: 'Prüfen', exact: true }).click();
  await expect(sheet.locator('.notice--client')).toBeVisible();
  expect(await top()).toBeGreaterThan(0);

  // A row at the very end opens its answer from the top.
  await context.setOffline(false);
  await afterPost(page, () => sheet.locator('.scan-recent .row').last().click());
  await expect(sheet.getByRole('button', { name: 'Fertig' })).toBeInViewport({ ratio: 1 });
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect(sheet).toBeHidden();
});

test('Check a product: after a number sent with Enter the camera reads on, also with the cursor in the field', { tag: '@ingest' }, async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.addInitScript(fakeCamera);
  await page.addInitScript(fakeReader);
  await page.goto('/shopping?scan=1');
  const sheet = page.locator('#scan');
  const field = sheet.getByLabel('Oder Nummer eintippen');
  await expect(sheet.locator('[data-scan-view][data-state="live"]')).toBeVisible();
  await field.fill('2000000000016');
  await afterPost(page, () => field.press('Enter'));
  await expect(sheet.getByText('Diese Nummer stimmt nicht.')).toBeVisible();
  await expect(field).not.toBeFocused();
  await holdUp(page, '2000000000015');
  await expect(sheet.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();

  // Typed and emptied again: the cursor left in the field blocks only for a moment.
  await holdUp(page, null);
  await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
  await expect(sheet.locator('[data-scan-view][data-state="live"]')).toBeVisible();
  await field.fill('2');
  await field.fill('');
  await holdUp(page, '2000000000015');
  await page.waitForTimeout(800);
  await expect(field).toBeFocused();
  await expect(field).toHaveValue('');
  await expect(sheet.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();
});

test('Check a product: a typed number is not replaced once the connection is back, closing clears it', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.addInitScript(fakeCamera);
  await page.addInitScript(fakeReader);
  await page.goto('/shopping?scan=1');
  const sheet = page.locator('#scan');
  const field = sheet.getByLabel('Oder Nummer eintippen');
  await expect(sheet.locator('[data-scan-view][data-state="live"]')).toBeVisible();
  await context.setOffline(true);
  await field.fill('2000000000022');
  await sheet.getByRole('button', { name: 'Prüfen', exact: true }).click();
  await holdUp(page, '2000000000015');
  await context.setOffline(false);
  await page.waitForTimeout(800);
  await expect(field).toHaveValue('2000000000022');
  expect(await submits(page)).toBe(1);

  // Closed and opened again, the camera reads as usual.
  await holdUp(page, null);
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect(sheet).toBeHidden();
  await page.getByRole('button', { name: 'Produkt prüfen' }).click();
  await expect(field).toHaveValue('');
  await holdUp(page, '2000000000015');
  await expect(sheet.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();
});

test('Check a product: two packages without a connection are tried once each, and again after a pause', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.addInitScript(fakeCamera);
  await page.addInitScript(fakeReader);
  await page.goto('/shopping?scan=1');
  await expect(page.locator('#scan [data-scan-view]')).toBeVisible();
  await context.setOffline(true);
  for (let round = 0; round < 3; round++) {
    await holdUp(page, '2000000000015');
    await page.waitForTimeout(400);
    await holdUp(page, '2000000000022');
    await page.waitForTimeout(400);
  }
  expect(await submits(page)).toBe(2);

  // Out of the picture for a moment and held up again: the person wants another try.
  await holdUp(page, null);
  await page.waitForTimeout(3000);
  await holdUp(page, '2000000000015');
  await expect.poll(() => submits(page)).toBe(3);
});

test('Check a product: a check the server never answered gives the camera back', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.addInitScript(fakeCamera);
  await page.addInitScript(fakeReader);
  await page.addInitScript(() => {
    Object.assign(MediaStreamTrack.prototype, { getCapabilities: () => ({ torch: true }), applyConstraints: async () => {} });
  });
  await page.goto('/shopping?scan=1');
  const sheet = page.locator('#scan');
  await expect(sheet.locator('[data-scan-view][data-state="live"]')).toBeVisible();
  const torch = sheet.locator('[data-scan-torch]');
  await torch.click();
  await expect(torch).toHaveAttribute('aria-pressed', 'true');

  // Held back for good; the app gives up after this form's own time instead of 10 seconds.
  await page.context().route('**/shopping/check-product', () => {});
  await sheet.locator('[data-scan-form]').evaluate((form: HTMLFormElement) => { form.dataset.busyTimeout = '500'; });
  await holdUp(page, '2000000000015');
  await expect.poll(() => liveTracks(page)).toBe(0);
  await expect(page.locator('.notice--client')).toBeVisible();
  await expect.poll(() => liveTracks(page)).toBe(1);
  // A new stream starts with the light off, and the button says so.
  await expect(torch).toHaveAttribute('aria-pressed', 'false');
  // The same code is still in the picture: no endless round of tries.
  await page.waitForTimeout(800);
  expect(await submits(page)).toBe(1);
  await expect(sheet.locator('[data-scan-view][data-state="live"]')).toBeVisible();
});

test('Check a product: a check that fails in the background leaves the camera off until the page is back', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.addInitScript(fakeCamera);
  await page.addInitScript(fakeReader);
  await page.goto('/shopping?scan=1');
  const sheet = page.locator('#scan');
  await expect(sheet.locator('[data-scan-view][data-state="live"]')).toBeVisible();
  await page.context().route('**/shopping/check-product', () => {});
  await sheet.locator('[data-scan-form]').evaluate((form: HTMLFormElement) => { form.dataset.busyTimeout = '1000'; });
  await holdUp(page, '2000000000015');
  await expect.poll(() => submits(page)).toBe(1);

  const setHidden = (hidden: boolean) => page.evaluate(value => {
    (window as unknown as { cam: FakeCamera }).cam.hidden = value;
    document.dispatchEvent(new Event('visibilitychange'));
  }, hidden);
  const calls = () => page.evaluate(() => (window as unknown as { cam: FakeCamera }).cam.calls);
  await setHidden(true);
  await expect(page.locator('.notice--client')).toBeVisible();
  await page.waitForTimeout(500);
  expect(await calls()).toBe(1);
  await setHidden(false);
  await expect.poll(() => liveTracks(page)).toBe(1);
  expect(await calls()).toBe(2);
});
