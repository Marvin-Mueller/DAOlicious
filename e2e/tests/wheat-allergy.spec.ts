import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

// Wheat allergy is not coeliac disease: its own chip under "Sonstiges" with a hint that says
// so, and ticking it leaves "Gluten" alone. Read-only: the form is filled in but never saved.
test('Wheat is its own choice next to gluten', async ({ page }) => {
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'allergies');
  const more = page.locator('details.traits__all');
  await more.locator('.more__summary').click();
  await expect(more).toHaveAttribute('open', '');

  const wheat = page.locator('input[name="avoid"][value="Wheat"]');
  const gluten = page.locator('input[name="avoid"][value="Gluten"]').first();
  await expect(page.locator('[data-trait-hint="Wheat"]')).toBeVisible();
  await expect(page.locator('[data-trait-hint="Wheat"]')).toContainText('Bei Zöliakie wähle „Gluten“');
  await page.locator('label.chip', { has: wheat }).click();

  await expect(wheat).toBeChecked();
  await expect(gluten).not.toBeChecked();
  await expect(more).toHaveAttribute('open', '');
  await expectNoHorizontalScroll(page);
});
