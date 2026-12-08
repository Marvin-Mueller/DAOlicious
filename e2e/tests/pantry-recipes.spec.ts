import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Cook with what I have" (wish 20d, docs/features/pantry.md): something at home opens the recipe list with
// the pantry filter, each row says what is still missing, the chip removes the filter.
// Shared pantry, so phone run only.

test('Cook with what I have: from Zu Hause to the filtered list and back', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared pantry state, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf/zuhause');
  await page.locator('#pantry-add-name').fill('Hähnchenschenkel');
  await afterPost(page, () => page.getByRole('button', { name: 'Zu Hause eintragen' }).click());

  const entry = page.getByRole('link', { name: /Kochen mit dem, was da ist/ });
  await expect(entry).toBeVisible();
  await expectNoHorizontalScroll(page);
  await entry.click();

  await expect(page).toHaveURL(/\/\?zuhause=1$/);
  const row = page.locator('.recipe-list .row', { hasText: 'Pochiertes Hähnchen' });
  await expect(row.locator('.row__pantry')).toBeVisible();
  // Salt and oil are staples: never listed as missing.
  await expect(row.locator('.row__pantry')).not.toContainText(/salz/i);
  await expect(row.locator('.row__pantry')).not.toContainText(/öl/i);
  const chip = page.getByRole('link', { name: 'Mit dem, was da ist entfernen' });
  await expect(chip).toBeVisible();
  await expectNoHorizontalScroll(page);

  await chip.click();
  await expect(page).toHaveURL(/\/$/);
  await expect(page.locator('.row__pantry')).toHaveCount(0);

  // Clean up so the shared pantry stays as it was.
  await page.goto('/einkauf/zuhause');
  await page.getByRole('button', { name: 'Hähnchenschenkel: Menge, geöffnet, aufgebraucht' }).click();
  await afterPost(page, () => page.locator('.pantry-sheet:popover-open').getByRole('button', { name: 'Aufgebraucht' }).click());
  expect(errors).toEqual([]);
});
