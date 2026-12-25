import type { Page } from '@playwright/test';
import { test, expect, afterPost } from './fixtures';
import { withClipboard, withLinkPreview } from './clipboard';
import { withCamera } from './camera';

// The fresh household can read photos and texts (a fixed answer instead of Claude), so the
// camera, photos and texts work; the shared demo household takes only links and own recipes.

// A 2 x 2 px PNG: enough for the ingest to read.
const png = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGM4UaEBRAwQCgAp7gWhjAnOiAAAAABJRU5ErkJggg==',
  'base64');

/** The recipe takes shape and opens by itself as a filled-in draft, which is discarded again. */
async function expectDraftFrom(page: Page, source: string): Promise<void> {
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  const draft = new URL(page.url()).pathname;
  await page.goto('/import');
  await expect(page.locator('.open-draft', { hasText: source }).locator(`a[href="${draft}"]`)).toBeVisible();
  await discard(page, draft);
}

async function discard(page: Page, draft: string): Promise<void> {
  await page.goto(draft);
  await expect(page.locator('input[name="Form.Title"]')).toHaveValue('Hirse-Pfanne mit Pastinake');
  await page.locator('button[name="Form.Action"][value="discard"]').click();
  await expect(page).not.toHaveURL(/\/import\/draft\//);
}

test('Add recipe: going on takes it along, and a message leads to it when it is there', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  // The page of the import does not hear that it is done, so there is time to leave it.
  await page.route('**/import/activity/*', route => route.abort());
  await page.goto('/import');
  await afterPost(page, () => page.locator('#foto input[type=file]').setInputFiles({ name: 'rezept.png', mimeType: 'image/png', buffer: png }));
  await expect(page.locator('[data-forming]')).toBeVisible();
  const status = new URL(page.url()).pathname;
  await page.locator('.tabbar a[href="/shopping"]').click();
  await expect(page).toHaveURL(/\/shopping$/);
  const ended = page.locator(`[data-import-ended]:has(a[href="${status}"])`);
  await expect(ended).toContainText('Hirse-Pfanne mit Pastinake', { timeout: 60_000 });
  await ended.getByRole('link', { name: 'Ansehen' }).click();
  await expect(page).toHaveURL(/\/import\/draft\//);
  await discard(page, new URL(page.url()).pathname);
});

test('Add recipe: the camera runs at once, its picture is read into a draft', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  await withCamera(page);
  await page.goto('/import');
  await expect(page.locator('[data-scan-view]')).toBeVisible();
  await expect(page.locator('#recipe-words')).toBeHidden();
  await afterPost(page, () => page.getByRole('button', { name: 'Foto machen' }).click());
  await expectDraftFrom(page, 'Aus einem Foto');
});

test('Add recipe: a copied text is shown, then read into a draft', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  await withCamera(page);
  await withClipboard(page, 'Hirse-Pfanne\n150 g Hirse\n2 Pastinaken\nGaren, anbraten, mischen.');
  await page.goto('/import');
  await expect(page.locator('[data-scan-view]')).toBeVisible();
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  const preview = page.locator('[data-scan-preview]');
  await expect(preview.getByRole('heading', { name: 'Hirse-Pfanne' })).toBeVisible();
  await expect(preview).toContainText('150 g Hirse');
  await expect(page.locator('[data-scan-view]')).toBeHidden();
  // The camera rests meanwhile.
  await expect.poll(() => page.evaluate(() => (window as unknown as { cameras: MediaStream[] }).cameras.at(-1)?.active)).toBe(false);
  await page.getByRole('button', { name: 'Etwas anderes' }).click();
  await expect(page.locator('[data-scan-view]')).toBeVisible();
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await afterPost(page, () => preview.getByRole('button', { name: 'Hinzufügen' }).click());
  await expectDraftFrom(page, 'Aus Text');
});

test('Add recipe: a text read with certainty is stored at once and can be taken back', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  await withClipboard(page, 'Hirse-Pfanne mit Pastinake\n\n150 g Hirse\n2 Pastinaken\n1 EL Rapsöl\n1 Prise Salz\n\n'
    + 'Hirse in Wasser garen.\nPastinaken würfeln und im Öl anbraten.\nAlles mischen und salzen.');
  await page.goto('/import');
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await afterPost(page, () => page.locator('[data-scan-preview]').getByRole('button', { name: 'Hinzufügen' }).click());
  await expect(page).toHaveURL(/\/recipe\/eigen-[^?]+\?added=1$/, { timeout: 90_000 });
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Hirse-Pfanne mit Pastinake');
  const recipe = new URL(page.url()).pathname;
  await afterPost(page, () => page.locator('.notice--undo').getByRole('button', { name: 'Rückgängig' }).click());
  await expect(page).not.toHaveURL(/\/recipe\//);
  await page.goto(recipe);
  await expect(page.locator('.notice--warn')).toContainText('gelöscht');
});

