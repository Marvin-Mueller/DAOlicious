import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Small amounts are fine" (ADR 0028): the switch appears once fructose is ticked, is saved
// with the person and comes back checked. Phone only; the person is deleted again.
test('Settings: small amounts of fructose can be marked as fine', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'handy', 'writes the shared demo settings');
  const name = `Wenig ${Date.now() % 100000}`;
  await page.goto('/profile/person/neu');
  await page.locator('#name').fill(name);

  const set = page.locator('.small-amounts');
  const fructose = page.locator('#smallFine-Fructose');
  await expect(set).toBeHidden();

  // Tapping the chip (under "Alle", group "Zucker") shows the matching switch only, without leaving the page.
  await page.locator('details.traits__all .more__summary').click();
  await page.locator('label.chip', { has: page.locator('input[name="avoid"][value="Fructose"]') }).click();
  await expect(set).toBeVisible();
  await expect(fructose).toBeVisible();
  await expect(page.locator('#smallFine-Sorbitol')).toBeHidden();
  await expectNoHorizontalScroll(page);

  await page.locator('label[for="smallFine-Fructose"]').click();
  await expect(fructose).toBeChecked();
  await page.locator('form[action="/profile/speichern"] .person-form__footer button').click();
  await expect(page).toHaveURL(/gespeichert=1/);

  await page.locator('a.row[href^="/profile/person/"]', { hasText: name }).click();
  await expect(page.locator('#smallFine-Fructose')).toBeChecked();
  await expect(page.locator('#smallFine-Sorbitol')).not.toBeChecked();

  await page.locator('form[action="/profile/loeschen"] button').click();
  await expect(page).toHaveURL(/\/profile\?geloescht=1/);
  await expect(page.locator('a.row', { hasText: name })).toHaveCount(0);
});

// Fructans per serving (wish 8c): "low FODMAP" ticks the fructans group, its switch appears
// with the other FODMAP switches, is saved and comes back checked. Phone only; deleted again.
test('Settings: small amounts of fructans can be marked as fine', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'handy', 'writes the shared demo settings');
  const name = `Fruktan ${Date.now() % 100000}`;
  await page.goto('/profile/person/neu');
  await page.locator('#name').fill(name);

  const fructans = page.locator('#smallFine-Fructans');
  await expect(fructans).toBeHidden();

  await page.locator('label.chip', { has: page.locator('input[name="lowFodmap"]') }).click();
  await expect(fructans).toBeVisible();
  await expect(page.locator('#smallFine-Fructose')).toBeVisible();
  await expectNoHorizontalScroll(page);

  await page.locator('label[for="smallFine-Fructans"]').click();
  await expect(fructans).toBeChecked();
  await page.locator('form[action="/profile/speichern"] .person-form__footer button').click();
  await expect(page).toHaveURL(/gespeichert=1/);

  await page.locator('a.row[href^="/profile/person/"]', { hasText: name }).click();
  await expect(page.locator('#smallFine-Fructans')).toBeChecked();
  await expect(page.locator('#smallFine-Fructose')).not.toBeChecked();

  await page.locator('form[action="/profile/loeschen"] button').click();
  await expect(page).toHaveURL(/\/profile\?geloescht=1/);
  await expect(page.locator('a.row', { hasText: name })).toHaveCount(0);
});
