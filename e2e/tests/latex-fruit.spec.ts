import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

// Latex allergy is its own chip under "Sonstiges" whose hint names the four foods it marks. It
// offers neither "cooked is fine" (heat does not help for all four) nor "traces too" (no label
// names banana). Read-only: the form is filled in but never saved.
test('Latex allergy is its own choice, without a cooked switch', async ({ page }) => {
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'allergies');
  const more = page.locator('details.traits__all');
  await more.locator('.more__summary').click();
  await expect(more).toHaveAttribute('open', '');

  const latex = page.locator('input[name="avoid"][value="LatexFruits"]');
  await expect(page.locator('[data-trait-hint="LatexFruits"]')).toContainText('Banane, Avocado, Kiwi');
  await page.locator('label.chip', { has: latex }).click();

  await expect(latex).toBeChecked();
  await expect(page.locator('input[name="avoid"][value="PollenFoods"]')).not.toBeChecked();
  await expect(more).toHaveAttribute('open', '');
  await expect(page.locator('#cooked-fine-title')).toBeHidden();
  await expect(page.locator('label[for="tracesToo-LatexFruits"]')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});
