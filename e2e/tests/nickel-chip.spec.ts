import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

// Nickel on the person page (wish 9b): the chip sits in the "Other" group behind "All N"
// (ADR 0029), with a one-line note right under its chips that it is meant for a diagnosed
// nickel allergy. The note follows the chip when searching. Nothing is saved, so the shared
// demo data stays as it is.
test('Settings: the nickel chip sits under "Other" with its note', async ({ page }) => {
  await page.goto('/profile/person/neu');
  await openPersonSheet(page, 'allergies');
  const form = page.locator('form[action="/profile/speichern"]');
  const all = form.locator('details.traits__all');
  const nickel = form.locator('input[name="avoid"][value="Nickel"]');
  const chip = form.locator('label.chip:has(input[name="avoid"][value="Nickel"])');
  const group = all.locator('[data-trait-group]', { hasText: 'Sonstiges' });
  const note = group.locator('[data-trait-hint="Nickel"]');

  await expect(chip).toBeHidden();
  await all.locator('.more__summary').click();
  await expect(chip).toBeVisible();
  await expect(group.locator('label.chip:has(input[value="Nickel"])')).toBeVisible();
  await expect(note).toContainText(/Nickel/i);

  // Searching for another trait of the group hides the nickel chip and its note.
  const search = all.getByRole('searchbox', { name: 'Allergien und mehr durchsuchen' });
  await search.fill('alkohol');
  await expect(chip).toBeHidden();
  await expect(note).toBeHidden();
  await search.fill('nick');
  await expect(chip).toBeVisible();
  await expect(note).toBeVisible();
  await search.fill('');

  await chip.click();
  await expect(nickel).toBeChecked();
  await expectNoHorizontalScroll(page);
  await chip.click();
  await expect(nickel).not.toBeChecked();
});
