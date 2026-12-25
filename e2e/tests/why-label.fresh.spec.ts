import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { deletePerson, ownPerson } from './diary-person';

// "Warum?" as on the prototype: the verdict beside the title, a row for everyone eating along
// (also whom the recipe suits), then what is in the recipe for whoever eats along. Fresh household;
// the added people are deleted at the end, because other fresh specs count them.
test('Recipe: "Warum?" names every person, the allergens and the diet', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  const suffix = Date.now() % 100000;
  const robin = `Laktose ${suffix}`;
  const alex = `Alles ${suffix}`;
  const { personId: robinId } = await ownPerson(page, robin, { lactose: 'true' });
  const { personId: alexId } = await ownPerson(page, alex);
  try {
    await page.context().addCookies([{ name: 'dao-fuer', value: encodeURIComponent(`${robinId},${alexId}`), url: info.project.use.baseURL }]);
    await page.goto('/recipe/yellow-kartoffelgratin');

    await page.locator('.verdict-panel__why').click();
    const sheet = page.locator('#why-sheet');
    await expect(sheet).toBeVisible();
    await expect(sheet.getByRole('heading', { name: 'Warum?' })).toBeInViewport();
    const chip = sheet.locator('.settings-sheet__head .verdict--chip');
    await expect(chip).toHaveText('Mit Anpassung');
    await expect(chip).toHaveClass(/verdict--warn/);

    const row = (name: string) => sheet.locator('.fact-label__row', { hasText: name });
    await expect(row(robin).locator('.fact-label__value--warn')).toHaveCount(1);
    await expect(row(alex).locator('.fact-label__value--ok')).toHaveText('Passt');
    // Each ingredient stands once, in the list of changes, not in the person's row too.
    await expect(row(robin).locator('.fact-label__value')).toHaveText('Mit Anpassung');
    await expect(sheet.locator('.adapt-changes')).toContainText('Rahm');
    await expect(sheet.getByTestId('why-allergens')).toContainText('Milcheiweiss');
    // An allergen alone is no verdict: no traffic-light colour.
    await expect(sheet.getByTestId('why-allergens').locator('[class*="value--"]')).toHaveCount(0);
    // Hard cheese can be made with animal rennet, so the gratin is not called vegetarian outright.
    await expect(sheet.getByTestId('why-diet')).toContainText('evtl. tierisches Lab');
    await expect(sheet.getByTestId('why-diet')).not.toContainText('Vegetarisch');
    await expectNoHorizontalScroll(page);

    await sheet.getByRole('button', { name: 'Schliessen' }).click();
    await expect(sheet).toBeHidden();

    // The chip follows the verdict, and meat is named as what it is.
    await page.goto('/recipe/green-haehnchen-reis');
    await page.locator('.verdict-panel__why').click();
    await expect(chip).toHaveText('Passt');
    await expect(chip).toHaveClass(/verdict--ok/);
    await expect(sheet.getByTestId('why-diet')).toContainText('Fleisch');
  } finally {
    await deletePerson(page, robinId);
    await deletePerson(page, alexId);
  }
});
