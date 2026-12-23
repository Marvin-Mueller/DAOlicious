import { test, expect, afterPost, expectNoHorizontalScroll } from './fixtures';
import { deletePerson, formPost, ownPerson } from './diary-person';

// What the recipe page leaves out for "Today for" is not bought: the list names it once under the
// lines, and a tap puts it on the list anyway. Fresh household, own person away from the shared table
// (householdShown without household), so specs running at the same time keep their swaps.
test('Shopping: a left-out ingredient is named under the list and bought on a tap', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  const recipeId = 'green-haehnchen-reis';
  const { personId } = await ownPerson(page, `Ohne ${Date.now() % 100000}`, { notTolerated: 'Pflanzenöl', householdShown: 'true' });
  try {
    await page.context().addCookies([{ name: 'dao-fuer', value: encodeURIComponent(personId), url: page.url() }]);
    await formPost(page)('/shopping/recipes', { recipeId });
    await page.goto('/shopping');

    const row = page.getByTestId('shop-left-out');
    const line = page.locator('form[action="/shopping/tick"] button', { hasText: 'Pflanzenöl' });
    await expect(row).toContainText('Weggelassen:');
    await expect(line).toHaveCount(0);
    await expectNoHorizontalScroll(page);

    await afterPost(page, () => row.getByRole('button', { name: /Pflanzenöl trotzdem kaufen/ }).click());

    await expect(line).toBeVisible();
    await expect(row).toHaveCount(0);
    expect(errors).toEqual([]);
  } finally {
    await formPost(page)('/shopping/remove-recipe', { recipeId });
    await deletePerson(page, personId);
  }
});
