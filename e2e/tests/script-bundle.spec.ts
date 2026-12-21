import { test, expect } from './fixtures';

// One script for every page (ScriptBundle, ADR 0023); scripts only one page needs load on
// demand (js/page-scripts.js), and stored pages keep working offline after a deploy.

const loads = (page: import('@playwright/test').Page, name: string) => {
  const urls: string[] = [];
  page.on('request', r => { if (r.url().includes(name)) urls.push(r.url()); });
  return urls;
};

test('The scanner script loads with the shopping list, once, also after an in-app navigation', async ({ page }) => {
  const scanner = loads(page, 'js/pages/scanner');
  const map = loads(page, 'js/pages/market-map');

  await page.goto('/');
  await expect(page.locator('h1').first()).toBeAttached();
  expect(scanner).toEqual([]);

  const shopping = page.locator('a[href="/shopping"]').filter({ visible: true }).first();
  await shopping.click();
  await expect(page.locator('[data-scan-sheet]')).toBeAttached();
  await expect.poll(() => scanner.length).toBe(1);

  await page.locator('a[href="/week"]').filter({ visible: true }).first().click();
  await expect(page).toHaveURL(/\/week/);
  await shopping.click();
  await expect(page.locator('[data-scan-sheet]')).toBeAttached();
  expect(scanner).toHaveLength(1);
  expect(map).toEqual([]);
});

test('Offline, a page stored before a deploy gets the bundles the device holds', async ({ page, context }) => {
  await page.goto('/shopping');
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  await page.reload({ waitUntil: 'load' });

  const stored = () => page.evaluate(async () => {
    const keys = await caches.open('dao-assets-v1').then(c => c.keys());
    return keys.map(k => new URL(k.url).pathname).filter(p => p.includes('/bundle.')).sort();
  });
  const start = (path: string) => page.evaluate(async p => (await (await fetch(p)).text()).slice(0, 40), path);
  await expect.poll(async () => (await stored()).length).toBe(2);
  const before = await stored();

  // Online the server answers the old address, but the device does not keep it.
  expect(await start('/js/bundle.000000000000.js')).toContain('/* js/app.js */');
  expect(await stored()).toEqual(before);

  await context.setOffline(true);
  expect(await start('/js/bundle.000000000000.js')).toContain('/* js/app.js */');
  expect(await start('/css/bundle.000000000000.css')).toContain('/* css/tokens.css */');
});
