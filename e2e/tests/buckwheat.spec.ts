import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

// Buckwheat is gluten-free and no EU label allergen: its own chip under "Sonstiges" with a
// hint that labels need not warn about it; picking it leaves gluten alone. Read-only: the form
// is filled in but never saved.
test('Buckwheat is its own choice, apart from gluten', async ({ page }) => {
  await page.goto('/profile/person/new');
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
  // A label can still name it, so "avoid traces too" is offered for it, not for gluten.
  await expect(page.locator('label[for="tracesToo-Buckwheat"]')).toBeVisible();
  await expect(page.locator('label[for="tracesToo-Gluten"]')).toBeHidden();
  await expectNoHorizontalScroll(page);
});
