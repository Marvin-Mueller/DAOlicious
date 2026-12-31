import { test, expect, afterPost, expectNoHorizontalScroll, removeMeal } from './fixtures';

// First run of a household (idea from #215): the week plan and the shopping list before anyone
// has planned a dish or put a line on the list. Runs in the project handy-first-run against the
// fresh household BEFORE the fresh specs (a project dependency in playwright.config.ts), so it
// sees the household untouched. What a test plans it removes: the fresh specs then start from the same state.

test('Week plan: an empty week explains where to start and offers to fill it', async ({ page }) => {
  await page.goto('/week');

  const empty = page.getByTestId('plan-empty');
  await expect(empty).toBeVisible();
  await expect(empty).toContainText('Diese Woche ist noch frei');
  // The page passes this as bare text, no <p>: a style that looks for elements must not hide it.
  await expect(empty.locator('.empty__text')).toBeVisible();
  await expect(page.locator('.plan-meal')).toHaveCount(0);
  await expect(page.locator('.plan-day')).toHaveCount(7);

  // Nothing planned: filling the week is offered; the shopping bag is there and says why it does nothing.
  const fill = page.locator('form.plan-fill');
  await expect(fill.getByRole('button', { name: 'Woche füllen' })).toBeVisible();
  // The day strip jumps to each day; today's evening offers "+ Abendessen" straight away.
  await expect(page.locator('.plan-strip__day')).toHaveCount(7);
  await expect(page.locator('.plan-strip__day[aria-current="date"]')).toHaveCount(1);
  await expect(page.locator('.plan-day--today .plan-day__dinner')).toHaveText('Abendessen');
  await page.locator('.page-header').getByRole('button', { name: 'Woche auf die Einkaufsliste' }).click();
  await expect(page.locator('.notice', { hasText: 'Für diese Woche gibt es nichts einzukaufen.' })).toBeVisible();
  await expect(empty).toBeVisible();
  await expectNoHorizontalScroll(page);

  // "+ Rezept" on today opens the recipe list in pick mode; cancelling leads back to the week.
  await page.locator('.plan-day--today .plan-day__plus').click();
  await page.locator('.plan-day--today .plan-day__add').click();
  await expect(page).toHaveURL(/\/recipes(\?.*)?$/);
  const pick = page.locator('.plan-pick');
  await expect(pick).toBeVisible();
  await expectNoHorizontalScroll(page);
  await pick.getByRole('link', { name: 'Abbrechen' }).click();
  await expect(page).toHaveURL(/\/week/);
  await expect(page.getByTestId('plan-empty')).toBeVisible();
  await expect(page.locator('.plan-pick')).toHaveCount(0);
});

test('Shopping list: an empty list says how lines get there and leads to the recipes', async ({ page }) => {
  await page.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 204 }));
  await page.goto('/shopping');

  const empty = page.locator('[data-shop-empty]');
  await expect(empty).toBeVisible();
  await expect(empty).toContainText('Noch nichts auf der Liste');
  await expect(empty).toContainText('„Liste“ im Rezept');
  await expectNoHorizontalScroll(page);

  // The "⋯" menu is there from the start; without lines only the markets make sense in it.
  await page.locator('.page-header').getByRole('button', { name: 'Mehr' }).click();
  const menu = page.locator('#shop-more');
  await expect(menu).toBeVisible();
  await expect(menu.locator('li')).toHaveText(['Märkte']);
  await menu.getByRole('link', { name: 'Märkte' }).click();
  await expect(page.locator('h1')).toHaveText('Märkte');
  await page.goBack();

  await empty.getByRole('link', { name: 'Zur Rezeptliste' }).click();
  await expect(page).toHaveURL(/\/recipes(\?.*)?$/);
  await expect(page.locator('[data-shop-empty]')).toHaveCount(0);
});

test('Start page: a dish picked for tonight ends up on it', async ({ page }) => {
  await page.goto('/');
  await page.getByTestId('today-pick').click();
  await expect(page).toHaveURL(/\/recipes(\?.*)?$/);
  await expect(page.locator('.plan-pick')).toContainText('Wähle ein Rezept für heute (Abendessen).');
  await page.locator('main a[href^="/recipe/"]').first().click();
  const title = (await page.locator('.recipe__title').innerText()).trim();
  await page.locator('.section-dock [data-tour="plan"]').click();
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());

  await page.goto('/');
  const card = page.getByTestId('today-card');
  await expect(card).toContainText(title);
  await expect(page.getByTestId('today-pick')).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  await page.goto('/week');
  await afterPost(page, () => removeMeal(page.locator('.plan-day--today .plan-meal')));
  await expect(page.locator('.plan-meal')).toHaveCount(0);
});
