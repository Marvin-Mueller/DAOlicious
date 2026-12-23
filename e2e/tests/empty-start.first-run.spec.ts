import { test, expect, expectNoHorizontalScroll } from './fixtures';

// First run of a household (idea from #215): the week plan and the shopping list before anyone
// has planned a dish or put a line on the list. Runs in the project handy-first-run against the
// fresh household BEFORE the fresh specs (a project dependency in playwright.config.ts), so it
// sees the household untouched. Read-only: the fresh specs then start from the same state.

test('Week plan: an empty week explains where to start and offers to fill it', async ({ page }) => {
  await page.goto('/week');

  const empty = page.getByTestId('plan-empty');
  await expect(empty).toBeVisible();
  await expect(empty).toContainText('Diese Woche ist noch frei');
  await expect(page.locator('.plan-meal')).toHaveCount(0);
  await expect(page.locator('.plan-day')).toHaveCount(7);

  // Nothing planned: filling the week is offered, sending it to the shopping list is not.
  const fill = page.locator('form.plan-fill');
  await expect(fill.getByRole('button', { name: 'Woche füllen' })).toBeVisible();
  // The day strip jumps to each day; today's evening offers "+ Abendessen" straight away.
  await expect(page.locator('.plan-strip__day')).toHaveCount(7);
  await expect(page.locator('.plan-strip__day[aria-current="date"]')).toHaveCount(1);
  await expect(page.locator('.plan-day--today .plan-day__dinner')).toHaveText('Abendessen');
  await expect(page.locator('form.plan-shop')).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  // "+ Rezept" on today opens the recipe list in pick mode; cancelling leads back to the week.
  await page.locator('.plan-day--today .plan-day__plus').click();
  await page.locator('.plan-day--today .plan-day__add').click();
  await expect(page).toHaveURL(/\/(\?.*)?$/);
  const pick = page.locator('.plan-pick');
  await expect(pick).toBeVisible();
  await expectNoHorizontalScroll(page);
  await pick.getByRole('link', { name: 'Abbrechen' }).click();
  await expect(page).toHaveURL(/\/week/);
  await expect(page.getByTestId('plan-empty')).toBeVisible();
  await expect(page.locator('.plan-pick')).toHaveCount(0);
});

test('Shopping list: an empty list says how lines get there and leads to the recipes', async ({ page }) => {
  await page.goto('/shopping');

  const empty = page.locator('[data-shop-empty]');
  await expect(empty).toBeVisible();
  await expect(empty).toContainText('Noch nichts auf der Liste');
  await expect(empty).toContainText('„Liste“ im Rezept');
  await expectNoHorizontalScroll(page);

  await empty.getByRole('link', { name: 'Zur Rezeptliste' }).click();
  await expect(page).toHaveURL(/\/(\?.*)?$/);
  await expect(page.locator('[data-shop-empty]')).toHaveCount(0);
});
