import { test, expect, expectNoHorizontalScroll, afterInstant, afterPost } from './fixtures';
import { firstLines } from './pdf-text';

// The printed cookbook (docs/features/printed-cookbook.md): from a heart to a book on paper.
// Favourites and the book are shared server state, so only the phone run changes them.
test('A favourite becomes a cookbook, to keep or to give away', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'one shared cookbook, phone run only');

  // A recipe no other spec marks as a favourite.
  const heart = page.locator('form[action="/recipes/favorite"] button');
  await page.goto('/recipe/red-shakshuka');
  await afterInstant(page, () => heart.click());
  await expect(heart).toHaveAttribute('aria-pressed', 'true');

  await page.goto('/');
  await page.getByTestId('cookbook-card').click();
  await expect(page.getByRole('heading', { level: 1, name: 'Kochbuch' })).toBeVisible();
  const sheets = page.locator('.menu-sheets').last();
  const shakshuka = page.getByTestId('menu-recipe').filter({ hasText: 'Shakshuka' });
  await expect(shakshuka).toHaveCount(1);
  await expect(page.getByTestId('cookbook-contents')).toContainText('Shakshuka');
  await expect(sheets).toContainText('Kein medizinisches Versprechen');
  await expectNoHorizontalScroll(page);

  // A tap on the cover opens what can be changed by hand.
  await page.locator('.menu-sheets--first').click();
  await afterPost(page, () => page.getByText('Zum Verschenken', { exact: true }).click());
  await expect(sheets).not.toContainText('Kein medizinisches Versprechen');
  await page.getByLabel('Widmung').fill('Zum Einzug');
  await afterPost(page, () => page.getByLabel('Widmung').blur());
  await expect(page.getByTestId('cookbook-cover')).toContainText('Zum Einzug');

  // On paper: cover, contents and at least one recipe, no controls, text clear of the edge.
  const pdf = await page.pdf({ preferCSSPageSize: true });
  const lines = firstLines(pdf);
  expect(lines.length).toBeGreaterThanOrEqual(3);
  expect(Math.min(...lines)).toBeGreaterThan(8);
  await page.emulateMedia({ media: 'print' });
  await expect(page.getByLabel('Widmung')).toBeHidden();
  await expect(shakshuka).toBeVisible();
  await page.emulateMedia({ media: 'screen' });

  // Unticked in the sheet, it leaves the book but stays a favourite.
  await page.getByRole('button', { name: /^Rezepte: / }).click();
  const tick = page.getByRole('checkbox', { name: /Shakshuka/ });
  await tick.uncheck();
  await afterPost(page, () => page.locator('#cookbook-recipes').getByRole('button', { name: 'Speichern' }).click());
  await expect(shakshuka).toHaveCount(0);

  // Tidy up.
  await page.getByRole('button', { name: /^Rezepte: / }).click();
  await tick.check();
  await afterPost(page, () => page.locator('#cookbook-recipes').getByRole('button', { name: 'Speichern' }).click());
  await expect(shakshuka).toHaveCount(1);
  await page.goto('/recipe/red-shakshuka');
  await afterInstant(page, () => heart.click());
});
