import { test, expect, expectNoHorizontalScroll, openPersonSheet, closePersonSheet, savePerson } from './fixtures';

// Person page as sheets (wish 49l stage 3, docs/plans/settings-as-sheets.md): every group is a
// row with its saved value; it opens as a sheet inside the one form, a choice there survives
// closing the sheet, and one "Speichern" keeps it. The common allergens and the diets carry a
// small food icon that gives way to the check mark once ticked. Phone only; deleted again.
test('Person page: groups open as sheets and one save keeps the choices', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'writes the shared demo household');
  const name = `Blatt ${Date.now() % 100000}`;
  await page.goto('/profile/person/neu');
  await page.locator('#name').fill(name);
  await expect(page.getByTestId('person-row-allergies')).toContainText('Keine');
  await expect(page.getByTestId('person-row-diet')).toContainText('Alles');

  // Allergies: the egg chip shows its icon, then the check once ticked.
  await openPersonSheet(page, 'allergies');
  const egg = page.locator('#person-allergies label.chip', { has: page.locator('input[name="avoid"][value="Egg"]') });
  await expect(egg.locator('.chip__icon')).toBeVisible();
  await egg.click();
  await expect(egg.locator('input')).toBeChecked();
  await expect(egg.locator('.chip__check')).toBeVisible();
  await expect(egg.locator('.chip__icon')).toBeHidden();
  await expectNoHorizontalScroll(page);
  await closePersonSheet(page);
  // Closed, the choice is still in the form.
  await expect(page.locator('#person-allergies input[name="avoid"][value="Egg"]')).toBeChecked();

  // Diet: another sheet, Escape closes it like the ×.
  await openPersonSheet(page, 'diet');
  await page.locator('#person-diet label.chip', { hasText: 'Vegetarisch' }).click();
  await expect(page.locator('#person-diet input[name="diet"][value="Vegetarian"]')).toBeChecked();
  await page.keyboard.press('Escape');
  await expect(page.locator('#person-diet')).toBeHidden();

  await savePerson(page);
  await expect(page).toHaveURL(/\/profile\?gespeichert=1/);
  await page.locator('a.row[href^="/profile/person/"]', { hasText: name }).click();
  await expect(page.getByTestId('person-row-allergies')).toContainText('Ei');
  await expect(page.getByTestId('person-row-diet')).toContainText('Vegetarisch');

  await page.locator('form[action="/profile/loeschen"] button').click();
  await expect(page.locator('a.row', { hasText: name })).toHaveCount(0);
});

// A tick in a closed sheet is not saved yet: its row says so (typed amounts out of range:
// tolerated-amount.spec.ts). "?blatt=person-own" (a recipe's "Ansehen") opens the own-experience
// sheet. Read-only.
test('Person page: changed rows are marked and ?blatt opens a sheet', async ({ page }) => {
  await page.goto('/profile/person/neu');
  const allergies = page.getByTestId('person-row-allergies');
  await expect(allergies.locator('[data-changed-mark]')).toBeHidden();
  await openPersonSheet(page, 'allergies');
  await page.locator('#person-allergies label.chip', { has: page.locator('input[name="avoid"][value="Egg"]') }).click();
  await closePersonSheet(page);
  await expect(allergies.locator('[data-changed-mark]')).toBeVisible();
  // Ticked off again: nothing left to save.
  await openPersonSheet(page, 'allergies');
  await page.locator('#person-allergies label.chip', { has: page.locator('input[name="avoid"][value="Egg"]') }).click();
  await closePersonSheet(page);
  await expect(allergies.locator('[data-changed-mark]')).toBeHidden();

  await page.goto('/profile/person/neu?blatt=person-own');
  await expect(page.locator('#person-own')).toBeVisible();
});
