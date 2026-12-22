import { test, expect, expectNoHorizontalScroll } from './fixtures';

// The help page folds its long groups away; the search still finds everything inside them.
test('Help: the groups are folded, the search opens the ones with a match', async ({ page }) => {
  await page.goto('/help');
  for (const id of ['rundgaenge', 'wissen', 'fragen']) {
    await expect(page.locator(`#${id} > .fold`)).not.toHaveAttribute('open', '');
  }

  const search = page.locator('[data-help-search] input');
  await search.fill('Nickel im Essen');
  await expect(page.locator('#wissen a.row', { hasText: 'Nickel im Essen' })).toBeVisible();
  await expect(page.locator('#rundgaenge')).toBeHidden();

  await search.fill('');
  await expect(page.locator('#wissen > .fold')).not.toHaveAttribute('open', '');
  await expect(page.locator('#rundgaenge')).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('News: only the first group of the newest day is open', async ({ page }) => {
  await page.goto('/news');
  await expect(page.locator('.news-day').first().locator('.news-item').first()).toBeVisible();
  await expect(page.locator('.fold[open]')).toHaveCount(0);

  const older = page.locator('.news-day').nth(1);
  await expect(older.locator('.news-item').first()).toBeHidden();
  await older.locator('.fold__summary').click();
  await expect(older.locator('.news-item').first()).toBeVisible();
  await expectNoHorizontalScroll(page);
});
