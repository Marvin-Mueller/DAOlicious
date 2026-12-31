import { test, expect, expectNoHorizontalScroll } from './fixtures';

// (ADR 0039): "in season" marks. scripts/e2e.sh fixes the month to July
// (Daolicious__SeasonMonth=7), when Swiss potatoes are fresh; chicken and rice has no
// seasonal main ingredient and stays neutral. Fresh household (*.fresh.spec.ts): the shared
// demo household changes "Today for" in other specs, which can hide the gratin.
test('In season: the ingredient line and the meta row show the leaf, the list card stays short', async ({ page }) => {
  await page.goto('/recipes');
  const gratin = page.locator('a.row', { hasText: 'Kartoffelgratin mit Sahne' });
  await expect(gratin).toBeVisible();
  // Declutter: the recipe list card shows photo, title, verdict and time only.
  await expect(page.locator('.recipe-list .row__season')).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  await gratin.click();
  await expect(page).toHaveURL(/\/recipe\/yellow-kartoffelgratin/);
  const potatoes = page.locator('.ingredients__item', { hasText: /g Kartoffeln/ });
  await expect(potatoes.locator('.ingredients__season')).toHaveText('Gerade Saison');
  await expect(page.locator('.ingredients__item', { hasText: 'Sahne' }).locator('.ingredients__season')).toHaveCount(0);
  await expect(page.locator('.recipe__facts .row__season')).toHaveText('Saison');
  await expectNoHorizontalScroll(page);

  await page.goto('/recipe/green-haehnchen-reis');
  await expect(page.locator('.recipe__facts .row__season')).toHaveCount(0);
});

test('Help explains what "in season" means', async ({ page }) => {
  await page.goto('/help');
  await page.locator('#fragen > .fold > .fold__summary').click();
  await expect(page.getByText('Was heisst „Saison“?')).toBeVisible();
});

// The filter "In Saison" narrows the list to recipes in season this month (July in
// E2E), the active chip removes it again, and "Filter zurücksetzen" clears it.
test('In season: the filter narrows the list, the chip and reset clear it', async ({ page }) => {
  await page.goto('/recipes');
  const gratin = page.locator('a.row[href="/recipe/yellow-kartoffelgratin"]');
  const chicken = page.locator('a.row[href="/recipe/green-haehnchen-reis"]');
  await expect(chicken).toBeVisible();

  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  const toggle = page.locator('#filter-sheet #filter-season');
  await expect(page.locator('#filter-sheet label[for="filter-season"]')).toContainText('Hauptzutaten gerade frisch aus der Schweiz');
  await page.locator('#filter-sheet label[for="filter-season"]').click();
  await expect(toggle).toBeChecked();
  await page.locator('#filter-sheet button[type="submit"]').click();

  await expect(page).toHaveURL(/season=1/);
  await expect(gratin).toBeVisible();
  await expect(chicken).toHaveCount(0);
  await expect(page.locator('.finder__count')).toHaveText('1');
  await expectNoHorizontalScroll(page);

  // The active chip takes the filter away again.
  await page.locator('.active-filters a', { hasText: 'In Saison' }).click();
  await expect(page).not.toHaveURL(/season=1/);
  await expect(chicken).toBeVisible();

  // "Filter zurücksetzen" clears it too.
  await page.goto('/recipes?season=1');
  await expect(chicken).toHaveCount(0);
  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  // "Filter zurücksetzen" clears the sheet in place; the button then shows the result.
  await page.locator('#filter-sheet a', { hasText: 'Filter zurücksetzen' }).click();
  await expect(page.locator('#filter-sheet #filter-season')).not.toBeChecked();
  await page.locator('#filter-sheet button[type="submit"]').click();
  await expect(page).not.toHaveURL(/season=1/);
  await expect(chicken).toBeVisible();
});
