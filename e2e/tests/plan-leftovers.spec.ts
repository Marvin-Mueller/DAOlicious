import { test, expect, expectNoHorizontalScroll } from './fixtures';
import type { Page } from '@playwright/test';

// Leftovers hint in the week plan: the same dish today and tomorrow, for the demo person
// (histamine active), shows a calm hint on both days. Shared week plan, phone run only.

async function afterPost(page: Page, action: () => Promise<void>): Promise<void> {
  const done = page.evaluate(() => new Promise<void>(resolve => {
    (window as unknown as { Blazor: { addEventListener: (e: string, f: () => void) => void } })
      .Blazor.addEventListener('enhancedload', () => resolve());
  }));
  await action();
  await done;
}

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
  await expect(mealOn(tomorrow).locator('.plan-leftover')).toContainText('Reste von gestern');
  await expectNoHorizontalScroll(page);

  await page.goto(`/woche?ab=${today}`);
  await expect(mealOn(today).locator('.plan-leftover')).toContainText('Morgen gibt');

  // Tidy up: remove both dishes; the hint goes with them.
  for (const day of [today, tomorrow]) {
    await page.goto(`/woche?ab=${day}`);
    await afterPost(page, () => mealOn(day).locator('form[action="/woche/entfernen"] button').first().click());
  }
  await page.goto(`/woche?ab=${today}`);
  await expect(mealOn(today)).toHaveCount(0);
});
