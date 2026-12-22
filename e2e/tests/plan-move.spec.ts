import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Move" on a planned dish: the sheet picks another day and meal, the dish lands there with
// a notice, and the old day is free again. Shared week plan: phone run only, in the serial project "handy-plan" (playwright.config.ts).

const recipe = '/recipe/yellow-kartoffelstock';

test('Week plan: a planned dish moves to another day and meal', async ({ page }) => {

  // Plan it the day after tomorrow, dinner.
  await page.goto(recipe);
  await page.locator('.section-dock [data-tour="plan"]').click();
  const daySelect = page.locator('form[action="/week/plan"] select[name=day]');
  const from = (await daySelect.locator('option').nth(2).getAttribute('value'))!;
  const to = (await daySelect.locator('option').nth(9).getAttribute('value'))!;
  await daySelect.selectOption(from);
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());

  const mealOn = (day: string) => page
    .locator('.plan-day', { has: page.locator(`a[href*="day=${day}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });

  await page.goto(`/week?from=${from}`);
  const meal = mealOn(from);
  await meal.locator('[data-plan-move]').click();
  const sheet = page.locator('.plan-move:popover-open');
  await expect(sheet).toBeVisible();
  await expectNoHorizontalScroll(page);
  await sheet.locator('select[name=day]').selectOption(to);
  await sheet.locator('select[name=meal]').selectOption('Lunch');
  await afterPost(page, () => sheet.locator('button[type=submit]').click());

  // The week of the new day shows, with the dish at lunch and a notice.
  await expect(page).toHaveURL(new RegExp(`moved=${to}`));
  await expect(page.locator('.notice')).toContainText('Verschoben auf');
  await expect(mealOn(to).locator('.plan-meal__slot')).toHaveText('Mittagessen');
  await expect(page.locator('.plan-move:popover-open')).toHaveCount(0);

  await page.goto(`/week?from=${from}`);
  await expect(mealOn(from)).toHaveCount(0);

  // Tidy up.
  await page.goto(`/week?from=${to}`);
  await afterPost(page, () => mealOn(to).locator('form[action="/week/remove"] button').click());
  await expect(mealOn(to)).toHaveCount(0);
});

test('Week plan: with a dish planned the tour ends at the bag', async ({ page }) => {
  await page.goto(recipe);
  await page.locator('.section-dock [data-tour="plan"]').click();
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());

  await page.goto('/week?tour=woche');
  const tip = page.locator('.tour-tip');
  const title = tip.locator('.tour-tip__title');
  await expect(title).toHaveText('Dein Wochenplan');
  await tip.locator('.btn--primary').click();
  await tip.locator('.btn--primary').click();
  await expect(title).toHaveText('Die Woche einkaufen');
  await expect(page.locator('.plan-shop__btn')).toBeInViewport();
  await tip.locator('.btn--primary').click();
  await expect(tip).toHaveCount(0);

  // Tidy up: remove the dish again.
  const meal = page.locator('.plan-meal').filter({ has: page.locator(`a[href="${recipe}"]`) }).first();
  await afterPost(page, () => meal.locator('form[action="/week/remove"] button').click());
});
