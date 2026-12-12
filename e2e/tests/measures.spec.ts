import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Metric or US measures per device (ADR 0080, docs/features/recipe-language-and-units.md): the
// control in Settings → "Sprache und Masse"; the recipe page shows stored metric amounts and
// oven temperatures converted, spoons stay.
test.afterEach(async ({ context }) => {
  await context.clearCookies({ name: 'dao-masse' });
});

test('US shows oz and °F on the recipe page, Metrisch brings grams back', async ({ page }) => {
  await page.goto('/profile');
  const row = page.getByTestId('language-row');
  await expect(row).toContainText('Metrisch');
  await row.click();
  const units = page.locator('#sprache').getByRole('navigation', { name: 'Masseinheiten' });
  await units.getByRole('link', { name: 'US' }).click();
  await expect(page).toHaveURL(/\/profile\?sheet=sprache$/);
  await expect(units.getByRole('link', { name: 'US' })).toHaveAttribute('aria-current', 'page');
  await expectNoHorizontalScroll(page);

  await page.goto('/recipe/yellow-kartoffelgratin');
  const potatoes = page.locator('.amount-line').filter({ hasText: 'Kartoffeln' }).first();
  await expect(potatoes.locator('.amount-line__qty')).toHaveText(/ (oz|lb)$/);
  await expect(page.locator('.amount-line').filter({ hasText: 'Butter' }).first().locator('.amount-line__qty')).toHaveText(/EL$/);
  await expect(page.locator('.steps')).toContainText('350 °F');
  await expectNoHorizontalScroll(page);

  await page.goto('/profile');
  await page.getByTestId('language-row').click();
  await units.getByRole('link', { name: 'Metrisch' }).click();
  await expect(units.getByRole('link', { name: 'Metrisch' })).toHaveAttribute('aria-current', 'page');
  await page.goto('/recipe/yellow-kartoffelgratin');
  await expect(potatoes.locator('.amount-line__qty')).toHaveText(/ g$/);
  await expect(page.locator('.steps')).toContainText('180 °C');
});
