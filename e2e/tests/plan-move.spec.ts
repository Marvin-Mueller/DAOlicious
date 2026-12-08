import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Move" on a planned dish: the sheet picks another day and meal, the dish lands there with
// a notice, and the old day is free again. Shared week plan, phone run only.

const recipe = '/recipe/yellow-kartoffelstock';

test('Week plan: a planned dish moves to another day and meal', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared week plan, phone run only');

  // Plan it the day after tomorrow, dinner.
  await page.goto(recipe);
  await page.locator('.plan-cta > summary').click();
  const daySelect = page.locator('form[action="/woche/planen"] select[name=day]');
  const from = (await daySelect.locator('option').nth(2).getAttribute('value'))!;
  const to = (await daySelect.locator('option').nth(9).getAttribute('value'))!;
  await daySelect.selectOption(from);
  await afterPost(page, () => page.locator('form[action="/woche/planen"] button[type=submit]').click());

  const mealOn = (day: string) => page
    .locator('.plan-day', { has: page.locator(`a[href*="tag=${day}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });

  await page.goto(`/woche?ab=${from}`);
  const meal = mealOn(from);
  await meal.locator('[data-plan-move]').click();
  const sheet = page.locator('.plan-move:popover-open');
  await expect(sheet).toBeVisible();
  await expectNoHorizontalScroll(page);
  await sheet.locator('select[name=day]').selectOption(to);
  await sheet.locator('select[name=meal]').selectOption('Lunch');
  await afterPost(page, () => sheet.locator('button[type=submit]').click());

  // The week of the new day shows, with the dish at lunch and a notice.
  await expect(page).toHaveURL(new RegExp(`verschoben=${to}`));
  await expect(page.locator('.notice')).toContainText('Verschoben auf');
  await expect(mealOn(to).locator('.plan-meal__slot')).toHaveText('Mittagessen');
  await expect(page.locator('.plan-move:popover-open')).toHaveCount(0);

  await page.goto(`/woche?ab=${from}`);
  await expect(mealOn(from)).toHaveCount(0);

  // Tidy up.
  await page.goto(`/woche?ab=${to}`);
  await afterPost(page, () => mealOn(to).locator('form[action="/woche/entfernen"] button').click());
  await expect(mealOn(to)).toHaveCount(0);
});
