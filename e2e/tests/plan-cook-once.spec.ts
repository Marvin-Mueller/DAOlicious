import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';
import type { Page } from '@playwright/test';

// Cook once, eat twice: the same dish on two days in a row, the second planned as leftovers.
// Days five and six ahead and another recipe than plan-leftovers.spec.ts, so the shared week
// plan of both specs never overlaps. Phone run only.

const recipe = '/recipe/yellow-kartoffelgratin';

async function plan(page: Page, dayIndex: number): Promise<string> {
  await page.goto(recipe);
  await page.locator('.plan-cta > summary').click();
  const day = page.locator('form[action="/woche/planen"] select[name=day]');
  const value = await day.locator('option').nth(dayIndex).getAttribute('value');
  await day.selectOption(value!);
  await page.locator('form[action="/woche/planen"] select[name=meal]').selectOption('Dinner');
  await afterPost(page, () => page.locator('form[action="/woche/planen"] button[type=submit]').click());
  return value!;
}

test('Week plan: plan the second day as leftovers and back', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared week plan, phone run only');

  const first = await plan(page, 5);
  const second = await plan(page, 6);

  const mealOn = (day: string) => page
    .locator('.plan-day', { has: page.locator(`a[href*="tag=${day}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });

  await page.goto(`/woche?ab=${second}`);
  const toggle = mealOn(second).locator('[data-tour=plan-cook-once] button');
  await expect(toggle).toContainText('Als Reste planen');
  await expect(mealOn(first).locator('[data-tour=plan-cook-once]')).toHaveCount(0);

  // Tap like a person: the second day becomes leftovers, the first day cooks for both.
  await afterPost(page, () => toggle.click());
  await expect(mealOn(second).locator('[data-tour=plan-cook-once-hint]')).toContainText('Gekocht wird am Vortag');
  await expect(mealOn(second).locator('[data-tour=plan-cook-once] button')).toHaveAttribute('aria-pressed', 'true');
  await expectNoHorizontalScroll(page);

  await page.goto(`/woche?ab=${first}`);
  await expect(mealOn(first).locator('[data-tour=plan-cook-once-hint]')).toContainText('Portionen, der Rest ist für morgen');

  // And back: cooking fresh again removes both hints.
  await page.goto(`/woche?ab=${second}`);
  await afterPost(page, () => mealOn(second).locator('[data-tour=plan-cook-once] button').click());
  await expect(mealOn(second).locator('[data-tour=plan-cook-once] button')).toContainText('Als Reste planen');
  await expect(mealOn(second).locator('[data-tour=plan-cook-once-hint]')).toHaveCount(0);

  // Tidy up: remove both dishes.
  for (const day of [first, second]) {
    await page.goto(`/woche?ab=${day}`);
    await afterPost(page, () => mealOn(day).locator('form[action="/woche/entfernen"] button').first().click());
    await expect(mealOn(day)).toHaveCount(0);
  }
});
