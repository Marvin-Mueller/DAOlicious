import { test, expect } from './fixtures';

// Recent searches (docs/features/redesign.md): shown under the empty, focused search; a tap searches again.
test('Recent searches come back as chips', async ({ page }) => {
  await page.goto('/recipes');
  const search = page.locator('form[data-filter-form] input[name="q"]');
  await search.click();
  await search.pressSequentially('kartofel', { delay: 30 });
  await expect(page).toHaveURL(/q=kartofel/);
  await search.press('Enter');

  await search.fill('');
  // The emptied field searches again (live search); wait for it to land.
  await expect(page).toHaveURL(/\/recipes$/);
  await search.blur();
  await search.click();
  const recent = page.locator('[data-recent]');
  await expect(recent).toBeVisible();
  await recent.locator('button', { hasText: 'kartofel' }).click();
  await expect(page).toHaveURL(/q=kartofel/);
  await expect(search).toHaveValue('kartofel');
  await expect(recent).toBeHidden();

  // Emptying the field while it keeps focus brings the chips back, also after the list reloads.
  await search.press('Control+A');
  await search.press('Backspace');
  await expect(page).toHaveURL(/\/recipes$/);
  await expect(recent).toBeVisible();
  await expect(recent.locator('button', { hasText: 'kartofel' })).toBeVisible();
});
