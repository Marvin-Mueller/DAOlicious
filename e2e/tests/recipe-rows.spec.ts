import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Recipe form rows (prototype "bearbeiten"): one row per ingredient, "+" adds one, "×" removes
// one, and the names stay numbered without gaps. Read-only: nothing is saved.
test('Ingredient rows add and remove, and keep their numbering', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelstock/edit');
  const rows = page.locator('[data-rows="Ingredient"] [data-row-field]');
  const before = await rows.count();

  await page.locator('[data-rows="Ingredient"] [data-row-add]').click();
  await expect(rows).toHaveCount(before + 1);
  await expect(rows.last()).toBeFocused();
  await rows.last().fill('1 Prise Muskat');

  await page.locator('[data-rows="Ingredient"] [data-row-remove]').first().click();
  await expect(rows).toHaveCount(before);
  const names = await rows.evaluateAll(fields => fields.map(f => (f as HTMLInputElement).name));
  expect(names).toEqual(names.map((_, i) => `Form.IngredientRows[${i}]`));
  await expect(rows.last()).toHaveValue('1 Prise Muskat');
  // Enter goes on to a new ingredient; it does not send the form.
  await rows.last().press('Enter');
  await expect(rows).toHaveCount(before + 1);
  await expect(rows.last()).toBeFocused();
  await expect(page).toHaveURL(/\/edit$/);
  await expectNoHorizontalScroll(page);
});
