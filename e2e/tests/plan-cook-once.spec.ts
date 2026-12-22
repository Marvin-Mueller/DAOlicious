import { test, expect, expectNoHorizontalScroll, afterPost, removeMeal, openMealMenu } from './fixtures';
import type { Page } from '@playwright/test';

// Meal prep (docs/features/meal-prep.md): a dish cooked ahead for the next day and the freezer, from the
// "Vorkochen" sheet. Days five and six ahead and another recipe than plan-leftovers.spec.ts, so the shared week
// plan of both specs never overlaps. Phone run only, in the serial project "handy-plan" (playwright.config.ts).

const recipe = '/recipe/yellow-kartoffelgratin';

async function plan(page: Page, dayIndex: number): Promise<string> {
  await page.goto(recipe);
  await page.locator('.section-dock [data-tour="plan"]').click();
  const day = page.locator('form[action="/week/plan"] select[name=day]');
  const value = await day.locator('option').nth(dayIndex).getAttribute('value');
  await day.selectOption(value!);
  await page.locator('form[action="/week/plan"] select[name=meal]').selectOption('Dinner');
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());
  return value!;
}

test('Week plan: cook ahead for the next day and the freezer, then cook fresh again', async ({ page }) => {

  const first = await plan(page, 5);

  const mealOn = (day: string) => page
    .locator('.plan-day', { has: page.locator(`a[href*="day=${day}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });

  // Open the sheet like a person: tick the next day, two portions more for the freezer, save.
  await page.goto(`/week?from=${first}`);
  await openMealMenu(mealOn(first));
  await mealOn(first).locator('[data-tour=plan-meal-prep]').click();
  const sheet = mealOn(first).locator('form[action="/week/prep"]');
  await expect(sheet).toBeVisible();
  // Seven days on, the chip names the date too, so it is not taken for the cooking day.
  await expect(sheet.locator('.chip').last()).toContainText(/\d/);
  const nextDay = sheet.locator('input[name=tag]').first();
  const second = (await nextDay.getAttribute('value'))!;
  await sheet.locator('.chip').first().click();
  await expect(nextDay).toBeChecked();
  const plus = sheet.locator('[data-step="1"]');
  await plus.click();
  await plus.click();
  await expect(sheet.locator('input[name=einfrieren]')).toHaveValue('2');
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => sheet.locator('button[type=submit]').click());

  // The cooking day names the batch and the freezer portions.
  await page.goto(`/week?from=${first}`);
  await expect(mealOn(first).locator('[data-tour=plan-cook-once-hint]')).toContainText('Portionen auf einmal');
  await expect(mealOn(first).locator('[data-tour=plan-cook-once-hint]')).toContainText('Tiefkühler');

  // The next day eats from it; "Doch frisch kochen" ends that.
  await page.goto(`/week?from=${second}`);
  await expect(mealOn(second).locator('[data-tour=plan-cook-once-hint]')).toContainText('Gekocht wird am Vortag');
  await openMealMenu(mealOn(second));
  await afterPost(page, () => mealOn(second).locator('[data-tour=plan-cook-fresh] button').click());
  await expect(mealOn(second).locator('[data-tour=plan-cook-once-hint]')).toHaveCount(0);
  await openMealMenu(mealOn(second));
  await expect(mealOn(second).locator('[data-tour=plan-meal-prep]')).toBeVisible();

  // Tidy up: remove both dishes.
  for (const day of [first, second]) {
    await page.goto(`/week?from=${day}`);
    await afterPost(page, () => removeMeal(mealOn(day)));
    await expect(mealOn(day)).toHaveCount(0);
  }
});
