import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

// Someone may react to rye alone: its own chip under "Sonstiges" with a hint about coeliac disease,
// and ticking it leaves "Gluten" alone. Read-only: the form is filled in but never saved.
test('Rye is its own choice next to gluten and wheat', async ({ page }) => {
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'allergies');
  const more = page.locator('details.traits__all');
  await more.locator('.more__summary').click();
  await expect(more).toHaveAttribute('open', '');

  const rye = page.locator('input[name="avoid"][value="Rye"]');
  const gluten = page.locator('input[name="avoid"][value="Gluten"]').first();
  await expect(page.locator('[data-trait-hint="Rye"]')).toBeVisible();
  await expect(page.locator('[data-trait-hint="Rye"]')).toContainText('Bei Zöliakie wähle „Gluten“');
  await page.locator('label.chip', { has: rye }).click();

  await expect(rye).toBeChecked();
  await expect(gluten).not.toBeChecked();
  await expect(more).toHaveAttribute('open', '');
  await expectNoHorizontalScroll(page);
});