test('Add recipe: only the unclear lines are shown, the rest one tap away', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  await withClipboard(page, 'Hirse-Pfanne mit Pastinake\n\n150 g Hirse\n2 Pastinaken\n1 EL Olivenöl\n1 Prise Salz\n\n'
    + 'Hirse in Wasser garen.\nPastinaken würfeln und im Öl anbraten.\nAlles mischen und salzen.');
  await page.goto('/import');
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await afterPost(page, () => page.locator('[data-scan-preview]').getByRole('button', { name: 'Hinzufügen' }).click());
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  const lines = page.locator('[data-rows="Ingredient"] [data-row-field]:visible');
  await expect(lines).toHaveCount(1);
  await expect(lines).toHaveValue('1 EL Rapsöl');
  await expect(page.locator('.draft-missed')).toContainText('1 EL Olivenöl');
  await expect(page.locator('input[name="Form.Title"]')).toBeHidden();
  await page.getByText('Alles zeigen').click();
  await expect(lines).toHaveCount(4);
  await expect(page.locator('input[name="Form.Title"]')).toBeVisible();
  await discard(page, new URL(page.url()).pathname);
});

test('Add recipe: a whole recipe can be added although the page it names cannot be read', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  const words = 'Hirse-Pfanne\n150 g Hirse, gewaschen\n2 Pastinaken, geschält\nGaren, anbraten, mischen.';
  await withClipboard(page, `${words}\nhttps://example.org/hirse`);
  await withLinkPreview(page, { refusal: 'Auf dieser Seite haben wir kein Rezept gefunden.' });
  await page.goto('/import');
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  const preview = page.locator('[data-scan-preview]');
  await expect(preview).toContainText('kein Rezept gefunden');
  await expect(preview.getByRole('heading', { name: 'Hirse-Pfanne' })).toBeVisible();
  await afterPost(page, () => preview.getByRole('button', { name: 'Hinzufügen' }).click());
  await expectDraftFrom(page, 'Aus Text');
});

test('Add recipe: a chosen photo is read into a draft', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  await page.goto('/import');
  await afterPost(page, () => page.locator('#foto input[type=file]').setInputFiles({ name: 'rezept.png', mimeType: 'image/png', buffer: png }));
  await expectDraftFrom(page, 'Aus einem Foto');
});

test('Add recipe: a pasted picture is shown before it is read', async ({ page }) => {
  await page.goto('/import');
  await page.evaluate(async data => {
    const files = new DataTransfer();
    files.items.add(new File([Uint8Array.from(atob(data), c => c.charCodeAt(0))], 'rezept.png', { type: 'image/png' }));
    document.body.dispatchEvent(new ClipboardEvent('paste', { clipboardData: files, bubbles: true, cancelable: true }));
  }, png.toString('base64'));
  const preview = page.locator('[data-scan-preview]');
  await expect(preview.locator('img')).toBeVisible();
  await expect(preview.getByRole('button', { name: 'Hinzufügen' })).toBeVisible();
});

test('Add recipe: a single word is no recipe, and the field says so', async ({ page }) => {
  await withClipboard(page, 'Petersilie');
  await page.goto('/import');
  await afterPost(page, () => page.getByRole('button', { name: 'Einfügen', exact: true }).click());
  await expect(page.locator('#recipe-words')).toHaveAccessibleDescription(/noch kein Rezept/);
  await expect(page.locator('#recipe-words')).toHaveValue('Petersilie');
});

test('Import page: a shared post opens the way it needs', async ({ page }) => {
  await page.goto(`/import?url=${encodeURIComponent('https://www.instagram.com/reel/X/')}`);
  await expect(page.locator('.notice--error')).toContainText('Screenshots');
  await expect(page.locator('#foto .btn--primary')).toBeVisible();
  await expect(page.locator('#foto input[name="url"]')).toHaveValue('https://www.instagram.com/reel/X/');

  await page.goto(`/import?url=${encodeURIComponent('https://www.tiktok.com/v/1')}#text`);
  await expect(page.locator('#recipe-words')).toBeVisible();
  await expect(page.getByText('Diesen Post konnten wir nicht lesen')).toBeVisible();

  const caption = 'Hirse-Pfanne mit Pastinake: 150 g Hirse, 2 Pastinaken, etwas Öl. Garen, anbraten, mischen und warm essen.';
  await page.goto(`/share?url=${encodeURIComponent('https://www.instagram.com/reel/X/')}&text=${encodeURIComponent(caption)}`);
  await expect(page.locator('[data-scan-preview]')).toContainText('150 g Hirse');
  await expect(page.locator('.notice--error')).toHaveCount(0);
  await page.getByRole('button', { name: 'Etwas anderes' }).click();
  await expect(page.locator('#recipe-words')).toHaveValue(caption);
});

// Drafting itself runs in bring-back.fresh.spec.ts: the household has five drafts a day.
test('Add recipe: a dish you miss is named below the ways in', async ({ page }) => {
  await page.goto('/import');
  const dish = page.getByRole('textbox', { name: 'Ein Gericht, das dir fehlt' });
  await expect(dish).toBeHidden();
  await page.getByText('Ein Gericht, das dir fehlt').click();
  await dish.fill('Lasagne');
  await expect(page.getByRole('button', { name: 'Passende Version entwerfen' })).toBeVisible();
});
