import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

// Single tree nuts: under "Alle N" on the person page a person can pick one
// nut instead of all nuts (indented under "Nüsse", ADR 0029). Read-only: the form is filled in but never saved.
test('A single nut can be picked without ticking all nuts', async ({ page }) => {
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'allergies');
  const more = page.locator('details.traits__all');
  await more.locator('.more__summary').click();
  await expect(more).toHaveAttribute('open', '');
  await expect(page.getByText('Nur bestimmte Nüsse? Dann nur diese wählen:')).toBeVisible();

  const hazelnut = page.locator('input[name="avoid"][value="Hazelnut"]');
  const allNuts = page.locator('input[name="avoid"][value="TreeNuts"]');
  await expect(more.locator('[data-trait-family="TreeNuts"] input[name="avoid"]')).toHaveCount(8);
  await page.locator('label.chip', { has: hazelnut }).click();

  await expect(hazelnut).toBeChecked();
  await expect(allNuts).not.toBeChecked();
  await expect(more).toHaveAttribute('open', '');
  await expectNoHorizontalScroll(page);
});

// Pine nuts are seeds, not tree nuts: their own chip under "Sonstiges" with a hint that
// "Nüsse" does not cover them. Read-only like above.
test('Pine nuts are their own choice next to nuts', async ({ page }) => {
  await page.goto('/profile/person/new');
  // The common "Nüsse" chip points to pine nuts before the panel is opened.
  await openPersonSheet(page, 'allergies');
  await expect(page.locator('[data-trait-hint="TreeNuts"]').first()).toBeVisible();
  const more = page.locator('details.traits__all');
  await more.locator('.more__summary').click();

  const pineNuts = page.locator('input[name="avoid"][value="PineNuts"]');
  const allNuts = page.locator('input[name="avoid"][value="TreeNuts"]');
  await expect(more.locator('[data-trait-family] input[value="PineNuts"]')).toHaveCount(0);
  await expect(page.locator('[data-trait-hint="PineNuts"]')).toBeVisible();
  await page.locator('label.chip', { has: pineNuts }).click();

  await expect(pineNuts).toBeChecked();
  await expect(allNuts).not.toBeChecked();
  await expect(page.locator('[data-trait-hint="PineNuts"]')).toBeVisible();
  // Labels name pine nuts by their own word, so their traces have their own switch.
  await expect(page.locator('label[for="tracesToo-PineNuts"]')).toBeVisible();
  await expect(page.locator('label[for="tracesToo-TreeNuts"]')).toBeHidden();
  await expectNoHorizontalScroll(page);
});
