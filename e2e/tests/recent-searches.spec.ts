import { test, expect } from './fixtures';

// Recent searches (redesign R4): shown under the empty, focused search; a tap searches again.
// An empty search result shows the logo instead of a drawing.
test('Recent searches come back as chips, and an empty result shows the logo', async ({ page }) => {
  await page.goto('/');
  const search = page.locator('form[data-filter-form] input[name="q"]');
  await search.click();
  await search.pressSequentially('kartofel', { delay: 30 });
  await expect(page).toHaveURL(/q=kartofel/);
  await search.press('Enter');

  await search.fill('');
  await search.blur();
  await search.click();
  const recent = page.locator('[data-recent]');
  await expect(recent).toBeVisible();
  await recent.locator('button', { hasText: 'kartofel' }).click();
  await expect(page).toHaveURL(/q=kartofel/);
  await expect(search).toHaveValue('kartofel');
  await expect(recent).toBeHidden();

  await page.goto('/?q=zzzzqx');
  await expect(page.locator('.empty .ea-logo')).toBeVisible();
});
