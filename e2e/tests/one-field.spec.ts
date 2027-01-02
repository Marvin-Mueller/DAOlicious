import { test, expect } from './fixtures';

// The one field (docs/features/one-field.md): a wish in own words, the same on "Today" and in the recipe list.
test('A wish on Today finds dishes in place of the day', async ({ page }) => {
  await page.goto('/');
  const ask = page.locator('[data-tour="today-ask"] input');
  await ask.click();
  await page.locator('[data-recent] button').nth(1).click(); // "Ohne Ofen"
  await expect(page).toHaveURL(/\/\?q=/);
  const found = page.locator('[data-results]');
  await expect(found.getByText('Pasta mit Zucchini')).toBeVisible();
  await expect(found.getByText('Kartoffelgratin mit Sahne')).toHaveCount(0);

  await ask.fill('einfach, ohne Ofen, mit Zucchini');
  await expect(page.locator('.chip--unread')).toHaveText('einfach');
  await expect(found.locator('li')).toHaveCount(1);
  await expect(ask).toBeFocused();

  // × takes the words out of the field; the emptied field brings the day back.
  await page.locator('.chip--unread').click();
  await expect(ask).toHaveValue('ohne Ofen, mit Zucchini');
  await ask.fill('');
  await expect(page).toHaveURL(/\/$/);
  await expect(page.locator('[data-moves="today"]')).toBeVisible();
});

test('The recipe list follows a wish and keeps its words in the address', async ({ page }) => {
  await page.goto('/recipes?q=' + encodeURIComponent('bis 60 Minuten, ohne Ofen'));
  await expect(page.locator('.active-filters li')).toHaveCount(2);
  await expect(page.locator('[data-results]')).not.toContainText('Kartoffelgratin');
  await page.locator('.active-filters a').nth(1).click();
  await expect(page).toHaveURL(/q=bis(%20|\+)60(%20|\+)Minuten$/);
  await expect(page.locator('.active-filters li')).toHaveCount(1);
});

test('Without milk shows only what is rated fine as written', async ({ page }) => {
  await page.goto('/recipes?q=' + encodeURIComponent('ohne Milch'));
  await expect(page.locator('[data-results]')).toContainText('Hähnchen mit Basmatireis');
  await expect(page.locator('[data-results]')).not.toContainText('Crème fraîche');
});
