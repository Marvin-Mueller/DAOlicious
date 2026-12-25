import { test, expect, afterPost } from './fixtures';
import { withClipboard } from './clipboard';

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
