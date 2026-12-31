import { afterPost, expect, expectNoHorizontalScroll, test } from './fixtures';
import { played, recordRows } from './list-motion-pantry';

// A household of its own (scripts/e2e.sh) whose last tick is 20 minutes old: the app moved its three
// ticked lines home when it started.
test.use({ baseURL: process.env.E2E_TRIP_URL ?? 'http://localhost:5244' });

test('Shopping: what went home comes back with one tap', async ({ page }) => {
  await recordRows(page);
  await page.goto('/shopping');
  const notice = page.locator('[data-went-home]');
  await expect(notice.getByRole('link', { name: '3 Sachen jetzt zu Hause' })).toBeVisible();
  await expect(page.locator('.shop-done')).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  await afterPost(page, () => notice.getByRole('button', { name: 'Rückgängig' }).tap());

  await expect(notice).toHaveCount(0);
  const done = page.locator('details.shop-done');
  await expect(done).toHaveAttribute('open', '');
  await expect(done.locator('.shop-item--done')).toHaveCount(3);
  // The lines are seen coming back.
  expect((await played(page)).filter(row => row.grew)).toHaveLength(3);

  // Puts them home again, so a second run starts from the same state.
  await page.goto('/history');
  const row = page.locator('[data-history="PutAway"]').first();
  await row.getByRole('button', { name: 'Wiederherstellen' }).click();
  await expect(row).not.toHaveClass(/history__row--undone/);
});
