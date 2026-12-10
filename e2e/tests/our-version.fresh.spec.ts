import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Our version of a recipe (wish 43b, docs/features/our-version.md): editing a recipe from elsewhere
// saves "Unsere Fassung", the original stays one tap away, and deleting ours brings it back.
// The demo recipes count as recipes from elsewhere. Second household (project "handy-fresh"),
// and only a step is added to the red Shakshuka: plan-budget.fresh plans it, but reads only its
// lines, which stay the same. The test ends by deleting our version again.
test('Our version: save it from the edit page, switch to the original, delete it', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  const step = 'Mit frischem Koriander servieren.';

  await page.goto('/recipe/red-shakshuka/bearbeiten');
  await expect(page.locator('.edit-ours')).toHaveText('Das Original bleibt erhalten und ist auf der Rezeptseite einen Tipp entfernt.');
  await page.locator('input[name="Form.Title"]').fill('Unsere Shakshuka');
  const steps = page.locator('textarea[name="Form.Steps"]');
  await steps.fill(`${await steps.inputValue()}\n${step}`);
  await expectNoHorizontalScroll(page);
  await page.getByRole('button', { name: 'Als unsere Fassung speichern' }).click();

  await expect(page).toHaveURL(/\/recipe\/red-shakshuka$/, { timeout: 60_000 });
  const switcher = page.locator('nav.adapt__switch');
  await expect(switcher.getByRole('link', { name: 'Unsere' })).toHaveAttribute('aria-current', 'page');
  await expect(page.locator('.adapt__summary')).toHaveText('Unsere Fassung: 1 Schritt geändert.');
  await expect(page.locator('.steps__item', { hasText: step })).toBeVisible();
  await expectNoHorizontalScroll(page);

  // The list row shows our title too (stage 3).
  await page.goto('/?showRed=true&q=Shakshuka');
  const row = page.locator('a.row[href="/recipe/red-shakshuka"]');
  await expect(row.locator('.row__title')).toHaveText('Unsere Shakshuka');
  await row.click();
  await expect(page).toHaveURL(/\/recipe\/red-shakshuka$/);

  // The original is one tap away, as written.
  await switcher.getByRole('link', { name: 'Original' }).click();
  await expect(page).toHaveURL(/fassung=original/);
  await expect(page.locator('nav.adapt__switch').getByRole('link', { name: 'Original' })).toHaveAttribute('aria-current', 'page');
  await expect(page.locator('.steps__item', { hasText: step })).toHaveCount(0);
  await page.locator('nav.adapt__switch').getByRole('link', { name: 'Unsere' }).click();
  await expect(page.locator('.steps__item', { hasText: step })).toBeVisible();

  // The edit page opens with our text and saves it again as ours.
  await page.goto('/recipe/red-shakshuka/bearbeiten');
  await expect(page.locator('textarea[name="Form.Steps"]')).toContainText(step);
  await expect(page.getByRole('button', { name: 'Unsere Fassung speichern' })).toBeVisible();

  // Deleting ours asks once, then the original shows again.
  await page.goto('/recipe/red-shakshuka');
  await page.locator('button[popovertarget="recipe-more"]').click();
  const remove = page.locator('#recipe-more details.recipe__own-delete');
  await remove.locator('summary').click();
  await expect(remove.getByText('Danach zeigt die Rezeptseite wieder das Original.')).toBeVisible();
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => remove.getByRole('button', { name: 'Ja, unsere Fassung löschen' }).click());
  await expect(page.locator('nav.adapt__switch')).toHaveCount(0);
  await expect(page.locator('.steps__item', { hasText: step })).toHaveCount(0);
  await expect(page.locator('details.recipe__own-delete')).toHaveCount(0);
  await page.goto('/?showRed=true&q=Shakshuka');
  await expect(page.locator('a.row[href="/recipe/red-shakshuka"] .row__title')).not.toHaveText('Unsere Shakshuka');
  expect(errors).toEqual([]);
});
