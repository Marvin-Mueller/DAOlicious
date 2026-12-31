import { test, expect, expectNoHorizontalScroll, openExtra } from './fixtures';

// Photo shelves and category tiles at the top of the recipe list. scripts/e2e.sh gives
// the fresh household's demo recipes their CC0 photos. All demo recipes are main dishes, so the
// category row appears once a second category has a photo: the test gives the gratin an own
// category, taps its tile, lands on the filtered list, and takes the category away again.
test('Category tiles: an own category gets a photo tile that opens the filtered list', async ({ page }) => {
  const word = 'Sonntagsessen';
  await page.goto('/recipes');
  await expect(page.getByTestId('shelf-categories')).toHaveCount(0);

  await page.goto('/recipe/yellow-kartoffelgratin');
  await openExtra(page, '.recipe__categories');
  await page.locator('.recipe-tags__list button[popovertarget="tags-sheet"]').click();
  await page.locator('#tags-own').fill(word);
  await page.locator('#tags-sheet button[type="submit"]:not([name])').click();
  await expect(page.locator('.recipe-tags__list a', { hasText: word })).toBeVisible();

  await page.goto('/recipes');
  const tiles = page.getByTestId('shelf-categories');
  await expect(tiles.getByRole('heading', { name: 'Kategorien' })).toBeVisible();
  const tile = tiles.locator('a.photo-tile', { hasText: word });
  await expect(tile.locator('img')).toHaveAttribute('src', '/recipe-images/yellow-kartoffelgratin.jpg');
  await expect(page.getByRole('heading', { name: 'Alle Rezepte' })).toBeVisible();
  await expectNoHorizontalScroll(page);

  await tile.click();
  await expect(page).toHaveURL(/category=Sonntagsessen/);
  // A filtered list shows no shelves, only what the filter keeps.
  await expect(page.getByTestId('shelves')).toHaveCount(0);
  await expect(page.locator('.recipe-list a.row')).toHaveCount(1);
  await expect(page.locator('.recipe-list a.row[href="/recipe/yellow-kartoffelgratin"]')).toBeVisible();

  await page.goto('/recipe/yellow-kartoffelgratin');
  await openExtra(page, '.recipe__categories');
  await page.locator('.recipe-tags__list button[popovertarget="tags-sheet"]').click();
  await page.locator('#tags-sheet button[name="reset"]').click();
  await expect(page.locator('.recipe-tags__list a', { hasText: word })).toHaveCount(0);
  await page.goto('/recipes');
  await expect(page.getByTestId('shelf-categories')).toHaveCount(0);
});
