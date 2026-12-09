import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Pollen allergy: a family chip under "Sonstiges" with birch, grass and mugwort as its kinds,
// like nuts and the single nuts. Read-only: the form is filled in but never saved.
test('Pollen allergy offers its kinds and says what it is for', async ({ page }) => {
  await page.goto('/profile/person/neu');
  const more = page.locator('details.traits__all');
  await more.locator('.more__summary').click();
  await expect(more).toHaveAttribute('open', '');

  const pollen = page.locator('input[name="avoid"][value="PollenFoods"]');
  const birch = page.locator('input[name="avoid"][value="BirchPollenFoods"]');
  await expect(page.locator('[data-trait-hint="PollenFoods"]')).toContainText('Apfelkuchen');
  await expect(page.locator('label.chip', { has: birch })).toContainText('Birkenpollen');

  await page.locator('label.chip', { has: birch }).click();
  await expect(birch).toBeChecked();
  await expect(pollen).not.toBeChecked();
  await expect(page.locator('input[name="avoid"][value="GrassPollenFoods"]')).not.toBeChecked();
  await expect(more).toHaveAttribute('open', '');
  await expectNoHorizontalScroll(page);
});
