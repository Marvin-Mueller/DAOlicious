import { test, expect, expectNoHorizontalScroll, afterPost, removeMeal, openMealMenu, expectTourSpotOn } from './fixtures';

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

  // The sheet closes and the confirmation is on the screen, above the dock, with the way to the week.
  await expect(page.locator('#plan-sheet')).toBeHidden();
  const planned = page.locator('.notice--toast', { hasText: 'Geplant für' });
  await expect(planned).toBeInViewport({ ratio: 1 });

  const mealOn = (day: string) => page
    .locator('.plan-day', { has: page.locator(`a[href*="day=${day}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });

  await planned.getByRole('link', { name: 'Zum Wochenplan' }).click();
  await expect(page).toHaveURL(/\/week\?from=/);
  const meal = mealOn(from);
  await openMealMenu(meal);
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
  await afterPost(page, () => removeMeal(mealOn(to)));
  await expect(mealOn(to)).toHaveCount(0);
});

test('Week plan: the tour points at the first free dinner and ends at the bag', async ({ page }) => {
  await page.goto(recipe);
  await page.locator('.section-dock [data-tour="plan"]').click();
  const form = page.locator('form[action="/week/plan"]');
  // Next Monday: in the running week a Sunday would have no free day left.
  const days = await form.locator('select[name=day] option').evaluateAll(options => options.map(o => (o as HTMLOptionElement).value));
  const monday = days.slice(1).find(day => new Date(`${day}T12:00Z`).getUTCDay() === 1)!;
  await form.locator('select[name=day]').selectOption(monday);
  await form.locator('select[name=meal]').selectOption('Dinner');
  await afterPost(page, () => form.locator('button[type=submit]').click());

  const tip = page.locator('.tour-tip');
  const title = tip.locator('.tour-tip__title');
  const next = tip.locator('.btn--primary');
  // Only Monday is this test's own: plan-guests.spec.ts runs next to it and fills later days of the same week.
  const mondayDinner = page.locator('.plan-day', { has: page.locator(`a[href*="day=${monday}"]`) }).locator('.plan-day__dinner');
  const toPlanStep = async () => {
    await page.goto(`/week?from=${monday}&tour=woche`);
    await expect(title).toHaveText('Deine Woche');
    await next.click();
    await expect(title).toHaveText('Rezept einplanen');
    await expectTourSpotOn(page, page.locator('.plan-day__dinner').first());
  };

  await toPlanStep();
  await expect(mondayDinner).toHaveCount(0);
  await next.click();
  await expect(title).toHaveText('Die Woche einkaufen');
  await expect(page.locator('.plan-shop__btn')).toBeInViewport();
  await next.click();
  await expect(tip).toHaveCount(0);

  // Tidy up: remove the dish again, then Monday is the first free dinner.
  const meal = page.locator('.plan-meal').filter({ has: page.locator(`a[href="${recipe}"]`) }).first();
  await afterPost(page, () => removeMeal(meal));
  await toPlanStep();
  await expectTourSpotOn(page, mondayDinner);
});
