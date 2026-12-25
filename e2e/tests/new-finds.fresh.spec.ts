import { test, expect, expectNoHorizontalScroll } from './fixtures';

// New finds (docs/features/discover.md): scripts/e2e.sh leaves two finds in the fresh household.
// Their addresses do not exist, so the import runs for real and fails without asking a portal.
test('Neu entdeckt: a tap imports the recipe of that row', { tag: '@ingest' }, async ({ page }) => {
  await page.goto('/recipes');
  const card = page.getByTestId('new-finds');
  await expect(card.getByRole('heading', { name: 'Neu entdeckt' })).toBeVisible();
  const rows = card.getByRole('button');
  await expect(rows).toHaveCount(2);
  await expect(rows.first()).toContainText('Demoportal');
  await expectNoHorizontalScroll(page);

  await rows.filter({ hasText: 'Kartoffelpfanne vom Portal' }).click();

  await expect(page).toHaveURL(/\/import\/status\//);
  // The way to try again carries the address of the tapped row, not of its neighbour.
  await expect(page.getByRole('link', { name: 'Nochmals versuchen' }))
    .toHaveAttribute('href', `/import?url=${encodeURIComponent('https://portal.invalid/rezept/2')}`, { timeout: 30_000 });

  // A search is about the household's own recipes: no finds there.
  await page.goto('/recipes?q=Reis');
  await expect(page.getByTestId('new-finds')).toHaveCount(0);
});
