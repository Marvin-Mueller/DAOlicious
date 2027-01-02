import { createServer, request, type Server } from 'node:http';
import type { AddressInfo } from 'node:net';
import type { Page } from '@playwright/test';
import { test, expect } from './fixtures';

// One script for every page (ScriptBundle, ADR 0023); scripts only one page needs load on
// demand (js/page-scripts.js), and stored pages keep working offline after a deploy.

const loads = (page: Page, name: string) => {
  const urls: string[] = [];
  page.on('request', r => { if (r.url().includes(name)) urls.push(r.url()); });
  return urls;
};

const bundlesHeld = (page: Page) => page.evaluate(async () => {
  const keys = await caches.open('dao-assets-v1').then(c => c.keys());
  return keys.map(k => new URL(k.url).pathname).filter(p => p.includes('/bundle.')).sort();
});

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

  const stored = () => bundlesHeld(page);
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

// The app behind a small proxy that can answer or hold single paths. Playwright's own routing
// turns the browser's HTTP cache off, which one of these tests is about.
test.describe('Bundles behind a proxy', () => {
  let proxy: Server;
  let origin: string;
  let hold: (path: string) => boolean;
  let holdUntil: (path: string) => Promise<void> | undefined;
  let immutable: string | undefined;

  test.beforeEach(async ({ baseURL }) => {
    hold = () => false;
    holdUntil = () => undefined;
    immutable = undefined;
    const app = new URL(baseURL!);
    proxy = createServer(async (req, res) => {
      const path = req.url ?? '/';
      if (hold(path)) return; // connected, but never answered
      await holdUntil(path);
      if (path === '/favicon.ico') { res.writeHead(204).end(); return; } // asked for on pages without HTML
      const forward = request({ host: app.hostname, port: app.port, path, method: req.method, headers: req.headers }, answer => {
        const headers = { ...answer.headers };
        if (path === immutable) headers['cache-control'] = 'public, max-age=31536000, immutable';
        res.writeHead(answer.statusCode ?? 502, headers);
        answer.pipe(res);
      });
      forward.on('error', () => res.destroy());
      req.pipe(forward);
    });
    await new Promise<void>(resolve => proxy.listen(0, 'localhost', resolve));
    origin = `http://localhost:${(proxy.address() as AddressInfo).port}`;
  });

  test.afterEach(async () => {
    proxy.closeAllConnections();
    await new Promise(resolve => proxy.close(resolve));
  });

  const controlled = async (page: Page) => {
    await page.evaluate(async () => { await navigator.serviceWorker.ready; });
    await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
    await page.reload({ waitUntil: 'load' });
    await expect.poll(async () => (await bundlesHeld(page)).length).toBe(2);
  };

  test('A connection that hangs does not hold back the styles of a page stored before a deploy', async ({ page }) => {
    await page.goto(`${origin}/shopping`);
    await controlled(page);

    hold = path => path.includes('/bundle.');
    const started = Date.now();
    const text = await page.evaluate(async () => (await (await fetch('/css/bundle.000000000000.css')).text()).slice(0, 40));
    expect(text).toContain('/* css/tokens.css */');
    expect(Date.now() - started).toBeLessThan(6000);
  });

  for (const [kind, holdMs] of [['link', 0], ['form', 11_000]] as const) {
    test(`A page that gets no answer says so, and opens once the server is back (${kind})`, async ({ page }) => {
      await page.goto(`${origin}/shopping`);
      await controlled(page);
      const pill = page.locator('[data-reconnect-bar]');
      await expect(pill).toBeHidden();

      const waiting: (() => void)[] = [];
      let silent = true;
      holdUntil = path => (silent && path.startsWith('/shopping/markets') ? new Promise(resolve => waiting.push(resolve)) : undefined);
      await page.evaluate(asForm => {
        const button = document.createElement(asForm ? 'button' : 'a');
        button.textContent = 'markets';
        if (button instanceof HTMLAnchorElement) button.href = '/shopping/markets';
        const form = Object.assign(document.createElement('form'), { action: '/shopping/markets' });
        form.setAttribute('data-enhance', '');
        form.append(button);
        document.querySelector('main')!.prepend(form);
        button.click();
      }, kind === 'form');
      await expect(pill).toBeVisible({ timeout: 8000 });
      await page.waitForTimeout(holdMs); // a busy form reports "failed" after 10 s, but not while the pill shows
      await expect(pill).toBeVisible();
      await expect(page.getByRole('alert')).toHaveCount(0);
      silent = false;
      waiting.forEach(answer => answer());
      await expect(page).toHaveURL(/\/shopping\/markets/);
      await expect(pill).toBeHidden();
    });
  }

  test('A form with a longer limit keeps it when the server restarts', async ({ page }) => {
    await page.goto(`${origin}/shopping`);
    hold = path => path.startsWith('/shopping/markets');
    await page.evaluate(() => {
      const form = Object.assign(document.createElement('form'), { action: '/shopping/markets' });
      form.setAttribute('data-enhance', '');
      form.dataset.busyTimeout = '3000'; // before the service worker's own 'silent' message
      form.append(document.createElement('button'));
      document.querySelector('main')!.prepend(form);
      form.requestSubmit();
      (window as unknown as { dao: { holdBusy: (ms: number) => void } }).dao.holdBusy(200);
    });
    await page.waitForTimeout(1500);
    await expect(page.getByRole('alert')).toHaveCount(0);
    await expect(page.getByRole('alert')).toBeVisible({ timeout: 6000 });
  });

  test('The limit of a finished form does not count for what is busy next', async ({ page }) => {
    await page.goto(`${origin}/shopping`);
    hold = path => path.startsWith('/shopping/markets');
    await page.evaluate(() => {
      const dao = (window as unknown as { dao: { holdBusy: (ms: number) => void } }).dao;
      const form = Object.assign(document.createElement('form'), { action: '/shopping/markets' });
      form.setAttribute('data-enhance', '');
      form.dataset.busyTimeout = '600000';
      form.append(document.createElement('button'));
      document.querySelector('main')!.prepend(form);
      form.requestSubmit();
      window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true })); // ends every busy state
      form.setAttribute('aria-busy', 'true');
      dao.holdBusy(200);
    });
    await expect(page.getByRole('alert')).toBeVisible({ timeout: 3000 });
  });

  test('An older bundle in the browser cache does not replace the newest one', async ({ page }) => {
    const old = '/js/bundle.000000000000.js';
    const fetchOld = () => page.evaluate(async p => (await fetch(p)).headers.get('cache-control'), old);
    // Before the deploy this address was the current one, so the browser cached it for good.
    // /healthz has no service worker yet, so that one will hold only today's bundles.
    immutable = old;
    await page.goto(`${origin}/healthz`);
    expect(await fetchOld()).toContain('immutable');

    immutable = undefined;
    expect(await fetchOld(), 'answered by the browser cache').toContain('immutable');
    await page.goto(`${origin}/shopping`);
    await controlled(page);
    const newest = await bundlesHeld(page);
    expect(newest).not.toContain(old);

    expect(await fetchOld()).toBe('no-cache');
    expect(await bundlesHeld(page)).toEqual(newest);
  });
});

