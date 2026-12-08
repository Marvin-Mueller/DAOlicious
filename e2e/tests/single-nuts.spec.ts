import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Single tree nuts (wish 10a): under "Weitere" on the person page a person can pick one
// nut instead of all nuts. Read-only: the form is filled in but never saved.
test('A single nut can be picked without ticking all nuts', async ({ page }) => {
  await page.goto('/profile/person/neu');
  const more = page.locator('details.more');
  await more.locator('.more__summary').click();
  await expect(more).toHaveAttribute('open', '');
  await expect(page.getByText('Nur bestimmte Nüsse? Dann nur diese wählen:')).toBeVisible();

  const hazelnut = page.locator('input[name="avoid"][value="Hazelnut"]');
  const allNuts = page.locator('input[name="avoid"][value="TreeNuts"]');
  await expect(page.locator('.more .chip-choices').nth(1).locator('input[name="avoid"]')).toHaveCount(8);
  await page.locator('label.chip', { has: hazelnut }).click();

  await expect(hazelnut).toBeChecked();
  await expect(allNuts).not.toBeChecked();
  await expect(more).toHaveAttribute('open', '');
  await expectNoHorizontalScroll(page);
});
