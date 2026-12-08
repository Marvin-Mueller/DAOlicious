import { test, expect, expectNoHorizontalScroll } from './fixtures';
import type { Page } from '@playwright/test';

// Histamine hints in the week plan. Leftovers: the same dish today and tomorrow, for the demo person
// (histamine active), shows a calm hint on both days. Buy fresh: chicken later in the week.
// Shared week plan, phone run only.

async function afterPost(page: Page, action: () => Promise<void>): Promise<void> {
  const done = page.evaluate(() => new Promise<void>(resolve => {
    (window as unknown as { Blazor: { addEventListener: (e: string, f: () => void) => void } })
      .Blazor.addEventListener('enhancedload', () => resolve());
  }));
  await action();
  await done;
}

// Both tests plan the same recipe on neighbouring days: run them one after the other.
test.describe.configure({ mode: 'serial' });

const recipe = '/recipe/green-haehnchen-reis';

async function plan(page: Page, dayIndex: number): Promise<string> {
  await page.goto(recipe);
  await page.locator('.plan-cta > summary').click();
  const day = page.locator('form[action="/woche/planen"] select[name=day]');
  const value = await day.locator('option').nth(dayIndex).getAttribute('value');
  await day.selectOption(value!);
  await page.locator('form[action="/woche/planen"] select[name=meal]').selectOption('Lunch');
  await afterPost(page, () => page.locator('form[action="/woche/planen"] button[type=submit]').click());
  return value!;
}

test('Week plan: same dish two days in a row shows the leftovers hint', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared week plan, phone run only');

  const today = await plan(page, 0);
  const tomorrow = await plan(page, 1);

  const mealOn = (day: string) => page
    .locator('.plan-day', { has: page.locator(`a[href*="tag=${day}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });

  await page.goto(`/woche?ab=${tomorrow}`);
  await expect(mealOn(tomorrow).locator('[data-tour=plan-leftovers]')).toContainText('Reste von gestern');
  await expectNoHorizontalScroll(page);

  await page.goto(`/woche?ab=${today}`);
  await expect(mealOn(today).locator('[data-tour=plan-leftovers]')).toContainText('Morgen gibt');

  // Tidy up: remove both dishes; the hint goes with them.
  for (const day of [today, tomorrow]) {
    await page.goto(`/woche?ab=${day}`);
    await afterPost(page, () => mealOn(day).locator('form[action="/woche/entfernen"] button').first().click());
  }
  await page.goto(`/woche?ab=${today}`);
  await expect(mealOn(today)).toHaveCount(0);
});

test('Week plan: fish or meat later in the week says to buy it fresh', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared week plan, phone run only');

  // Two days ahead: a later day, and not part of a leftovers pair with the test above.
  const later = await plan(page, 2);
  await page.goto(`/woche?ab=${later}`);
  const meal = page
    .locator('.plan-day', { has: page.locator(`a[href*="tag=${later}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });
  await expect(meal.locator('[data-tour=plan-fresh]')).toContainText(/schenkel: erst am Kochtag frisch kaufen/);
  await expectNoHorizontalScroll(page);

  await afterPost(page, () => meal.locator('form[action="/woche/entfernen"] button').first().click());
  await expect(meal).toHaveCount(0);
});