test.describe('Without the service worker', () => {
  test.use({ serviceWorkers: 'block' });

  test('A page script changed by a deploy does not start a second time in the open app', async ({ page }) => {
    const scanner = loads(page, 'js/pages/scanner');
    await page.goto('/shopping');
    await expect.poll(() => scanner.length).toBe(1);
    await page.locator('a[href="/week"]').filter({ visible: true }).first().click();
    await expect(page).toHaveURL(/\/week/);

    await page.route('**/shopping', async route => {
      const answer = await route.fetch();
      const body = (await answer.text()).replace(/js\/pages\/scanner[^"]*\.js/g, 'js/pages/scanner.changed000.js');
      await route.fulfill({ response: answer, body });
    });
    await page.locator('a[href="/shopping"]').filter({ visible: true }).first().click();
    await expect(page.locator('[data-page-script="js/pages/scanner.changed000.js"]')).toBeAttached();
    expect(scanner).toHaveLength(1);
  });

  test('A page script that arrives after its page was left still works on the next one', async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', e => errors.push(e.message));
    let arrive = () => {};
    const held = new Promise<void>(resolve => { arrive = resolve; });
    await page.route('**/js/pages/scanner*.js', async route => { await held; await route.continue(); });
    await page.goto('/shopping', { waitUntil: 'commit' });
    await page.locator('a[href="/week"]').filter({ visible: true }).first().click();
    await expect(page).toHaveURL(/\/week/);
    await expect(page.locator('[data-scan-sheet]')).toHaveCount(0);

    arrive();
    await expect.poll(() => page.evaluate(() => typeof (window as unknown as { dao: { readBarcode?: unknown } }).dao.readBarcode)).toBe('function');
    expect(errors).toEqual([]);
  });
});
