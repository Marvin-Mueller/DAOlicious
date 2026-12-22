import { test, expect, expectNoHorizontalScroll } from './fixtures';

// From a book (docs/features/cookbook-pages.md): on the edit page "Aus einem Buch?" opens, takes book and
// page, and after saving the recipe page shows the book line; the edit page suggests the
// book next time. Fresh household, so the shared demo recipes keep no book.
test('Edit: a recipe gets its cookbook, the recipe page shows it', { tag: '@ingest' }, async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  await page.goto('/recipe/yellow-kartoffelgratin/edit');
  const group = page.locator('details.recipe-book');
  await expect(group).not.toHaveAttribute('open', '');
  await group.locator('summary').click();
  await expect(group.getByLabel('Buch', { exact: true })).toBeVisible();
  await expectNoHorizontalScroll(page);
  await group.getByLabel('Buch', { exact: true }).fill('Einfach kochen');
  await group.getByLabel('Seite').fill('42');
  await page.getByRole('button', { name: 'Speichern' }).click();

  await expect(page).toHaveURL(/\/recipe\/yellow-kartoffelgratin$/, { timeout: 60_000 });
  await expect(page.locator('[data-recipe-book]')).toHaveText('Aus „Einfach kochen“, S. 42');
  await expectNoHorizontalScroll(page);

  await page.goto('/recipe/yellow-kartoffelgratin/edit');
  await expect(page.locator('details.recipe-book')).toHaveAttribute('open', '');
  await expect(page.locator('#book-titles option[value="Einfach kochen"]')).toHaveCount(1);
});
