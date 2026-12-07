import { test, expect } from './fixtures';

// Offline mode (ADR 0017): visited pages open without a connection, and the shopping
// list can be ticked off in the shop and syncs once the phone is back online.

test('Recipe and shopping list work offline, ticks sync when back online', async ({ page, context }, testInfo) => {
  const item = `Offline-Brot ${testInfo.project.name}`;

  await page.goto('/einkauf');
  await page.locator('#shop-add-name').fill(item);
  await page.locator('form[action="/einkauf/eigener"] button[type=submit]').click();
  const row = page.locator('form[action="/einkauf/abhaken"] button', { hasText: item });
  await expect(row).toHaveAttribute('aria-pressed', 'false');

  // The service worker takes over; from now on visited pages are stored.
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  await page.goto('/recipe/yellow-kartoffelgratin');
  await expect(page.locator('h1')).toBeVisible();
  await page.goto('/einkauf');

  await context.setOffline(true);

  await page.goto('/recipe/yellow-kartoffelgratin');
  await expect(page.locator('h1')).toContainText(/gratin/i);
  await expect(page.locator('[data-offline-bar]')).toBeVisible();

  await page.goto('/einkauf');
  await row.click();
  await expect(row).toHaveAttribute('aria-pressed', 'true');
  await expect(page.locator('[data-shop-pending]')).toBeVisible();

  // A page never visited falls back to the offline page with the stored recipe.
  await page.goto('/import');
  await expect(page.locator('[data-offline-recipes] a[href="/recipe/yellow-kartoffelgratin"]')).toBeVisible();

  await page.goto('/einkauf');
  await expect(row).toHaveAttribute('aria-pressed', 'true'); // still waiting, still ticked
  await context.setOffline(false);
  await expect(page.locator('[data-shop-pending]')).toBeHidden();

  await page.reload();
  await expect(row).toHaveAttribute('aria-pressed', 'true');
  await expect(page.locator('[data-offline-bar]')).toBeHidden();
});

test('Own items typed in offline wait on the phone and land on the list once back online', async ({ page, context }, testInfo) => {
  const item = `Offline-Hafermilch ${testInfo.project.name}`;

  await page.goto('/einkauf');
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  // Reload under the service worker and let the page settle before the connection drops.
  await page.reload({ waitUntil: 'load' });
  await page.waitForTimeout(500);

  await context.setOffline(true);
  await page.locator('#shop-add-name').fill(item);
  await page.locator('form[action="/einkauf/eigener"] button[type=submit]').click();

  const queued = page.locator('[data-shop-queued] li', { hasText: item });
  await expect(queued).toBeVisible();
  // The empty state (if the list was empty) must not contradict the queued line.
  await expect(page.locator('[data-shop-empty]')).toBeHidden();
  await expect(page.locator('#shop-add-name')).toHaveValue('');
  await expect(page.locator('[data-shop-pending]')).toBeVisible();

  await context.setOffline(false);
  await expect(page.locator('[data-shop-pending]')).toBeHidden();
  const row = page.locator('form[action="/einkauf/abhaken"] button', { hasText: item });
  await expect(row).toHaveCount(1);
  await expect(page.locator('[data-shop-queued]')).toBeHidden();

  // Added exactly once, also after a reload.
  await page.reload();
  await expect(row).toHaveCount(1);
});
