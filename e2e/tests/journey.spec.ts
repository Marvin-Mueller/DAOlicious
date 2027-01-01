import { test, expect, expectNoHorizontalScroll, afterInstant } from './fixtures';

// The culinary journey (docs/features/journey.md): from the recipe list to the map, a continent
// opens, and a dish nobody has taken yet opens like any recipe.
test('The recipe list leads to the journey, a continent opens its dishes', async ({ page }) => {
  await page.goto('/recipes');
  await page.getByTestId('journey-card').click();
  await expect(page).toHaveURL(/\/journey$/);
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Weltreise');
  await expect(page.getByRole('img', { name: /von 52 Ländern gekocht/ })).toBeVisible();
  await expectNoHorizontalScroll(page);

  await page.getByRole('heading', { name: 'Europa' }).click();
  await page.locator('[data-country="es"] a:visible').first().click();
  await expect(page).toHaveURL(/\/recipe\/journey-es$/);
  // Nobody has cooked it yet: that stands unfolded, and on paper.
  const origin = page.getByText('Für die Weltreise geschrieben', { exact: false }).filter({ visible: true });
  await expect(origin).toHaveCount(1);
  await page.emulateMedia({ media: 'print' });
  await expect(origin).toHaveCount(1);
  await page.emulateMedia({ media: 'screen' });
});

// js/pages/journey-map.js: recorded are the countries that arrive, since the mark goes with its motion.
test('A country cooked since the last visit arrives on the map, once', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared ratings, phone run only');
  await page.addInitScript(() => {
    const w = window as unknown as { __arrived: string[] };
    w.__arrived = [];
    new MutationObserver(changes => changes.forEach(({ target }) => {
      if (target instanceof SVGElement && target.hasAttribute('data-arrived')) w.__arrived.push(target.dataset.cooked!);
    })).observe(document, { subtree: true, attributes: true, attributeFilter: ['data-arrived'] });
  });
  const arrived = () => page.evaluate(() => [...new Set((window as unknown as { __arrived: string[] }).__arrived)]);
  const openMap = async () => {
    await page.goto('/journey');
    await expect(page.locator('.journey-map')).toBeVisible();
    await expect.poll(() => page.evaluate(() => localStorage.getItem('dao-journey-seen'))).not.toBeNull();
  };
  const star = async () => {
    await page.goto('/recipe/journey-pt');
    const rating = page.locator('details:has(> .fold__summary):has(form.star-row)').last(); // folded until someone rated
    if (!await rating.evaluate(fold => (fold as HTMLDetailsElement).open)) await rating.locator('> .fold__summary').click();
    await afterInstant(page, () => rating.locator('form.star-row').first().getByRole('button', { name: /^4 von 5 Sternen/ }).click());
  };

  await openMap();
  expect(await arrived()).toEqual([]);
  await star();
  try {
    await openMap();
    await expect.poll(arrived).toEqual(['pt']);
    await openMap();
    expect(await arrived()).toEqual([]);
  } finally {
    await star(); // the chosen star again clears it
  }
});
