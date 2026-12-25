import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

// The LTP allergy is its own chip under "Sonstiges" whose hint names its foods, nuts included. It
// offers neither "cooked is fine" (the proteins withstand heat) nor "traces too" (no label names a
// peach). Read-only: the form is filled in but never saved.
test('LTP allergy is its own choice, without a cooked switch', async ({ page }) => {
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'allergies');
  const more = page.locator('details.traits__all');
  await more.locator('.more__summary').click();
  await expect(more).toHaveAttribute('open', '');

  const ltp = page.locator('input[name="avoid"][value="LtpFoods"]');
  await expect(page.locator('[data-trait-hint="LtpFoods"]')).toContainText('Steinobst');
  await page.locator('label.chip', { has: ltp }).click();

  await expect(ltp).toBeChecked();
  await expect(page.locator('input[name="avoid"][value="PollenFoods"]')).not.toBeChecked();
  await expect(more).toHaveAttribute('open', '');
  await expect(page.locator('#cooked-fine-title')).toBeHidden();
  await expect(page.locator('label[for="tracesToo-LtpFoods"]')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});
