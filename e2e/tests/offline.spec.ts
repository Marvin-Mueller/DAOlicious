import { test, expect } from './fixtures';

// Offline mode (ADR 0017): visited pages open without a connection, and the shopping
// list can be ticked off in the shop and syncs once the phone is back online.

test('Recipe and shopping list work offline, ticks sync when back online', async ({ page, context }, testInfo) => {
  const item = `Offline-Brot ${testInfo.project.name}`;

  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(item);
  await page.locator('form[action="/shopping/own"] button[type=submit]').click();
  const row = page.locator('form[action="/shopping/tick"] button', { hasText: item });
  await expect(row).toHaveAttribute('aria-pressed', 'false');

  // The service worker takes over; from now on visited pages are stored.
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  await page.goto('/recipe/yellow-kartoffelgratin');
  await expect(page.locator('h1')).toBeVisible();
  await page.goto('/shopping');

  await context.setOffline(true);

  await page.goto('/recipe/yellow-kartoffelgratin');
  await expect(page.locator('h1')).toContainText(/gratin/i);
  await expect(page.locator('[data-offline-bar]')).toBeVisible();

  await page.goto('/shopping');
  await row.click();
  await expect(row).toHaveAttribute('aria-pressed', 'true');
  await expect(page.locator('[data-shop-pending]')).toBeVisible();

  // A page never visited falls back to the offline page with the stored recipe.
  await page.goto('/import');
  await expect(page.locator('[data-offline-recipes] a[href="/recipe/yellow-kartoffelgratin"]')).toBeVisible();

  await page.goto('/shopping');
  await expect(row).toHaveAttribute('aria-pressed', 'true'); // still waiting, still ticked
  await context.setOffline(false);
  await expect(page.locator('[data-shop-pending]')).toBeHidden();

  await page.reload();
  await expect(row).toHaveAttribute('aria-pressed', 'true');
  await expect(page.locator('[data-offline-bar]')).toBeHidden();
});

test.describe('With the live stream', () => {
  // Only then does a page report itself to the service worker (js/app.js).
  test.use({ live: true });

  test('After an update the stored offline page is fetched again, the stored recipes stay', async ({ page }) => {
    await page.goto('/shopping');
    await page.evaluate(async () => { await navigator.serviceWorker.ready; });
    await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
    await page.goto('/recipe/yellow-kartoffelgratin');
    const stored = (path: string) => page.evaluate(async p => (await caches.match(p))?.text() ?? '', path);
    await expect.poll(() => stored('/recipe/yellow-kartoffelgratin')).toContain('</html>');
    await expect.poll(() => stored('/offline')).toContain('data-offline-stored');

    // The copy of an earlier version: it names script files that are gone.
    await page.evaluate(async () => {
      const name = (await caches.keys()).find(key => key.startsWith('dao-pages-'))!;
      await (await caches.open(name)).put('/offline', new Response('<p>old page</p>', {
        headers: { 'content-type': 'text/html', 'x-dao-asked': '1', 'x-dao-files': '["/js/bundle.0000000000.js"]' },
      }));
    });
    await page.goto('/shopping');
    await expect.poll(() => stored('/offline')).toContain('data-offline-stored');
    expect(await stored('/recipe/yellow-kartoffelgratin')).toContain('</html>');
  });
});

test.describe('Without the service worker', () => {
  // It would send the sync itself, past the route below.
  test.use({ serviceWorkers: 'block' });

  test('A waiting tick is simply there after a reload, and draws itself only on a tap', async ({ page }, testInfo) => {
    const item = `Offline-Knäckebrot ${testInfo.project.name}`;
    // Every transition on the line counts: mark, box and text.
    await page.addInitScript(name => {
      const moved: string[] = [];
      Object.assign(window, { moved });
      document.addEventListener('transitionrun', e => {
        const line = (e.target as Element).closest('form[action="/shopping/tick"] button');
        if (line?.textContent?.includes(name)) moved.push(e.propertyName);
      }, true);
    }, item);
    const moved = () => page.evaluate(() => (window as unknown as { moved: string[] }).moved);

    await page.goto('/shopping');
    await page.locator('#shop-add-name').fill(item);
    await page.locator('form[action="/shopping/own"] button[type=submit]').click();
    const row = page.locator('form[action="/shopping/tick"] button', { hasText: item });
    await expect(row).toHaveAttribute('aria-pressed', 'false');

    await page.route('**/shopping/sync', () => { /* never answered, so the tick keeps waiting */ });
    await row.click();
    await expect(row).toHaveAttribute('aria-pressed', 'true');
    await expect.poll(moved).toContain('clip-path');

    await page.reload();
    await expect(row).toHaveAttribute('aria-pressed', 'true');
    await expect(row).toHaveAttribute('data-server-done', 'false'); // put back by the script, not sent by the server
    // A transition reports in the frame after the change: two frames later it would be in the list.
    await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))));
    expect(await moved()).toEqual([]);

    await row.click();
    await expect(row).toHaveAttribute('aria-pressed', 'false');
    await expect.poll(moved).toContain('clip-path');
  });
});

