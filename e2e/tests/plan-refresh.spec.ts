import type { Page } from '@playwright/test';
import { test, expect, afterPost, openMealMenu, removeMeal } from './fixtures';
import { openHeld } from './held-refresh';

// Someone else plans a dish above, or removes the dish, while its menu or sheet is open and the
// refresh is on its way: what is open must never turn into the menu of another dish (js/app.js,
// closeSheets). Shared week plan: serial project "handy-plan" (playwright.config.ts).

test.use({ serviceWorkers: 'block' });
test.slow(); // two people planning dishes, one page after the other

const [mine, theirs] = ['/recipe/green-haehnchen-reis', '/recipe/yellow-kartoffelstock'];

async function plan(page: Page, recipe: string, slot: 'Lunch' | 'Dinner') {
  await page.goto(recipe);
  await page.locator('.section-dock [data-tour="plan"]').click();
  const form = page.locator('form[action="/week/plan"]');
  const day = (await form.locator('select[name=day] option').nth(5).getAttribute('value'))!;
  await form.locator('select[name=day]').selectOption(day);
  await form.locator('select[name=meal]').selectOption(slot);
  await afterPost(page, () => form.locator('button[type=submit]').click());
  return day;
}

const mealOn = (page: Page, day: string, recipe: string) => page
  .locator('.plan-day', { has: page.locator(`a[href*="day=${day}"]`) })
  .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });

for (const what of ['menu', 'move sheet'] as const) {
  for (const change of ['adds a dish above', 'removes the dish'] as const) {
    test(`Week plan: someone else ${change} while its ${what} is open`, async ({ page, context }) => {
      const someone = await context.newPage();
      const day = await plan(someone, mine, 'Dinner');
      if (change === 'removes the dish') await plan(someone, theirs, 'Dinner'); // stands below
      const held = await openHeld(page, `/week?from=${day}`);
      if (change === 'removes the dish') {
        await someone.goto(`/week?from=${day}`);
        await afterPost(someone, () => removeMeal(mealOn(someone, day, mine)));
      } else {
        await plan(someone, theirs, 'Lunch');
      }

      await held.refresh();
      await held.onItsWay();
      const meal = mealOn(page, day, mine);
      await openMealMenu(meal);
      if (what === 'move sheet') {
        await meal.locator('[data-plan-move]').click();
        await page.locator('.plan-move:popover-open select[name=day]').selectOption({ index: 1 });
      }
      await held.land();

      const other = mealOn(page, day, theirs);
      await expect(other).toBeVisible();
      await expect(page.locator('[popover]:popover-open')).toHaveCount(0);
      await openMealMenu(other);
      await other.locator('[data-plan-move]').click();
      await expect(page.locator('.plan-move:popover-open select[name=day]')).toHaveValue(day);

      await someone.goto(`/week?from=${day}`);
      for (const recipe of [mine, theirs]) {
        const left = mealOn(someone, day, recipe);
        if (await left.count()) await afterPost(someone, () => removeMeal(left));
      }
    });
  }
}
