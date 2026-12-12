import { test, expect, expectNoHorizontalScroll } from './fixtures';

// The switch "Gehört zum Haushalt" on a person page (people, household and access are one
// thing): off moves the person under "Weitere Personen", on brings them back. It writes
// groups.json of the shared demo server, so only the phone project runs it, and it
// leaves the data as it found it (person and household group deleted again).
test('The household switch moves a person between household and others', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'handy', 'writes the shared demo settings');

  await page.goto('/profile/person/neu');
  await page.locator('#name').fill('Kim');
  const household = page.locator('#household');
  await expect(household).toBeChecked(); // a new person belongs to the household
  await page.locator('label[for="household"]').click();
  await expect(household).not.toBeChecked();
  await page.locator('.person-form__footer button').click();
  await expect(page).toHaveURL(/\/profile\?gespeichert=1/);
  await expect(page.locator('#weitere a.row', { hasText: 'Kim' })).toBeVisible();
  await expect(page.locator('[data-testid="household-people"] a.row', { hasText: 'Kim' })).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  // Back into the household from Kim's page.
  await page.locator('#weitere a.row', { hasText: 'Kim' }).click();
  await expect(household).not.toBeChecked();
  await page.locator('label[for="household"]').click();
  await expect(household).toBeChecked();
  await page.locator('.person-form__footer button').click();
  await expect(page).toHaveURL(/\/profile\?gespeichert=1/);
  await expect(page.locator('#leute a.row', { hasText: 'Kim' })).toBeVisible();
  await expect(page.locator('#weitere a.row', { hasText: 'Kim' })).toHaveCount(0);

  // Clean up: Kim, then the household group the switch created (its heading opens it).
  await page.locator('#leute a.row', { hasText: 'Kim' }).click();
  await page.locator('form[action="/profile/loeschen"] button').click();
  await expect(page).toHaveURL(/\/profile\?geloescht=1/);
  await page.locator('#leute .settings__heading a').click();
  await expect(page).toHaveURL(/\/profile\/gruppe\//);
  await page.locator('form[action="/gruppen/loeschen"] button').click();
  await expect(page.locator('#leute .settings__heading a')).toHaveCount(0);
});

test('A failed passkey setup says so on the overview', async ({ page }) => {
  await page.goto('/profile?fehler=passkey');
  await expect(page.locator('.notice[role="alert"]')).toBeVisible();
});

test('"Person hinzufügen" under Weitere Personen starts outside the household', async ({ page }) => {
  await page.goto('/profile');
  await page.locator('#weitere a.settings__add').click();
  await expect(page).toHaveURL(/\/profile\/person\/neu\?haushalt=0/);
  await expect(page.locator('#household')).not.toBeChecked();
});
