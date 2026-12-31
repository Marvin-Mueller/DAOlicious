import { expect, test } from './fixtures';
import { formPost } from './diary-person';

// Runs alone: another spec that touches the shared list changes the recipe's lines, and then the
// history rightly offers no undo for them.
test('History: a recipe on the list is undone and put back from its row', async ({ page }) => {
  await page.goto('/shopping');
  await formPost(page)('/shopping/recipes', { recipeId: 'yellow-pasta-cremefraiche' });

  // The way in while scanning, and back again.
  await page.goto('/scan');
  await page.getByRole('link', { name: /^Verlauf, zuletzt: / }).click();
  await expect(page).toHaveURL(/\/history\?from=scan$/);
  await expect(page.locator('.back-link')).toHaveAttribute('href', '/scan');

  await page.goto('/history');
  const id = await page.locator('[data-history="RecipeOnList"]').first().getAttribute('id');
  const row = page.locator(`[id="${id}"]`);
  await row.getByRole('button', { name: 'Rückgängig' }).click();

  await expect(row).toHaveClass(/history__row--undone/);
  // The undo is seen: a line is drawn through the name.
  await expect(row.locator('.history__title')).toHaveCSS('background-size', '100% 1px');
  await row.getByRole('button', { name: 'Wiederherstellen' }).click();
  await expect(row).not.toHaveClass(/history__row--undone/);

  // Leaves the list as it was for the specs after it.
  await row.getByRole('button', { name: 'Rückgängig' }).click();
  await expect(row).toHaveClass(/history__row--undone/);
});
