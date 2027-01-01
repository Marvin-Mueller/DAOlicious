import { test, expect } from './fixtures';

// "Welches Restaurant?" on a kept menu: without any restaurant yet, the "+" next to the choice
// leads to the restaurants page. The demo household has none. Read-only.
test.skip(({ isMobile }) => !isMobile, 'Phone only: menus are read on a phone at the table.');

test('The "+" next to the restaurant choice opens the restaurants page', async ({ page }) => {
  await page.goto('/eating-out/menu?menu=demo-menu');
  const row = page.locator('.menu-restaurant');
  await expect(row.locator('select')).toBeVisible();
  await row.getByRole('link', { name: 'Restaurant hinzufügen' }).click();
  await expect(page).toHaveURL(/\/eating-out\/restaurants$/);
});

test('A menu leads to the allergy card in its own language', async ({ page }) => {
  await page.goto('/eating-out/menu?menu=demo-menu');
  await page.getByTestId('menu-card').click();
  await expect(page).toHaveURL(/\/eating-out\?language=it$/);
  await expect(page.locator('#kitchen-card')).toHaveAttribute('lang', 'it');
});
