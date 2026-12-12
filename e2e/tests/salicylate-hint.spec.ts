import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

// Salicylates on the person page (idea from #198): the chip sits in the "Other" group behind
// "All N" (ADR 0029), with one quiet line under its chips that the data is less certain than
// the histamine list. The note follows the chip when searching. Nothing is saved, so the
// shared demo data stays as it is.
test('Settings: the salicylate chip carries its certainty note', async ({ page }) => {
  await page.goto('/profile/person/neu');
  await openPersonSheet(page, 'allergies');
  const form = page.locator('form[action="/profile/speichern"]');
  const all = form.locator('details.traits__all');
  const input = form.locator('input[name="avoid"][value="Salicylates"]');
  const chip = form.locator('label.chip:has(input[name="avoid"][value="Salicylates"])');
  const group = all.locator('[data-trait-group]', { hasText: 'Sonstiges' });
  const note = group.locator('[data-trait-hint="Salicylates"]');

  await all.locator('.more__summary').click();
  await expect(chip).toBeVisible();
  await expect(note).toBeVisible();
  await expect(note).toContainText('weniger gesichert');

  // Searching for another trait of the group hides the chip and its note.
  const search = all.getByRole('searchbox', { name: 'Allergien und mehr durchsuchen' });
  await search.fill('alkohol');
  await expect(chip).toBeHidden();
  await expect(note).toBeHidden();
  await search.fill('salic');
  await expect(chip).toBeVisible();
  await expect(note).toBeVisible();
  await search.fill('');

  await chip.click();
  await expect(input).toBeChecked();
  await expect(note).toBeVisible();
  await expectNoHorizontalScroll(page);
  await chip.click();
  await expect(input).not.toBeChecked();
});
