import { expect, test } from './fixtures';
import { formPost } from './diary-person';

test('History: a recipe on the list is undone and put back from its row', async ({ page }) => {
  await page.goto('/shopping');
  await formPost(page)('/shopping/recipes', { recipeId: 'yellow-pasta-cremefraiche' });

  await page.goto('/history');
  const id = await page.locator('[data-history="RecipeOnList"]').first().getAttribute('id');
  const row = page.locator(`[id="${id}"]`);
  await row.getByRole('button', { name: 'Rückgängig' }).click();

  await expect(row).toHaveClass(/history__row--undone/);
  await row.getByRole('button', { name: 'Wiederherstellen' }).click();
  await expect(row).not.toHaveClass(/history__row--undone/);
});
