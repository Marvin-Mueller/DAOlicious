import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Photograph the label" (scanner-label-photo): for a barcode
// Open Food Facts cannot answer (scripts/e2e.sh points the lookup at a closed port), the sheet
// offers a label photo. The reading job runs for real with the fixed model answer of
// scripts/e2e.sh (e2e/fixtures/generated-draft.json), the sheet shows the read text to check,
// and "Speichern und prüfen" rates it into the product of that barcode. Runs in the second
// household (project "handy-fresh"), which has the Claude fixture.

// A 2 x 2 px PNG: enough for the browser to shrink and the ingest to read.
const png = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGM4UaEBRAwQCgAp7gWhjAnOiAAAAABJRU5ErkJggg==',
  'base64');

/** A valid EAN-13 in the in-store range 2…, unique per run, so a retry finds no stored row. */
function freshBarcode(): string {
  const body = `29${Date.now().toString().slice(-10)}`;
  const sum = [...body].reduce((s, d, i) => s + Number(d) * (i % 2 === 0 ? 1 : 3), 0);
  return body + ((10 - (sum % 10)) % 10);
}

test('Scanner: an unknown product is read from a label photo, checked and rated', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  const code = freshBarcode();

  await page.goto('/shopping');
  await page.getByRole('button', { name: 'Produkt prüfen' }).click();
  const sheet = page.locator('#scan');
  await sheet.getByLabel('Oder Nummer eintippen').fill(code);
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());

  // The lookup cannot reach Open Food Facts; the package itself still answers.
  await expect(sheet.getByText('Nachschlagen hat nicht geklappt')).toBeVisible({ timeout: 45_000 });
  const photo = sheet.locator('form[action="/shopping/label"] input[type=file]');
  await expect(sheet.getByText('Etikett fotografieren')).toBeVisible();
  await expectNoHorizontalScroll(page);

  // Choosing the photo sends it; the sheet stays open and shows what was read, unrated.
  await photo.setInputFiles({ name: 'etikett.png', mimeType: 'image/png', buffer: png });
  const list = sheet.getByLabel('Zutaten', { exact: true });
  await expect(list).toHaveValue('Wasser, Linsen 30 %, Karotten, Salz', { timeout: 60_000 });
  await expect(sheet).toBeVisible();
  await expect(sheet.getByLabel('Produktname')).toHaveValue('Linsensuppe Etikett');
  // The serving decides which small amounts count (13d), so it is a field to check too.
  const serving = sheet.getByLabel('Portion', { exact: true });
  await expect(serving).toHaveValue('1 Portion = 200 g');
  const celery = sheet.getByRole('checkbox', { name: 'Sellerie' });
  await expect(celery).toBeChecked();
  // Wheat is named by its own word on labels, so it is a trace to tick next to gluten.
  const wheat = page.locator('input[name="traces"][value="Wheat"]');
  await sheet.locator('label', { has: wheat }).click();
  await expect(wheat).toBeChecked();
  await expect(sheet.locator('.verdict-panel')).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  // The person corrects the text, then saves: the answer is rated from the checked list.
  await list.fill('Wasser, Linsen 30 %, Karotten, Meersalz');
  await serving.fill('250 g');
  await expect(serving).toHaveValue('250 g');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Speichern und prüfen' }).click());
  await expect(sheet.getByRole('heading', { name: 'Linsensuppe Etikett' })).toBeVisible({ timeout: 60_000 });
  await expect(sheet.getByText(/Daten: euer Etikettfoto, gespeichert am/)).toBeVisible();
  await expect(sheet.getByText('Etikett fotografieren')).toHaveCount(0);
  await expect(page).not.toHaveURL(/label=/);

  // Scanning it again answers at once from the stored product.
  await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
  await sheet.getByLabel('Oder Nummer eintippen').fill(code);
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());
  await expect(sheet.getByRole('heading', { name: 'Linsensuppe Etikett' })).toBeVisible();

  expect(errors).toEqual([]);
});
