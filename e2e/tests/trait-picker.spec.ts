import { test, expect, expectNoHorizontalScroll , savePerson, openPersonSheet, closePersonSheet } from './fixtures';

// Allergy picker (wish 10d, ADR 0029): every trait by group behind "Alle N", with a search
// field that filters while typing; chosen traits lead the picker after saving.
test('The search inside "All" filters the allergy chips', async ({ page }) => {
  await page.goto('/profile/person/neu');
  await openPersonSheet(page, 'allergies');
  const all = page.locator('details.traits__all');
  await all.locator('.more__summary').click();
  await expect(all).toHaveAttribute('open', '');

  const search = all.getByRole('searchbox', { name: 'Allergien und mehr durchsuchen' });
  await expect(search).toBeVisible();
  const pistachio = page.locator('label.chip', { has: page.locator('input[name="avoid"][value="Pistachio"]') });
  const gluten = page.locator('label.chip', { has: page.locator('input[name="avoid"][value="Gluten"]') });
  const other = all.locator('[data-trait-group]', { hasText: 'Sonstiges' });

  await search.fill('pistaz');
  await expect(pistachio).toBeVisible();
  await expect(gluten).toBeHidden();
  await expect(other).toBeHidden();

  // Enter must not submit the person form.
  await search.press('Enter');
  await expect(page).toHaveURL(/\/profile\/person\/neu/);

  // Fructose lives in the sugars group, not among the six common chips (ADR 0029).
  await search.fill('fruk');
  await expect(all.locator('[data-trait-group]', { hasText: 'Zucker' })).toBeVisible();
  await expect(page.locator('label.chip', { has: page.locator('input[name="avoid"][value="Fructose"]') })).toBeVisible();

  // A match only above the field (common chip) says so instead of a blank panel.
  await search.fill('milch');
  await expect(all.locator('[data-trait-above]')).toBeVisible();
  await expect(all.locator('[data-trait-none]')).toBeHidden();

  // Closing "All" clears the search: the common chips above come back.
  await search.fill('senf');
  await expect(gluten).toBeHidden();
  await all.locator('.more__summary').click();
  await expect(gluten).toBeVisible();
  await all.locator('.more__summary').click();
  await expect(search).toHaveValue('');

  await search.fill('xyz');
  await expect(all.locator('[data-trait-none]')).toBeVisible();

  await search.fill('');
  await expect(gluten).toBeVisible();
  await expect(other).toBeVisible();
  await expect(all.locator('[data-trait-none]')).toBeHidden();
  await expectNoHorizontalScroll(page);
});

test('A trait ticked deep in the picker leads it after saving', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'handy', 'writes the shared demo settings');

  await page.goto('/profile/person/neu');
  await page.locator('#name').fill('Picker');
  // Outside the household, so no household group is created (nothing else to clean up).
  await page.locator('label[for="household"]').click();
  await openPersonSheet(page, 'allergies');
  await page.locator('details.traits__all .more__summary').click();
  await page.locator('details.traits__all').getByRole('searchbox').fill('sesam');
  await page.locator('label.chip', { has: page.locator('input[name="avoid"][value="Sesame"]') }).click();
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile\?gespeichert=1/);

  await page.locator('#weitere a.row', { hasText: 'Picker' }).click();
  const sesame = page.locator('input[name="avoid"][value="Sesame"]');
  await expect(sesame).toHaveCount(1);
  await expect(page.locator('.traits__chosen input[value="Sesame"]')).toBeChecked();
  await expect(page.locator('details.traits__all')).not.toHaveAttribute('open', '');
  await openPersonSheet(page, 'allergies');
  // While searching, a label without matching chips under it hides with them.
  await page.locator('details.traits__all .more__summary').click();
  await page.locator('details.traits__all').getByRole('searchbox').fill('senf');
  await expect(page.getByText('Ausgewählt', { exact: true })).toBeHidden();

  // Clean up.
  await closePersonSheet(page);
  await page.locator('form[action="/profile/loeschen"] button').click();
  await expect(page).toHaveURL(/\/profile\?geloescht=1/);
});
