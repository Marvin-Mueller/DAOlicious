import { test, expect, expectNoHorizontalScroll, openSavedRecipe } from './fixtures';

// Own recipe: times and servings typed on the check page reach the recipe page,
// so the amounts follow "Today for" and the cooking mode knows the times.
test('Own recipe: times and servings typed on the check page show on the recipe', { tag: '@ingest' }, async ({ page }, testInfo) => {
  await page.goto('/import');
  await page.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type="submit"]').click();
  await expect(page).toHaveURL(/\/import\/draft\//);

  const title = `Hafersuppe ${testInfo.project.name}`;
  await page.locator('input[name="Form.Title"]').fill(title);
  await page.locator('textarea[name="Form.Ingredients"]').fill('50 g Haferflocken\n1 l Wasser');
  await page.locator('input[name="Form.Prep"]').fill('10');
  await page.locator('input[name="Form.Cook"]').fill('20');
  await page.locator('input[name="Form.Servings"]').fill('3');
  await expectNoHorizontalScroll(page);

  // A wrong number keeps everything typed and says why.
  await page.locator('input[name="Form.Total"]').fill('9999');
  await page.locator('button[name="Form.Action"][value="save"]').click();
  await expect(page.locator('.notice--error')).toBeVisible();
  await expect(page.locator('input[name="Form.Servings"]')).toHaveValue('3');
  await expect(page.locator('input[name="Form.Title"]')).toHaveValue(title);

  await page.locator('input[name="Form.Total"]').fill('');
  await page.locator('button[name="Form.Action"][value="save"]').click();
  await openSavedRecipe(page, title, 20_000);
  await expect(page.locator('h1')).toHaveText(title);
  await expect(page.locator('.times')).toContainText('10');
  await expect(page.locator('.times')).toContainText('20');
  await expect(page.locator('#portions-input')).toHaveValue('3');
});
