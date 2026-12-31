import { test as base, expect, type Locator, type Page } from '@playwright/test';

// Pages loaded ahead (ADR 0089 point 6, docs/plans/instant.md 53f): the tabs and the recipes on
// screen are fetched while the page is idle, a pressed link before the tap is over.
// Plain Playwright and a silent live stream for the same reasons as instant-pages.fresh.spec.ts.
const delayMs = 800;

const test = base.extend<{ saveData: boolean }>({
  saveData: [false, { option: true }],
  context: async ({ context, saveData }, use) => {
    await context.addInitScript(save => {
      class Silent extends EventTarget { readyState = 1; url = location.origin + '/live'; close() { this.readyState = 2; } }
      Object.assign(Silent, { CONNECTING: 0, OPEN: 1, CLOSED: 2 });
      Object.assign(window, { EventSource: Silent });
      Object.defineProperty(navigator, 'connection', { configurable: true, value: { saveData: save } });
    }, saveData);
    await use(context);
  },
});

/** The addresses the service worker has fetched ahead, in order. */
function watch(page: Page): string[] {
  const seen: string[] = [];
  page.context().on('request', r => {
    if (r.serviceWorker() && r.headers()['purpose'] === 'prefetch') {
      const url = new URL(r.url());
      if (url.pathname !== '/offline') seen.push(url.pathname + url.search);
    }
  });
  return seen;
}

/** Waits until the worker is in charge and the fetches of the first pages are over. */
async function start(page: Page, path: string, seen: string[]): Promise<void> {
  await page.goto(path);
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  await calm(page, seen);
}

/**
 * The recipe list, reached as people do: over the start page. On a very first visit that page sets
 * a cookie (News/NewsPreference.cs), and copies made before it no longer count as current.
 */
async function startOnTheList(page: Page, seen: string[]): Promise<void> {
  await start(page, '/', seen);
  await page.goto('/recipes');
  await calm(page, seen);
}

async function calm(page: Page, seen: string[]): Promise<void> {
  for (let before = -1; before !== seen.length;) {
    before = seen.length;
    await page.waitForTimeout(1500);
  }
}

const slowNetwork = (page: Page) => page.context().route('**/*', async route => {
  if (route.request().serviceWorker()) await new Promise(done => setTimeout(done, delayMs));
  await route.continue().catch(() => { /* the test is over */ });
});

/** The milliseconds from the action to the next page on screen. */
async function until(page: Page, action: () => Promise<void>): Promise<number> {
  await page.evaluate(() => {
    const w = window as unknown as { took?: number; Blazor: {
      addEventListener: (e: string, f: () => void) => void; removeEventListener: (e: string, f: () => void) => void } };
    let from = 0;
    w.took = undefined;
    document.addEventListener('click', () => { from = performance.now(); }, { capture: true, once: true });
    const shown = () => { w.Blazor.removeEventListener('enhancedload', shown); w.took = performance.now() - from; };
    w.Blazor.addEventListener('enhancedload', shown);
  });
  await action();
  const took = await page.waitForFunction(() => (window as unknown as { took?: number }).took);
  return await took.jsonValue() as number;
}

/** What the worker asks the server for at this address, in order. */
function asksFor(page: Page, target: string): string[] {
  const asked: string[] = [];
  page.context().on('request', r => { if (r.serviceWorker() && r.url().endsWith(target)) asked.push(r.headers()['purpose'] ?? 'read'); });
  return asked;
}

/** A link on the page to an address nothing has asked for yet. */
async function pressable(page: Page, target: string): Promise<Locator> {
  await page.evaluate(to => {
    const a = document.createElement('a');
    a.href = to;
    a.id = 'pressed';
    a.textContent = 'x';
    document.querySelector('main')!.prepend(a);
  }, target);
  return page.locator('#pressed');
}

test('Loaded ahead: tabs and a recipe never opened before open at once on a slow network', async ({ page }) => {
  const seen = watch(page);
  await startOnTheList(page, seen);
  expect(seen).toEqual(expect.arrayContaining(['/recipes', '/week', '/shopping']));
  expect(new Set(seen).size, 'nothing is fetched twice').toBe(seen.length);
  expect(seen.length).toBeLessThanOrEqual(20);
  const href = seen.find(path => path.startsWith('/recipe/'));
  expect(href, 'a recipe on screen is loaded ahead').toBeTruthy();

  await slowNetwork(page);
  expect(await until(page, () => page.locator('.tabbar a[href="/week"]').click())).toBeLessThan(400);
  await until(page, () => page.locator('.tabbar a[href="/recipes"]').click());
  const link = page.locator(`main a[href="${href}"]`).filter({ visible: true }).first();
  expect(await until(page, () => link.click())).toBeLessThan(400);
  await expect(page).toHaveURL(new RegExp(`${href}$`));
  await expect(page.locator('h1')).toBeVisible();
});

test('Loaded ahead: scrolling through a long list stays under the limit per page', async ({ page }) => {
  const seen = watch(page);
  await start(page, '/recipes', seen);
  for (let i = 0; i < 12; i++) {
    await page.mouse.wheel(0, 700);
    await page.waitForTimeout(600);
  }
  await calm(page, seen);
  expect(seen.length).toBeLessThanOrEqual(20);
});

test.describe('With data saving', () => {
  test.use({ saveData: true });

  test('Loaded ahead: nothing is', async ({ page }) => {
    const seen = watch(page);
    await start(page, '/', seen);
    await page.locator('.tabbar a[href="/week"]').click();
    await expect(page).toHaveURL(/\/week$/);
    await calm(page, seen);
    expect(seen).toEqual([]);
  });
});

