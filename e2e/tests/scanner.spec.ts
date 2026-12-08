import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Check a product" on the shopping list (wish 13c). Playwright has no camera, so the sheet
// falls back to the number field, which is also the path for people who cannot or do not want
// to use the camera. The demo DB seeds three products (ingest/sample_products): a red one
// (tomato for the histamine-sensitive "Standard" person), a green one and one with lines the
// knowledge base does not know ("not sure"). Phone run only: the sheet is a phone tool.

test('Check a product: number field, answer, next product, wrong number', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.goto('/einkauf');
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

test('Check a product: the app-icon shortcut opens the sheet right away', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.goto('/einkauf?scan=1');
  await expect(page.locator('#scan')).toBeVisible();
  await expect(page.getByLabel('Oder Nummer eintippen')).toBeVisible();
});

test('Check a product: an unknown barcode is looked up in the background', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone tool');

  await page.goto('/einkauf?scan=1');
  const sheet = page.locator('#scan');
  // An in-store barcode no product carries: Open Food Facts answers "not found", or, without
  // a network in the test run, the lookup fails. Either way the sheet ends calm, never blank.
  await sheet.getByLabel('Oder Nummer eintippen').fill('2000000000046');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());
  await expect(page).toHaveURL(/scan=2000000000046/);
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
  await page.goto('/einkauf');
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
