import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { deletePerson, ownPerson } from './diary-person';

// The adapted list holds only what goes into the dish: what the person leaves out is named in one
// folded line below it, and a tap on the name says why. "Original" keeps every line, without the fold.
test('Recipe: a left-out ingredient stands in the fold under the adapted list', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  const { personId } = await ownPerson(page, `Falte ${Date.now() % 100000}`, { notTolerated: 'Pflanzenöl', householdShown: 'true' });
  try {
    await page.context().addCookies([{ name: 'dao-fuer', value: encodeURIComponent(personId), url: page.url() }]);
    await page.goto('/recipe/green-haehnchen-reis');

    const list = page.locator('ul.ingredients:visible');
    const fold = page.getByTestId('left-out-fold').filter({ visible: true });
    const name = fold.getByRole('button', { name: 'Pflanzenöl' });
    await expect(list).not.toContainText('Pflanzenöl');
    await expect(name).toBeHidden();

    await fold.getByText('Weggelassen').click();
    await expect(name).toBeVisible();
    await expectNoHorizontalScroll(page);

    await name.click();
    const reason = page.locator('.why-sheet:popover-open');
    await expect(reason).toContainText('Pflanzenöl');
    await page.keyboard.press('Escape');
    await expect(reason).toHaveCount(0);

    await page.getByRole('link', { name: 'Original' }).click();
    await expect(page).toHaveURL(/version=original/);
    await expect(list).toContainText('Pflanzenöl');
    await expect(fold).toHaveCount(0);
  } finally {
    await deletePerson(page, personId);
  }
});