test('Own items typed in offline wait on the phone and land on the list once back online', async ({ page, context }, testInfo) => {
  const item = `Offline-Hafermilch ${testInfo.project.name}`;

  await page.goto('/shopping');
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  // Reload under the service worker and let the page settle before the connection drops.
  await page.reload({ waitUntil: 'load' });
  await page.waitForTimeout(500);

  await context.setOffline(true);
  await page.locator('#shop-add-name').fill(item);
  await page.locator('form[action="/shopping/own"] button[type=submit]').click();

  const queued = page.locator('[data-shop-queued] li', { hasText: item });
  await expect(queued).toBeVisible();
  // The empty state (if the list was empty) must not contradict the queued line.
  await expect(page.locator('[data-shop-empty]')).toBeHidden();
  await expect(page.locator('#shop-add-name')).toHaveValue('');
  await expect(page.locator('[data-shop-pending]')).toBeVisible();

  await context.setOffline(false);
  await expect(page.locator('[data-shop-pending]')).toBeHidden();
  const row = page.locator('form[action="/shopping/tick"] button', { hasText: item });
  await expect(row).toHaveCount(1);
  await expect(page.locator('[data-shop-queued]')).toBeHidden();

  // Added exactly once, also after a reload.
  await page.reload();
  await expect(row).toHaveCount(1);
});

test('An own item typed in offline keeps the department picked for it', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');
  const stamp = Date.now();
  const frozen = `Offline-Eiswürfel ${stamp}`; // no guess from recipe names, so only the pick puts it there
  const other = `Offline-Batterien ${stamp}`;

  await page.goto('/shopping');
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  await page.reload({ waitUntil: 'load' });
  await page.waitForTimeout(500);

  await context.setOffline(true);
  const picker = page.getByLabel('Abteilung', { exact: true });
  // Two departments, so the list shows headings once the lines are through.
  for (const [name, department] of [[other, 'other'], [frozen, 'frozen']]) {
    await page.locator('#shop-add-name').fill(name);
    await picker.selectOption(department);
    await page.locator('form[action="/shopping/own"] button[type=submit]').tap();
    await expect(page.locator('[data-shop-queued] li', { hasText: name })).toBeVisible();
    // Back on "Automatic" for the next line, like after adding online.
    await expect(picker).toHaveValue('');
  }

  await context.setOffline(false);
  await expect(page.locator('[data-shop-pending]')).toBeHidden();
  const group = page.locator('.shop-group', { has: page.locator('#shop-dept-frozen') });
  await expect(group.getByText(frozen)).toBeVisible();
  await expect(group.getByText(other)).toHaveCount(0);
});

test('Ticking off online stays quiet: no "not synced yet" hint flashes up', async ({ page }, testInfo) => {
  const item = `Online-Reis ${testInfo.project.name}`;

  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(item);
  await page.locator('form[action="/shopping/own"] button[type=submit]').click();
  const row = page.locator('form[action="/shopping/tick"] button', { hasText: item });
  await expect(row).toHaveAttribute('aria-pressed', 'false');

  // Records whether the hint is ever shown, even for a moment, also across re-renders.
  await page.evaluate(() => {
    const w = window as unknown as { shownPending: boolean };
    w.shownPending = false;
    const check = () => {
      const hint = document.querySelector('[data-shop-pending]') as HTMLElement | null;
      if (hint && !hint.hidden) w.shownPending = true;
    };
    new MutationObserver(check).observe(document.body, { subtree: true, childList: true, attributes: true, attributeFilter: ['hidden'] });
  });

  await row.click();
  await expect(row).toHaveAttribute('aria-pressed', 'true');
  // Through to the server: nothing waits on the device any more.
  await expect.poll(() => page.evaluate(() => localStorage.getItem('dao-outbox'))).toBeNull();
  await page.waitForTimeout(300);
  expect(await page.evaluate(() => (window as unknown as { shownPending: boolean }).shownPending)).toBe(false);

  await page.reload();
  await expect(row).toHaveAttribute('aria-pressed', 'true');
});

test('Ticks made offline keep their time and teach the walk once back online', async ({ page, context }, testInfo) => {
  // ADR 0079: the phone notes when each line was ticked and sends how long ago with the sync.
  const items = ['Walk-Reis', 'Walk-Essig'].map(name => `${name} ${testInfo.project.name}`);
  await page.goto('/shopping');
  for (const item of items) {
    await page.locator('#shop-add-name').fill(item);
    await page.locator('form[action="/shopping/own"] button[type=submit]').click();
    await expect(page.locator('form[action="/shopping/tick"] button', { hasText: item })).toBeVisible();
  }
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });

  await context.setOffline(true);
  for (const item of items) await page.locator('form[action="/shopping/tick"] button', { hasText: item }).click();
  const kept = await page.evaluate(() => JSON.parse(localStorage.getItem('dao-outbox') ?? '[]') as { at: unknown; ago?: string }[]);
  expect(kept).toHaveLength(2);
  expect(kept.every(e => typeof e.at === 'number' && e.ago === 'walkAgo')).toBe(true);

  const sync = page.waitForRequest(r => r.url().endsWith('/shopping/sync') && r.method() === 'POST');
  await context.setOffline(false);
  await page.evaluate(() => window.dispatchEvent(new Event('online')));
  const body = (await sync).postData() ?? '';
  expect(body).toContain('walkKey');
  expect(body).toContain('walkAgo');
  await expect.poll(() => page.evaluate(() => localStorage.getItem('dao-outbox'))).toBeNull();
});
