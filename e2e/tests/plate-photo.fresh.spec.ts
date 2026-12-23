import { test, expect, expectNoHorizontalScroll, deleteDiaryEntry } from './fixtures';

// Log by plate photo (docs/features/plate-photo.md): "Foto vom Teller" in the diary's meal sheet uploads
// a photo, the matching job runs for real with the fixed model answer of scripts/e2e.sh (two
// demo recipes), the sheet stays open while it runs and then offers them as chips. "Keins
// davon" puts the cursor into the text field; a chip logs the recipe meal. Runs in the second
// household (project "handy-fresh"), which has the Claude fixture; it deletes its meal again.

// A 2 x 2 px PNG: enough for the browser to shrink and the ingest to read.
const png = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGM4UaEBRAwQCgAp7gWhjAnOiAAAAABJRU5ErkJggg==',
  'base64');

test('Diary: a plate photo offers own recipes and one tap logs it', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/diary');
  await page.getByRole('button', { name: 'Mahlzeit', exact: true }).click();
  const sheet = page.locator('#diary-meal');
  await expect(sheet).toBeVisible();
  await expect(sheet.getByText('Nur den Teller fotografieren.', { exact: false })).toBeVisible();
  await expectNoHorizontalScroll(page);

  // Choosing the photo sends it right away; the sheet stays open and offers the matches.
  await sheet.locator('input[type=file][name=file]').setInputFiles({ name: 'teller.png', mimeType: 'image/png', buffer: png });
  const found = sheet.getByRole('group', { name: 'Ist es eines davon?' });
  await expect(found).toBeVisible({ timeout: 60_000 });
  await expect(sheet).toBeVisible();
  await expect(found.getByRole('button', { name: 'Kartoffelstock mit Sahne' })).toBeVisible();
  await expect(found.getByRole('button', { name: 'Kartoffelgratin mit Sahne' })).toBeVisible();
  await expect(sheet.getByText('Foto vom Teller')).toHaveCount(0);
  await expect(found.getByRole('link', { name: 'Geschätzt: Spaghetti Carbonara' })).toBeVisible();
  await expectNoHorizontalScroll(page);

  // The guess next to the own recipes leads to its review page; back again the sheet is as before.
  await found.getByRole('link', { name: 'Geschätzt: Spaghetti Carbonara' }).click();
  await expect(page.getByLabel('Gericht', { exact: true })).toHaveValue('Spaghetti Carbonara');
  await page.goBack();
  await expect(found).toBeVisible();

  // "Keins davon" puts the cursor into the text field, without leaving the sheet.
  await found.getByText('Keins davon').click();
  await expect(sheet.getByLabel('Was hast du gegessen?')).toBeFocused();

  // A chip logs the recipe meal and closes the sheet.
  await found.getByRole('button', { name: 'Kartoffelstock mit Sahne' }).click();
  const item = page.locator('.diary-item', { hasText: 'Kartoffelstock mit Sahne' }).first();
  await expect(item).toBeVisible();
  await expect(sheet).toBeHidden();

  // Opening the sheet again shows the photo button, not the old matches.
  await page.getByRole('button', { name: 'Mahlzeit', exact: true }).click();
  await expect(sheet.getByRole('group', { name: 'Ist es eines davon?' })).toHaveCount(0);
  await page.keyboard.press('Escape');

  await deleteDiaryEntry(item);
  await expect(page.locator('.diary-item', { hasText: 'Kartoffelstock mit Sahne' })).toHaveCount(0);
  expect(errors).toEqual([]);
});
