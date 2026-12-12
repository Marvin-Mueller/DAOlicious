import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

// Buckwheat is gluten-free and no EU label allergen: its own chip under "Sonstiges" with a
// hint that labels never warn about it; picking it leaves gluten alone. Read-only: the form
// is filled in but never saved.
test('Buckwheat is its own choice, apart from gluten', async ({ page }) => {
  await page.goto('/profile/person/neu');
  await openPersonSheet(page, 'allergies');
  const more = page.locator('details.traits__all');
  await more.locator('.more__summary').click();
  await expect(more).toHaveAttribute('open', '');

  const buckwheat = page.locator('input[name="avoid"][value="Buckwheat"]');
  const gluten = page.locator('input[name="avoid"][value="Gluten"]');
  await expect(page.locator('[data-trait-hint="Buckwheat"]')).toBeVisible();
  await page.locator('label.chip', { has: buckwheat }).click();

  await expect(buckwheat).toBeChecked();
  await expect(gluten.first()).not.toBeChecked();
  await expect(more).toHaveAttribute('open', '');
  await expect(page.locator('[data-trait-hint="Buckwheat"]')).toBeVisible();
  await expectNoHorizontalScroll(page);
});
