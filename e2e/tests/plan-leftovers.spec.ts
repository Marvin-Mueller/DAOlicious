import { test, expect, expectNoHorizontalScroll, afterPost, removeMeal, addDays } from './fixtures';
import type { Page } from '@playwright/test';

// Histamine hints in the week plan and the "Today" card on the recipe list. Leftovers: the same dish
// today and tomorrow, for the demo person (histamine active), shows a calm hint on both days. Buy
// fresh: chicken later in the week, in the plan, on the Today card and on the shopping list.
// Shared week plan: phone run only, in the serial project "handy-plan" (playwright.config.ts).

// Both tests plan the same recipe on neighbouring days: run them one after the other.
test.describe.configure({ mode: 'serial' });

const recipe = '/recipe/green-haehnchen-reis';

async function plan(page: Page, dayIndex: number, meal = 'Lunch', path = recipe): Promise<string> {
  await page.goto(path);
  await page.locator('.section-dock [data-tour="plan"]').click();
  const day = page.locator('form[action="/week/plan"] select[name=day]');
  const value = await day.locator('option').nth(dayIndex).getAttribute('value');
  await day.selectOption(value!);
  await page.locator('form[action="/week/plan"] select[name=meal]').selectOption(meal);
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());
  return value!;
}

test('Week plan: same dish two days in a row shows the leftovers hint', async ({ page }) => {

  const today = await plan(page, 0);
  const tomorrow = await plan(page, 1);

  const mealOn = (day: string) => page
    .locator('.plan-day', { has: page.locator(`a[href*="day=${day}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });

  await page.goto(`/week?from=${tomorrow}`);
  await expect(mealOn(tomorrow).locator('[data-tour=plan-leftovers]')).toContainText('Reste von gestern');
  await expectNoHorizontalScroll(page);

  await page.goto(`/week?from=${today}`);
  await expect(mealOn(today).locator('[data-tour=plan-leftovers]')).toContainText('Friere die Portion für morgen');

  // Tidy up: remove both dishes; the hint goes with them.
  for (const day of [today, tomorrow]) {
    await page.goto(`/week?from=${day}`);
    await afterPost(page, () => removeMeal(mealOn(day)));
  }
  await page.goto(`/week?from=${today}`);
  await expect(mealOn(today)).toHaveCount(0);
});

test('Week plan: fish or meat later in the week says to buy it fresh', async ({ page }) => {

  // Two days ahead: a later day, and not part of a leftovers pair with the test above.
  const later = await plan(page, 2);
  await page.goto(`/week?from=${later}`);
  const meal = page
    .locator('.plan-day', { has: page.locator(`a[href*="day=${later}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });
  await expect(meal.locator('[data-tour=plan-fresh]')).toContainText(/schenkel: erst am Kochtag frisch kaufen/);
  await expectNoHorizontalScroll(page);

  await afterPost(page, () => removeMeal(meal));
  await expect(meal).toHaveCount(0);
});

test('Start page: today\'s dish shows on the Today card, one tap opens the recipe or starts cooking', async ({ page }) => {

  const gratin = '/recipe/yellow-kartoffelgratin';
  const today = await plan(page, 0, 'Breakfast', gratin);
  await page.goto('/');
  const card = page.getByTestId('today-card');
  const dish = card.locator(`a[href="${gratin}"]`, { hasText: 'Frühstück' });
  await expect(dish).toBeVisible();
  await expect(dish.locator('.verdict')).toBeVisible();
  await expectNoHorizontalScroll(page);

  await dish.click();
  await expect(page).toHaveURL(new RegExp(`${gratin}$`));
  await expect(page.locator('.verdict-panel')).toBeVisible();

  // One tap from the start page into the steps (docs/plans/simpler-structure.md).
  await page.goto('/');
  await page.getByTestId('today-cook').click();
  await expect(page).toHaveURL(/\/recipe\/[^/]+\/cook/);
  await expect(page.locator('#schritt-0.is-current')).toBeVisible();

  // The recipe list is only the list.
  await page.goto('/recipes');
  await expect(page.getByTestId('today-card')).toHaveCount(0);

  // Tidy up: remove the breakfast again.
  await page.goto(`/week?from=${today}`);
  const meal = page
    .locator('.plan-day', { has: page.locator(`a[href*="day=${today}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${gratin}"]`) })
    // The slot label, not the whole card: the move sheet's meal options say "Frühstück" too.
    .filter({ has: page.locator('.plan-meal__slot', { hasText: 'Frühstück' }) });
  await afterPost(page, () => removeMeal(meal));
  await expect(meal).toHaveCount(0);
});

test('Start page: meat planned in a few days gets a buy-fresh reminder on the Today card', async ({ page }) => {

  const later = await plan(page, 3, 'Breakfast');
  await page.goto('/');
  await expect(page.getByTestId('today-fresh').first()).toContainText(/schenkel\. Erst am Kochtag frisch kaufen/);
  await expectNoHorizontalScroll(page);

  await page.goto(`/week?from=${later}`);
  const meal = page
    .locator('.plan-day', { has: page.locator(`a[href*="day=${later}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) })
    // The slot label, not the whole card: the move sheet's meal options say "Frühstück" too.
    .filter({ has: page.locator('.plan-meal__slot', { hasText: 'Frühstück' }) });
  await afterPost(page, () => removeMeal(meal));
  await expect(meal).toHaveCount(0);
});

test('Shopping list: fish or meat from the week plan names its cooking day', async ({ page }) => {

  const recipeIds = async () => page.locator('.shop-recipe form[action="/shopping/remove-recipe"] input[name=recipeId]')
    .evaluateAll(inputs => inputs.map(i => (i as HTMLInputElement).value));
  await page.goto('/shopping');
  const before = new Set(await recipeIds());

  // Three days ahead: a weekday name, not "tomorrow", and no leftovers pair with the tests above.
  const later = await plan(page, 3);
  await page.goto(`/week?from=${later}`);
  await page.locator('form[action="/week/shopping"] button[type=submit]').click();
  await expect(page).toHaveURL(/\/shopping$/);

  const line = page.locator('.shop-item', { hasText: 'schenkel' });
  await expect(line.locator('[data-tour=shop-fresh]')).toContainText(/Für \S+: erst am Kochtag kaufen/);
  // By the name alone: the line below the name lists the dishes, and "Hähnchen-Reis" says "Reis" too.
  const rice = page.locator('.shop-item', { has: page.locator('.shop-item__name', { hasText: 'Reis' }) });
  await expect(rice.locator('[data-tour=shop-fresh]')).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  // Ticked off, the line no longer needs the reminder.
  await afterPost(page, () => line.first().click());
  await expect(page.locator('.shop-item--done', { hasText: 'schenkel' }).locator('[data-tour=shop-fresh]')).toHaveCount(0);

  // Tidy up: take off what the week put on the list, then the dish.
  await page.locator('.shop-recipes summary').click();
  for (const id of (await recipeIds()).filter(id => !before.has(id))) {
    await afterPost(page, () => page.locator(`.shop-recipe:has(input[value="${id}"]) button`).click());
  }
  await page.goto(`/week?from=${later}`);
  const meal = page
    .locator('.plan-day', { has: page.locator(`a[href*="day=${later}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });
  await afterPost(page, () => removeMeal(meal));
  await expect(meal).toHaveCount(0);
});

test('Week plan: a dish offered on a day is planned with one tap, first the dinner, then the lunch', async ({ page }) => {
  await page.goto('/week');
  const today = new URL((await page.locator('.plan-day--today .plan-day__add').getAttribute('href'))!, page.url()).searchParams.get('day')!;
  // A week no other spec plans in.
  await page.goto(`/week?from=${addDays(today, 21)}`);
  const day = page.locator('.plan-day').first();
  const sheet = page.locator('.plan-day-add:popover-open');

  for (const [meal, opener] of [['Abendessen', '.plan-day__dinner'], ['Mittagessen', '.plan-day__plus']]) {
    await day.locator(opener).click();
    await expect(sheet.locator('.plan-dishes__meal')).toHaveText(meal);
    const dish = sheet.locator('.plan-dish').first();
    const title = (await dish.locator('.plan-meal__title').textContent())!.trim();
    await afterPost(page, () => dish.click());

    await expect(sheet).toHaveCount(0);
    await expect(page).toHaveURL(/\/week\?from=/);
    const planned = day.locator('.plan-meal', { has: page.locator('.plan-meal__slot', { hasText: meal }) });
    await expect(planned.locator('.plan-meal__title')).toHaveText(title);
    await expectNoHorizontalScroll(page);
  }

  // Tidy up.
  for (let left = 2; left > 0; left--) {
    await afterPost(page, () => removeMeal(day.locator('.plan-meal').last()));
    await expect(day.locator('.plan-meal')).toHaveCount(left - 1);
  }
});
