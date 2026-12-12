import { test, expect, expectNoHorizontalScroll , savePerson, openPersonSheet } from './fixtures';

// Pollen allergy: a family chip under "Sonstiges" with birch, grass and mugwort as its kinds,
// like nuts and the single nuts. Read-only: the form is filled in but never saved.
test('Pollen allergy offers its kinds and says what it is for', async ({ page }) => {
  await page.goto('/profile/person/neu');
  await openPersonSheet(page, 'allergies');
  const more = page.locator('details.traits__all');
  await more.locator('.more__summary').click();
  await expect(more).toHaveAttribute('open', '');

  const pollen = page.locator('input[name="avoid"][value="PollenFoods"]');
  const birch = page.locator('input[name="avoid"][value="BirchPollenFoods"]');
  await expect(page.locator('[data-trait-hint="PollenFoods"]')).toContainText('Gekocht geht');
  await expect(page.locator('label.chip', { has: birch })).toContainText('Birkenpollen');

  await page.locator('label.chip', { has: birch }).click();
  await expect(birch).toBeChecked();
  await expect(pollen).not.toBeChecked();
  await expect(page.locator('input[name="avoid"][value="GrassPollenFoods"]')).not.toBeChecked();
  await expect(more).toHaveAttribute('open', '');
  await expectNoHorizontalScroll(page);
});

// "Cooked is fine" (ADR 0071): the switch appears under the allergies once a pollen chip is
// ticked, only for that chip, is saved with the person and comes back checked. Phone only;
// the person is deleted again.
test('Settings: cooked food can be marked as fine for birch pollen', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'handy', 'writes the shared demo settings');
  const name = `Birke ${Date.now() % 100000}`;
  await page.goto('/profile/person/neu');
  await page.locator('#name').fill(name);

  const set = page.locator('.cooked-fine');
  const birch = page.locator('#cookedFine-BirchPollenFoods');
  await expect(set).toBeHidden();

  await openPersonSheet(page, 'allergies');
  await page.locator('details.traits__all .more__summary').click();
  await page.locator('label.chip', { has: page.locator('input[name="avoid"][value="BirchPollenFoods"]') }).click();
  await expect(set).toBeVisible();
  await expect(birch).toBeVisible();
  await expect(page.locator('#cookedFine-GrassPollenFoods')).toBeHidden();
  await expectNoHorizontalScroll(page);

  await page.locator('label[for="cookedFine-BirchPollenFoods"]').click();
  await expect(birch).toBeChecked();
  await savePerson(page);
  await expect(page).toHaveURL(/gespeichert=1/);

  await page.locator('a.row[href^="/profile/person/"]', { hasText: name }).click();
  await openPersonSheet(page, 'allergies');
  await expect(page.locator('#cookedFine-BirchPollenFoods')).toBeChecked();

  await page.locator('form[action="/profile/loeschen"] button').click();
  await expect(page).toHaveURL(/\/profile\?geloescht=1/);
  await expect(page.locator('a.row', { hasText: name })).toHaveCount(0);
});
