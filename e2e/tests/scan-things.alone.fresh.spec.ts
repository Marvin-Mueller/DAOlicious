import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { withCamera } from './camera';

// Several things in one upload or one picture (ADR 0095). The model's fixed answer
// (e2e/fixtures/generated-draft.json) calls a second photo a shopping list, the first a recipe.

const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64');

test('Scan: a recipe and a shopping list in one upload get a row each, and none opens by itself', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  await page.goto('/scan');
  await page.locator('[data-scan-files] input[type=file]').setInputFiles(
    ['rezept.png', 'zettel.png'].map(name => ({ name, mimeType: 'image/png', buffer: png })));
  const rows = page.locator('.scan-things > li');
  await expect(rows).toHaveCount(2, { timeout: 60_000 });
  const recipe = rows.nth(0).getByRole('link', { name: 'Hirse-Pfanne mit Pastinake' });
  const undo = rows.nth(1).getByRole('button', { name: 'Rückgängig' });
  await expect(recipe).toBeVisible({ timeout: 60_000 });
  await expect(undo).toBeVisible({ timeout: 60_000 });
  await expect(page).toHaveURL(/\/scan\/[0-9a-f]{32}/);
  // The rows say it: no message on top.
  await expect(page.locator('[data-import-ended]')).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  // What was added at once is taken back right here.
  await undo.click();
  await expect(undo).toHaveCount(0);
  await expect(rows.nth(1).getByRole('link')).toBeFocused();
  await expect(rows).toHaveCount(2);

  // One thing, and back to all of them.
  await recipe.click();
  await expect(page).toHaveURL(/\/import\/draft\//);
  await page.getByRole('link', { name: 'Alles Erkannte' }).click();
  await expect(rows).toHaveCount(2);

  // The household is shared by the specs: leave no open draft behind.
  await recipe.click();
  await page.locator('button[name="Form.Action"][value="discard"]').click();
  await expect(page).not.toHaveURL(/\/import\/draft\//);
});

test('Open camera: two things in one picture make two rows, and the camera stays', async ({ page }) => {
  await withCamera(page);
  const [first, second] = ['c'.repeat(32), 'd'.repeat(32)];
  await page.route('**/scan', route => (route.request().method() === 'POST'
    ? route.fulfill({ status: 302, headers: { location: `/scan/${first}` } })
    : route.fallback()));
  await page.route(`**/scan/${first}`, route => route.fulfill({ body: '' }));
  await page.route('**/scan/*/state*', route => {
    const isFirst = route.request().url().includes(first);
    return route.fulfill({ json: {
      phase: isFirst ? 'ready' : 'ask', title: isFirst ? 'Suppe' : 'Apfel?', href: `/scan/${isFirst ? first : second}`, things: isFirst ? [second] : [],
    } });
  });
  await page.goto('/scan');
  await page.getByRole('button', { name: 'Foto machen' }).click();
  const rows = page.locator('[data-keep-rows]').getByRole('button');
  await expect(rows).toHaveText(['Apfel?', 'Suppe'], { timeout: 15_000 });
  await expect(rows.first()).toBeEnabled();
  // Long enough for a photo that stands alone to open its page.
  await page.waitForTimeout(1500);
  await expect(page).toHaveURL(/\/scan$/);
  await expectNoHorizontalScroll(page);
});
