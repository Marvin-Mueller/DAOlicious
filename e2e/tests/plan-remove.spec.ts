import { test, expect, afterPost, openMealMenu, removeMeal } from './fixtures';
import { swipeLeft } from './swipe-left';

// Removing a planned dish with undo instead of a question (redesign R7, js/remove-undo.js).
// Shared week plan: phone run only, in the serial project "handy-plan".
const recipe = '/recipe/yellow-kartoffelstock';

test('Week plan: a dish swiped left goes at once, undo brings it back, its sheet removes it too', async ({ page }) => {
  await page.goto(recipe);
  await page.locator('.section-dock [data-tour="plan"]').click();
  const daySelect = page.locator('form[action="/week/plan"] select[name=day]');
  const day = (await daySelect.locator('option').nth(11).getAttribute('value'))!;
  await daySelect.selectOption(day);
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());
  await page.goto(`/week?from=${day}`);
  const meal = page.locator('.plan-day', { has: page.locator(`a[href*="day=${day}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });
  await expect(meal).toBeVisible();

  await afterPost(page, async () => {
    await swipeLeft(page.locator('[data-swipe-remove]', { has: meal }));
    await expect(meal).toBeHidden();
  });
  await expect(meal).toHaveCount(0);
  await afterPost(page, () => page.locator('.notice--undo').getByRole('button', { name: 'Rückgängig' }).tap());
  await expect(meal).toBeVisible();
  await openMealMenu(meal); // its sheet came back with it
  await page.keyboard.press('Escape');

  await afterPost(page, () => removeMeal(meal));
  await expect(meal).toHaveCount(0);
  await expect(page.locator('.notice--undo')).toBeVisible();
});
