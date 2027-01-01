import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, deleteDiaryEntry } from './fixtures';

// A dish guessed from a photo with the scan (docs/features/plate-photo.md): the job runs for real
// with the fixed model answer of scripts/e2e.sh (a carbonara whose cream no photo shows), the
// review page asks about it, narrows the span with each answer and logs the meal as an estimate.

const png = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGM4UaEBRAwQCgAp7gWhjAnOiAAAAABJRU5ErkJggg==',
  'base64');

/** The scan takes the photo for a recipe here (its fixed answer), so it is sorted again as a dish. */
async function scanDish(page: Page): Promise<void> {
  await page.goto('/scan');
  await page.locator('[data-scan-files] input[type=file]').setInputFiles({ name: 'teller.png', mimeType: 'image/png', buffer: png });
  await page.getByRole('link', { name: /Etwas anderes\?/ }).click({ timeout: 60_000 });
  await page.getByRole('button', { name: 'Gericht', exact: true }).click();
}

test('Scan: a photographed dish is estimated, corrected and logged', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);

  await scanDish(page);

  await expect(page.getByLabel('Gericht', { exact: true })).toHaveValue('Spaghetti Carbonara', { timeout: 60_000 });
  await expect(page.getByText('Nachfragen').or(page.getByText('Eher nicht')).first()).toBeVisible();
  await expect(page.getByText('Passt', { exact: true })).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  // An answer narrows the span: without the cream the upper end drops.
  const energy = page.locator('.plate__energy');
  const before = await energy.textContent();
  const cream = page.getByRole('group', { name: /^Ist .*Rahm.* drin\?$/ });
  await cream.getByText('Nein', { exact: true }).click();
  await expect(energy).not.toHaveText(before!);
  await expect(cream.getByRole('radio', { name: 'Nein' })).toBeChecked();

  // A food nobody saw is rated by the job and stays on the page.
  await page.getByLabel('Fehlt etwas?').fill('Erbsen');
  await page.getByRole('button', { name: 'Ergänzen' }).click();
  await expect(page.getByRole('checkbox', { name: 'Erbsen' })).toBeChecked({ timeout: 60_000 });
  await expect(cream.getByRole('radio', { name: 'Nein' })).toBeChecked();

  // Added after all, under another name: the same food is back, once.
  await page.getByLabel('Fehlt etwas?').fill('Sahne');
  await page.getByRole('button', { name: 'Ergänzen' }).click();
  await expect(page.getByRole('checkbox', { name: 'Rahm' })).toBeChecked({ timeout: 60_000 });
  await expect(cream).toHaveCount(0);

  // A food that was not on the plate is unticked: its fewest grams leave the lower end.
  const withPasta = await energy.textContent();
  await page.locator('.chip-choices').getByText('Spaghetti', { exact: true }).click();
  await expect(page.getByRole('checkbox', { name: 'Spaghetti' })).not.toBeChecked();
  await expect(energy).toHaveCount(0);
  await expect(page.getByTestId('plate-values')).toContainText('fehlen uns zu viele Werte');
  await page.locator('.chip-choices').getByText('Spaghetti', { exact: true }).click();
  await expect(energy).toHaveText(withPasta!);

  // A large serving moves the span up.
  const upper = async () => Number((await energy.textContent())!.match(/(\d+)\D*$/)![1]);
  const normal = await upper();
  await page.getByRole('group', { name: 'Portion' }).getByText(/^Gro(ß|ss)$/).click();
  await expect(page.getByRole('radio', { name: /^Gro(ß|ss)$/ })).toBeChecked();
  await expect.poll(upper).toBeGreaterThan(normal);

  await page.getByRole('button', { name: 'Eintragen', exact: true }).click();
  const item = page.locator('.diary-item', { hasText: 'Spaghetti Carbonara' }).first();
  await expect(item).toBeVisible();
  await expect(item.getByText(/ca\. \d+–\d+ kcal/)).toBeVisible();

  await deleteDiaryEntry(item);
  await expect(page.locator('.diary-item', { hasText: 'Spaghetti Carbonara' })).toHaveCount(0);
});

test('Diary: without an own recipe the sheet leads to the estimate', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  // From the scan no recipes go along, so this photo matches none.
  await scanDish(page);
  await expect(page.getByLabel('Gericht', { exact: true })).toBeVisible({ timeout: 60_000 });
  const id = new URL(page.url()).pathname.split('/').pop();

  await page.goto(`/diary?plate=${id}`);
  const sheet = page.locator('#diary-meal');
  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('group', { name: 'Ist es eines davon?' })).toHaveCount(0);
  await sheet.getByRole('link', { name: 'Spaghetti Carbonara prüfen' }).click();
  await expect(page).toHaveURL(new RegExp(`/diary/plate/${id}`));
  await expect(page.getByLabel('Gericht', { exact: true })).toHaveValue('Spaghetti Carbonara');
});
