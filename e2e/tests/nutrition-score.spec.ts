import { test, expect, expectNoHorizontalScroll , savePerson, openPersonSheet } from './fixtures';

// A person picks which nutrition score the recipe list shows (Nichts · Nutri-Score ·
// Teller). The badge is neutral and sits in the row's meta line. It writes the shared demo
// person, so only the phone project runs it, and it sets the choice back to "Nichts".
test('The person setting picks the score badge in the recipe list', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'handy', 'writes the shared demo settings');

  const choose = async (label: string) => {
    await page.goto('/profile/person/standard');
    await openPersonSheet(page, 'nutrition');
    const group = page.locator('#person-nutrition');
    await group.getByText(label, { exact: true }).click();
    await expect(group.getByRole('radio', { name: label })).toBeChecked();
    await savePerson(page);
    await expect(page).toHaveURL(/\/profile\?saved=1/);
  };

  try {
    await choose('Nutri-Score');
    await page.goto('/recipes?showRed=true');
    const nutri = page.locator('.recipe-list .score-badge[data-score="NutriScore"]');
    await expect(nutri.first()).toBeVisible();
    await expect(nutri.first()).toHaveText(/^Nutri [A-E]/);
    await expectNoHorizontalScroll(page);

    await choose('Teller');
    await page.goto('/recipes?showRed=true');
    const plate = page.locator('.recipe-list .score-badge[data-score="Plate"]');
    await expect(plate.first()).toHaveText(/^Teller [0-3]\/3/);
    await expect(page.locator('.recipe-list .score-badge[data-score="NutriScore"]')).toHaveCount(0);
  } finally {
    await choose('Nichts');
  }
  await page.goto('/recipes');
  await expect(page.locator('.recipe-list .score-badge')).toHaveCount(0);
});
