import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

// Mammal meat (alpha-gal): its own chip under "Sonstiges" with a hint that poultry and fish
// are fine and dairy is not marked. Read-only: the form is filled in but never saved.
test('Mammal meat can be avoided on its own', async ({ page }) => {
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'allergies');
  const more = page.locator('details.traits__all');
  await more.locator('.more__summary').click();
  await expect(more).toHaveAttribute('open', '');

  const mammalMeat = page.locator('input[name="avoid"][value="MammalMeat"]');
  const pork = page.locator('input[name="avoid"][value="Pork"]');
  await page.locator('label.chip', { has: mammalMeat }).click();

  await expect(mammalMeat).toBeChecked();
  await expect(pork).not.toBeChecked();
  await expect(page.locator('[data-trait-hint="MammalMeat"]')).toBeVisible();
  await expect(page.locator('[data-trait-hint="MammalMeat"]')).toContainText('Geflügel und Fisch passen');
  await expect(more).toHaveAttribute('open', '');
  await expectNoHorizontalScroll(page);
});
