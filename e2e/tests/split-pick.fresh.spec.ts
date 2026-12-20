import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';
import { deletePerson, formPost, ownPerson } from './diary-person';

// "Take a portion out" picked for a recipe (docs/plans/split-portion.md stage 2b): in the "why?"
// sheet of the demo pasta's crème fraîche, "So machen" keeps the split for this recipe; the adapted
// ingredient list then shows the crème fraîche for the others plus the portion with its substitute,
// the shopping list buys both, and "Wieder für alle gleich" goes back. Fresh household: the pick,
// the list and the people must not leak into the shared demo specs.
test('Recipe: take a portion out for this recipe, list and shopping follow', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  const suffix = Date.now() % 100000;
  const robin = `Laktose ${suffix}`;
  const alex = `Alles ${suffix}`;
  const { personId: robinId } = await ownPerson(page, robin, { lactose: 'true' });
  const { personId: alexId } = await ownPerson(page, alex);
  const recipeId = 'yellow-pasta-cremefraiche';
  try {
    await page.context().addCookies([{ name: 'dao-fuer', value: encodeURIComponent(`${robinId},${alexId}`), url: page.url() }]);
    await page.goto(`/recipe/${recipeId}`);
    const line = page.locator('[data-split-line]');
    await expect(line).toHaveCount(0);

    await page.locator('.ingredients__item', { hasText: 'Crème fraîche' }).locator('.ingredients__why').click();
    const sheet = page.locator('.why-sheet:popover-open');
    await expect(sheet.locator('[data-split-offer]')).toBeVisible();
    await expectNoHorizontalScroll(page);
    await afterPost(page, () => sheet.getByTestId('split-pick').click());

    await expect(line).toContainText(`ohne die Portion für ${robin}`);
    await expect(line.locator('.ingredients__portion')).toContainText(`Für ${robin}:`);
    await expect(line.locator('.ingredients__portion')).toContainText('statt Crème fraîche');
    await expectNoHorizontalScroll(page);

    await afterPost(page, () => page.locator('form[action="/shopping/recipes"] button[type="submit"]').first().click());
    await page.goto('/shopping');
    const items = page.locator('.shop-item, li', { hasText: /Crème fraîche/ });
    await expect(items.filter({ hasText: `statt Crème fraîche, für ${robin}` }).first()).toBeVisible();

    await page.goto(`/recipe/${recipeId}`);
    await page.locator('.ingredients__item', { hasText: 'Crème fraîche' }).locator('.ingredients__why').click();
    await afterPost(page, () => page.locator('.why-sheet:popover-open').getByTestId('split-unpick').click());
    await expect(line).toHaveCount(0);
  } finally {
    await formPost(page)('/recipes/choose-split', { recipeId, original: 'crème fraîche', split: 'false' });
    await formPost(page)('/shopping/remove-recipe', { recipeId });
    await deletePerson(page, robinId);
    await deletePerson(page, alexId);
  }
  expect(errors).toEqual([]);
});