test('Loaded ahead: the press starts the fetch and the tap takes its answer', async ({ page }) => {
  const seen = watch(page);
  await start(page, '/week', seen);
  await slowNetwork(page);
  // Not among the tabs, so nothing has asked for it before the press.
  const target = '/week?from=2027-02-01';
  const asked = asksFor(page, target);
  const link = await pressable(page, target);
  await link.dispatchEvent('pointerdown', { isPrimary: true, button: 0, bubbles: true });
  await expect.poll(() => asked).toEqual(['prefetch']);
  await page.waitForTimeout(500);
  expect(await until(page, () => link.dispatchEvent('click'))).toBeLessThan(delayMs - 150);
  // The second request is the check behind the opened page, not the one the person waited for.
  await expect.poll(() => asked).toEqual(['prefetch', 'read']);
});

test('Loaded ahead: a pressed page that follows a running job is not asked for twice in a row', async ({ page }) => {
  const seen = watch(page);
  await start(page, '/week', seen);
  const target = '/week?from=2027-02-08';
  await page.context().route('**/*', async route => {
    if (!route.request().serviceWorker()) return route.continue();
    await new Promise(done => setTimeout(done, delayMs));
    if (!route.request().url().endsWith(target)) return route.continue();
    const answer = await route.fetch();
    const body = (await answer.text()).replace('<main', '<main data-autorefresh="60000"');
    return route.fulfill({ response: answer, body });
  });
  const asked = asksFor(page, target);
  const link = await pressable(page, target);
  await link.dispatchEvent('pointerdown', { isPrimary: true, button: 0, bubbles: true });
  await expect.poll(() => asked).toEqual(['prefetch']);
  // One wait, not the prefetch's and then another one.
  expect(await until(page, () => link.dispatchEvent('click'))).toBeLessThan(delayMs * 1.6);
  expect(asked).toEqual(['prefetch', 'read']);
});

test('Loaded ahead: refreshing the page in place does not start the limit again', async ({ page }) => {
  const seen = watch(page);
  await start(page, '/week', seen);
  // Each press asks for another week; halfway the page refreshes itself, as a running import does.
  const press = (days: number[]) => page.evaluate(list => list.forEach(day => {
    const a = document.createElement('a');
    a.href = `/week?from=2027-03-${String(day).padStart(2, '0')}`;
    document.querySelector('main')!.append(a);
    a.dispatchEvent(new PointerEvent('pointerdown', { isPrimary: true, button: 0, bubbles: true }));
    a.remove();
  }), days);
  const days = Array.from({ length: 30 }, (_, i) => i + 1);
  await press(days.slice(0, 15));
  await calm(page, seen);
  await page.evaluate(() => new Promise<void>(done => {
    const w = window as unknown as { dao: { refresh: () => void }; Blazor: { addEventListener: (e: string, f: () => void) => void } };
    w.Blazor.addEventListener('enhancedload', () => done());
    w.dao.refresh();
  }));
  await press(days.slice(15));
  await calm(page, seen);
  expect(new Set(seen).size, 'the limit is reached and holds').toBe(20);
});

test('Loaded ahead: a recipe opened without a connection counts as read offline', async ({ page }) => {
  const seen = watch(page);
  await startOnTheList(page, seen);
  const href = seen.find(path => path.startsWith('/recipe/'))!;
  await page.context().route('**/*', route => (route.request().serviceWorker() ? route.abort() : route.continue()));

  await until(page, () => page.locator(`main a[href="${href}"]`).filter({ visible: true }).first().click());
  await expect(page).toHaveURL(new RegExp(`${href}$`));
  const title = await page.locator('h1').innerText();
  const inPages = () => page.evaluate(async path => !!await (await caches.open('dao-pages-v2')).match(path), href);
  await expect.poll(inPages).toBe(true);
  const listed = () => page.evaluate(async () => (await (await fetch('/offline/index.json')).json() as { path: string }[]).map(r => r.path));
  await expect.poll(listed).toContain(href);
  // The cooking mode was never opened: the stored recipe stands in.
  await page.goto(`${href}/cook`);
  await expect(page.locator('h1')).toHaveText(title);
});

test('Loaded ahead: without a connection an outdated copy still opens and counts as read', async ({ page }) => {
  const seen = watch(page);
  await startOnTheList(page, seen);
  const href = seen.find(path => path.startsWith('/recipe/'))!;
  await page.context().route('**/*', route => (route.request().serviceWorker() ? route.abort() : route.continue()));
  // Any post makes every stored page outdated, also one that never arrives.
  await page.evaluate(() => fetch('/no-such-page', { method: 'POST' }).catch(() => { /* no connection */ }));

  await page.goto(href);
  await expect(page).toHaveURL(new RegExp(`${href}$`));
  const inPages = () => page.evaluate(async path => !!await (await caches.open('dao-pages-v2')).match(path), href);
  await expect.poll(inPages).toBe(true);
});

test('Loaded ahead: another week offline shows the week that was loaded ahead', async ({ page }) => {
  const seen = watch(page);
  await start(page, '/', seen);
  // The start page also loads the diary ahead, one of its own rows.
  expect(seen).toEqual(expect.arrayContaining(['/recipes', '/week', '/shopping', '/diary']));
  await page.context().route('**/*', route => (route.request().serviceWorker() ? route.abort() : route.continue()));

  await page.goto('/week?from=2027-02-01');
  await expect(page.locator('.tabbar a[href="/week"]')).toHaveAttribute('aria-current', 'page');
  // Read now: it moves out of the store of guesses, under the address it was loaded from.
  await expect.poll(() => page.evaluate(async () => {
    const holds = async (name: string) => !!await (await caches.open(name)).match('/week');
    return [await holds('dao-pages-v2'), await holds('dao-ahead-v1')];
  })).toEqual([true, false]);
});
