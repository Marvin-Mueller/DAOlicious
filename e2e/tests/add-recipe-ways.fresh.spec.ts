import type { Page } from '@playwright/test';
import { test, expect, afterPost } from './fixtures';

// The fresh household can read photos and texts (a fixed answer instead of Claude), so all four
// ways show; the shared demo household offers only link and own recipe.

// A 2 x 2 px PNG: enough for the ingest to read.
const png = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGM4UaEBRAwQCgAp7gWhjAnOiAAAAABJRU5ErkJggg==',
  'base64');

async function openSheet(page: Page) {
  await page.goto('/recipes');
  await page.locator('button[popovertarget="add-recipe"]').first().click();
  return page.locator('#add-recipe');
}

/** The reading goes on over the recipe list and ends in a filled-in draft, which is discarded again. */
async function expectDraftFrom(page: Page, source: string): Promise<void> {
  await expect(page).toHaveURL(/\/recipes$/);
  await expect(page.locator('#add-recipe')).toBeHidden();
  await expect(page.locator('[data-testid="import-activity"], [data-testid="open-drafts-link"]')).toBeVisible();
  const draft = page.locator('.open-draft', { hasText: source });
  await expect(async () => {
    await page.goto('/import');
    await expect(draft).toHaveCount(1, { timeout: 1_000 });
  }).toPass({ timeout: 60_000 });
  await draft.locator('.open-draft__link').click();
  await expect(page.locator('input[name="Form.Title"]')).toHaveValue('Hirse-Pfanne mit Pastinake');
  await page.locator('button[name="Form.Action"][value="discard"]').click();
  await expect(page).not.toHaveURL(/\/import\/draft\//);
}

test('Add recipe: four ways, text opens its own field', async ({ page }) => {
  const sheet = await openSheet(page);
  await expect(sheet.locator('.add-way')).toHaveText(['Link', 'Foto oder PDF', 'Text', 'Selbst schreiben']);
  await sheet.getByRole('radio', { name: 'Text' }).check();
  await expect(sheet.locator('#recipe-text')).toBeVisible();
  await expect(sheet.locator('#recipe-url')).toBeHidden();
  await expect(sheet.locator('#photo-hint')).toBeHidden();
});

test('Add recipe: a typed text is read into a draft', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  const sheet = await openSheet(page);
  await sheet.getByRole('radio', { name: 'Text' }).check();
  await sheet.locator('#recipe-text').fill('Hirse-Pfanne: 150 g Hirse, 2 Pastinaken. Garen, anbraten, mischen.');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Auslesen' }).click());
  await expectDraftFrom(page, 'Aus Text');
});

test('Add recipe: a chosen photo is read into a draft', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  const sheet = await openSheet(page);
  const files = sheet.locator('#foto input[type=file]');
  await expect(files).toHaveAccessibleDescription('Bis zu 6 Fotos auf einmal.');
  await afterPost(page, () => files.setInputFiles({ name: 'rezept.png', mimeType: 'image/png', buffer: png }));
  await expectDraftFrom(page, 'Aus einem Foto');
});

test('Import page: a shared post opens the way it needs', async ({ page }) => {
  await page.goto(`/import?url=${encodeURIComponent('https://www.instagram.com/reel/X/')}`);
  await expect(page.locator('.notice--error')).toContainText('Screenshots');
  await expect(page.locator('#foto .add-way--next')).toBeVisible();
  await expect(page.locator('#foto input[name="url"]')).toHaveValue('https://www.instagram.com/reel/X/');

  await page.goto(`/import?text=Hallo&url=${encodeURIComponent('https://www.tiktok.com/v/1')}#text`);
  await expect(page.locator('#recipe-text')).toHaveValue('Hallo');
  await expect(page.locator('#recipe-text')).toBeVisible();
  await expect(page.getByText('Diesen Post konnten wir nicht lesen')).toHaveCount(0);

  const caption = 'Hirse-Pfanne mit Pastinake: 150 g Hirse, 2 Pastinaken, etwas Öl. Garen, anbraten, mischen und warm essen.';
  await page.goto(`/share?url=${encodeURIComponent('https://www.instagram.com/reel/X/')}&text=${encodeURIComponent(caption)}`);
  await expect(page.locator('#recipe-text')).toBeVisible();
  await expect(page.locator('#recipe-text')).toHaveValue(caption);
  await expect(page.locator('.notice--error')).toHaveCount(0);
  await expect(page.locator('.add-way--next')).toHaveCount(0);
  await expect(page.getByText('Diesen Post konnten wir nicht lesen')).toHaveCount(0);
});

// Drafting itself runs in bring-back.fresh.spec.ts: the household has five drafts a day.
test('Add recipe: a dish you miss is named below the four ways', async ({ page }) => {
  const sheet = await openSheet(page);
  const dish = sheet.getByRole('textbox', { name: 'Ein Gericht, das dir fehlt' });
  await expect(dish).toBeHidden();
  await sheet.getByText('Ein Gericht, das dir fehlt').click();
  await dish.fill('Lasagne');
  await expect(sheet.getByRole('button', { name: 'Passende Version entwerfen' })).toBeVisible();
});
