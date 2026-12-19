import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Check ingredient": typing an ingredient into the recipe search shows what it means for
// each person of "Today for", patched in place like the list (no reload, focus kept).

test('Typing an ingredient shows its check per person, without reloading', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', (msg) => { if (msg.type() === 'error') errors.push(msg.text()); });
  await page.goto('/?showRed=true');
  await page.evaluate(() => ((window as unknown as { marker: number }).marker = 1));
  const search = page.locator('form[data-filter-form] input[name="q"]');
  await search.click();
  await search.pressSequentially('tomaten', { delay: 40 });
  await expect(page).toHaveURL(/q=tomaten/);

  const check = page.locator('section.ingredient-check');
  await expect(check).toBeVisible();
  await expect(check.locator('h2')).toContainText(/tomate/i);
  // One row per person with its traffic-light tone and a reason.
  await expect(check.locator('.why__item').first()).toHaveClass(/why__item--(ok|warn|stop)/);
  await expect(check.locator('.why__reason').first()).not.toBeEmpty();

  await expect(search).toBeFocused();
  expect(await page.evaluate(() => (window as unknown as { marker?: number }).marker)).toBe(1);
  await expectNoHorizontalScroll(page);

  // A recipe title is not an ingredient: the check goes away again.
  await search.fill('');
  await search.pressSequentially('shakshuka', { delay: 20 });
  await expect(page).toHaveURL(/q=shakshuka/);
  await expect(check).toHaveCount(0);
  expect(errors).toEqual([]);
});
