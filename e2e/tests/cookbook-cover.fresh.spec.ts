import { test, expect, afterInstant, afterPost } from './fixtures';

// The cover of the printed cookbook (docs/features/printed-cookbook.md): a gift leaves out the photo of
// a recipe from a printed book, but the cover chosen "For us" has to come back with it.
// Fresh household, because its demo recipes have photos.
const heart = 'form[action="/recipes/favorite"] button';
const favourites = ['yellow-pasta-cremefraiche', 'yellow-kartoffelstock', 'green-haehnchen-reis'];

test('A chosen cover comes back after a look at the gift', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  await page.goto('/recipe/yellow-pasta-cremefraiche/edit');
  await page.locator('details.recipe-book summary').click();
  await page.locator('details.recipe-book').getByLabel('Buch', { exact: true }).fill('Pasta für alle');
  await page.getByRole('button', { name: 'Speichern' }).click();
  await expect(page).toHaveURL(/\/recipe\/yellow-pasta-cremefraiche$/, { timeout: 60_000 });

  for (const id of favourites) {
    await page.goto(`/recipe/${id}`);
    await afterInstant(page, () => page.locator(heart).click());
    await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'true');
  }

  await page.goto('/cookbook');
  await page.locator('.menu-sheets--first').click();
  const cover = page.locator('#cookbook-cover');
  const chosen = cover.locator('option:checked');
  await afterPost(page, async () => { await cover.selectOption({ label: 'Pasta mit Zucchini und Crème fraîche' }); });
  await expect(chosen).toHaveText('Pasta mit Zucchini und Crème fraîche');

  await afterPost(page, () => page.getByText('Zum Verschenken', { exact: true }).click());
  await expect(cover.locator('option')).toHaveCount(2);
  await expect(chosen).not.toHaveText('Pasta mit Zucchini und Crème fraîche');

  await afterPost(page, () => page.getByText('Für uns', { exact: true }).click());
  await expect(chosen).toHaveText('Pasta mit Zucchini und Crème fraîche');

  // Tidy up the favourites; the other fresh specs do not read the book.
  for (const id of favourites) {
    await page.goto(`/recipe/${id}`);
    await afterInstant(page, () => page.locator(heart).click());
    await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'false');
  }
});
