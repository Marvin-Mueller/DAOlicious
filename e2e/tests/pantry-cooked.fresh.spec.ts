import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Wish 20b part 2 (docs/features/pantry.md point 4): after cooking, "Was ist aufgebraucht?" on the last
// screen lists what the recipe used from home; a tick on "Leer" and "Speichern" takes it out.
// Fresh household (*.fresh.spec.ts): the shared demo household's pantry changes in other specs.
test('After cooking: what is used up leaves "At home"', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf/zuhause');
  await page.locator('#pantry-add-name').fill('Kartoffeln');
  await afterPost(page, () => page.getByRole('button', { name: 'Zu Hause eintragen' }).click());
  await expect(page.getByRole('button', { name: /^Kartoffeln: / })).toBeVisible();

  await page.goto('/recipe/yellow-kartoffelgratin/kochen');
  // Page through to the last screen like a person.
  const next = page.locator('.cook-step.is-current').getByRole('link', { name: 'Weiter' });
  while (await next.isVisible()) await next.click();

  const open = page.locator('.cook-step.is-current').getByRole('button', { name: 'Was ist aufgebraucht?' });
  await expect(open).toBeVisible();
  await open.click();
  const sheet = page.locator('#cook-used-up-sheet');
  await expect(sheet).toBeVisible();
  const row = sheet.locator('.cook-used-up__row', { hasText: 'Kartoffeln' });
  await expect(row).toContainText('Menge unklar');
  await expectNoHorizontalScroll(page);
  await row.locator('label.cook-used-up__empty').click();
  await expect(row.getByRole('checkbox')).toBeChecked();
  await afterPost(page, () => sheet.getByRole('button', { name: 'Speichern' }).click());
  await expect(page).toHaveURL(/aufgebraucht=1/);

  // Back on the last screen, not on the first one.
  const status = page.locator('.cook-step.is-current').getByRole('status').filter({ hasText: 'Zu Hause angepasst: 1 Sache' });
  await expect(status).toBeVisible();
  await expect(page.getByRole('button', { name: 'Was ist aufgebraucht?' })).toHaveCount(0);

  await page.goto('/einkauf/zuhause');
  await expect(page.getByRole('button', { name: /^Kartoffeln: / })).toHaveCount(0);
  expect(errors).toEqual([]);
});
