import { test, expect, expectNoHorizontalScroll, afterPost, openSavedRecipe, fillRows } from './fixtures';
import { deletePerson, ownPerson } from './diary-person';

// Foods only the steps name (ADR 0097): the recipe lists no butter and a step takes some. Its name
// stands above the list and opens the reason, and the adapted step takes the substitute.
test('Recipe: a food only the steps name is named above the list and replaced in its step', { tag: '@ingest' }, async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  test.setTimeout(120_000);
  const n = Date.now() % 100000;
  const { personId } = await ownPerson(page, `Schritt ${n}`, { avoid: 'Milk', householdShown: 'true' });

  await page.goto('/import');
  await page.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type="submit"]').click();
  await expect(page).toHaveURL(/\/import\/draft\//);
  await page.locator('input[name="Form.Title"]').fill(`Reispfanne ${n}`);
  await fillRows(page, 'Ingredient', '200 g Reis\n4 dl Wasser');
  await fillRows(page, 'Step', 'Reis in Butter andünsten.\nMit Wasser ablöschen');
  await page.locator('button[name="Form.Action"][value="save"]').click();
  await openSavedRecipe(page, `Reispfanne ${n}`, 30_000);
  const recipe = new URL(page.url()).pathname;

  try {
    await page.context().addCookies([{ name: 'dao-fuer', value: encodeURIComponent(personId), url: page.url() }]);
    await page.goto(recipe);
    await expect(page.locator('ul.ingredients:visible')).not.toContainText('Butter');
    await page.getByTestId('unmarked').filter({ visible: true }).getByRole('button', { name: 'Butter' }).click();
    const reason = page.locator('.why-sheet:popover-open');
    await expect(reason).toContainText('nur in den Schritten');
    await expectNoHorizontalScroll(page);
    await page.keyboard.press('Escape');
    await expect(reason).toHaveCount(0);

    await expect(page.locator('.steps__item:visible').first()).toContainText('Pflanzenöl');
  } finally {
    await page.goto(recipe);
    await page.locator('.more-btn').first().click();
    await afterPost(page, () => page.locator('#recipe-more form[action="/recipes/delete"] button').click());
    await deletePerson(page, personId);
  }
});
