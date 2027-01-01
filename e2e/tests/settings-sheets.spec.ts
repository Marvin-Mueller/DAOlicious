import { test, expect, expectNoHorizontalScroll } from './fixtures';
import type { Page } from '@playwright/test';

// Settings as one pattern (docs/plans/settings-as-sheets.md): the short settings open
// as sheets from their row; a choice inside comes back with the same sheet open, so the person
// sees the check mark move and can close it with ×.

const isOpen = (page: Page, id: string) =>
  page.evaluate(sheetId => document.getElementById(sheetId)?.matches(':popover-open') ?? false, id);

test.afterEach(async ({ context }) => {
  await context.clearCookies({ name: 'dao-theme' });
  await context.clearCookies({ name: 'dao-lang' });
});

test('Darstellung: the sheet stays open while the look changes', async ({ page }) => {
  await page.goto('/profile');
  const row = page.getByTestId('look-row');
  await expect(row).toContainText('Automatisch');
  await row.click();
  const sheet = page.locator('#darstellung');
  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('heading', { name: 'Darstellung' })).toBeVisible();

  const schemes = sheet.getByRole('navigation', { name: 'Farbschema' });
  await schemes.getByRole('link', { name: 'Dunkel' }).click();
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
  await expect(page).toHaveURL(/\/profile\?sheet=darstellung$/);
  expect(await isOpen(page, 'darstellung')).toBe(true);
  await expect(schemes.getByRole('link', { name: 'Dunkel' })).toHaveAttribute('aria-current', 'page');
  await expectNoHorizontalScroll(page);

  await schemes.getByRole('link', { name: 'Automatisch' }).click();
  await expect(page.locator('html')).not.toHaveAttribute('data-theme', 'dark');
  await sheet.getByRole('button', { name: 'Schliessen' }).click();
  await expect(sheet).toBeHidden();
  await expect(row).toContainText('Automatisch');
});

test('Sprache: a language is chosen in the sheet and marked with a check', async ({ page }) => {
  await page.goto('/profile');
  await page.getByTestId('language-row').click();
  const sheet = page.locator('#sprache');
  await expect(sheet).toBeVisible();

  await sheet.getByRole('link', { name: 'English' }).click();
  await expect(page.locator('html')).toHaveAttribute('lang', 'en');
  expect(await isOpen(page, 'sprache')).toBe(true);
  await expect(sheet.getByRole('link', { name: 'English' })).toHaveAttribute('aria-current', 'true');
  await expect(sheet.locator('[aria-current="true"] .row__check')).toBeVisible();

  await sheet.getByRole('link', { name: /^Automatic/ }).click();
  await expect(page.locator('html')).not.toHaveAttribute('lang', 'en');
  await expect(page.getByTestId('language-row')).toContainText('Automatisch');
});

test('So bewerten wir opens as a sheet with the disclaimer', async ({ page }) => {
  await page.goto('/profile');
  await page.getByTestId('about-row').click();
  const sheet = page.locator('#bewertung-blatt');
  await expect(sheet).toBeVisible();
  await expect(sheet.getByText('Kein medizinisches Versprechen')).toBeVisible();
  // The answers are drawn; the long text waits behind its heading.
  await expect(sheet.locator('.rating-pictures > li')).toHaveCount(4);
  await expect(sheet.getByText('Wir prüfen jede Zutat')).toBeHidden();
  await sheet.getByText('Was wir prüfen').click();
  await expect(sheet.getByText('Wir prüfen jede Zutat')).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(sheet).toBeHidden();
});
