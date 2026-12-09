import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Restaurant memory (wish 46b, docs/features/restaurant-memory.md): add a restaurant, keep a visit
// with one dish, answer "Nicht vertragen" in place, see it first on the detail page and as the
// list's line; delete and undo. Fresh household, so the shared demo stays without restaurants.
test('Eating out: remember a restaurant, a visit and how it went', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  const name = `Beiz ${Date.now() % 100000}`;

  await page.goto('/auswaerts');
  await page.locator('[data-tour="eat-restaurants"]').click();
  await expect(page).toHaveURL(/\/auswaerts\/restaurants$/);
  await expectNoHorizontalScroll(page);

  // Add: a sheet with name and place, then the detail page.
  await page.locator('[data-tour="restaurants-add"]').click();
  const add = page.locator('#restaurant-add');
  await expect(add).toBeVisible();
  await add.locator('input[name=name]').fill(name);
  await add.locator('input[name=place]').fill('Zürich, Langstrasse');
  await add.locator('button[type=submit]').click();
  await expect(page).toHaveURL(/\/auswaerts\/restaurants\/[a-z0-9]+$/);
  await expect(page.locator('h1')).toHaveText(name);
  await expectNoHorizontalScroll(page);

  // A visit with one dish for the first person of "Today for".
  await page.locator('[data-tour="restaurant-visit"]').click();
  const visit = page.locator('#restaurant-visit');
  await expect(visit).toBeVisible();
  await visit.locator('input[name^="dish-"]').first().fill('Fischsuppe');
  await visit.locator('button[type=submit]').click();
  const memory = page.getByTestId('restaurant-memory');
  const open = memory.locator('.restaurant-order--open', { hasText: 'Fischsuppe' });
  await expect(open).toContainText('Noch offen');

  // Answer right there; the order moves up as "Nicht vertragen", and the page keeps its place.
  await afterPost(page, () => open.getByRole('button', { name: 'Nicht vertragen' }).click());
  const answered = memory.locator('.restaurant-order', { hasText: 'Fischsuppe' });
  await expect(answered.locator('.tried__state--no')).toHaveText('Nicht vertragen');
  await expect(memory.locator('.restaurant-order--open')).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  // The list counts it for the party.
  await page.goto('/auswaerts/restaurants');
  const row = page.locator('.restaurant-row', { hasText: name });
  await expect(row).toContainText('1 nicht vertragen');
  await expect(row).toContainText('Zürich, Langstrasse');

  // Delete on the detail page, undo on the list.
  await row.locator('a').click();
  await page.locator('form[action$="/loeschen"] button[type=submit]').click();
  await expect(page).toHaveURL(/geloescht=/);
  await expect(page.locator('.restaurant-row', { hasText: name })).toHaveCount(0);
  await page.locator('form[action$="/zurueck"] button[type=submit]').click();
  await expect(page.locator('h1')).toHaveText(name);
});
