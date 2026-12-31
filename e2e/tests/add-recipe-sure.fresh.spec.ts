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

test('Add recipe: with only a missed food in question, the page asks about it', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  // The fixed model answer has no butter, the text does.
  await withClipboard(page, 'Hirse-Pfanne mit Pastinake\n\n150 g Hirse\n2 Pastinaken\n1 EL Rapsöl\n2 EL Butter\n1 Prise Salz\n\n'
    + 'Hirse in Wasser garen.\nPastinaken würfeln und im Öl anbraten.\nAlles mischen und salzen.');
  await page.goto('/import');
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await afterPost(page, () => page.locator('[data-scan-preview]').getByRole('button', { name: 'Hinzufügen' }).click());
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 90_000 });
  const question = page.locator('.draft-missed > legend');
  await expect(question).toHaveText('Gehört davon etwas dazu?');
  // Clipped to a pixel it would still count as visible.
  expect((await question.boundingBox())!.height).toBeGreaterThan(10);
  await expect(page.getByText('Stimmt das?')).toHaveCount(0);
  await expect(page.getByRole('checkbox', { name: '2 EL Butter' })).toHaveCount(1);
  await expect(page.locator('[data-rows="Ingredient"]')).toBeHidden();
  if (process.env.SHOT) await page.screenshot({ path: `${process.env.SHOT}-missed.png` });
  // No draft stays behind for the other specs.
  await afterPost(page, () => page.getByRole('button', { name: 'Verwerfen' }).click());
  await expect(page).toHaveURL(/\/import$/);
});
