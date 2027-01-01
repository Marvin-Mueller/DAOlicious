import { test as base, expect, type Browser, type Page } from '@playwright/test';
import { afterInstant, tickLine } from './fixtures';

// Stored pages open at once (ADR 0089 point 5, docs/plans/instant.md 53e): a page the device
// holds and that is still current does not wait for the network; one that turns out older
// refreshes itself in place; after an own change the old copy never comes back.
// Plain Playwright, not the fixtures: delaying every request makes the browser skip its view
// transitions, which it logs as an error.
const delayMs = 800;
const recipe = '/recipe/yellow-kartoffelgratin';
const heart = 'form[action="/recipes/favorite"] button';

const test = base.extend({
  // A live stream that never says anything: what refreshes a page here is the fetch behind it.
  context: async ({ context }, use) => {
    await context.addInitScript(() => {
      class Silent extends EventTarget { readyState = 1; url = location.origin + '/live'; close() { this.readyState = 2; } }
      Object.assign(Silent, { CONNECTING: 0, OPEN: 1, CLOSED: 2 });
      Object.assign(window, { EventSource: Silent });
      // No page is loaded ahead: these tests are about pages seen before.
      Object.defineProperty(navigator, 'connection', { configurable: true, value: { saveData: true } });
    });
    await use(context);
  },
});
test.describe.configure({ mode: 'serial' });

/** Opens the page under the service worker, so that it is stored and reported. */
async function start(page: Page, path: string): Promise<void> {
  await page.goto(path);
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  await page.reload();
  await page.waitForTimeout(300);
}

/** What the service worker asks the server for waits; its own answers to the page do not. */
const slowNetwork = (page: Page) => page.context().route('**/*', async route => {
  if (route.request().serviceWorker()) await new Promise(done => setTimeout(done, delayMs));
  await route.continue().catch(() => { /* the test is over */ });
});

/** Goes to a page like a tap on a link does; the milliseconds until it is on screen. */
async function open(page: Page, path: string): Promise<number> {
  // Right after a full load the scripts may not have run yet.
  await page.waitForFunction(() => 'Blazor' in window);
  return page.evaluate(to => new Promise<number>(done => {
    const { Blazor } = window as unknown as { Blazor: {
      navigateTo: (p: string) => void; addEventListener: (e: string, f: () => void) => void; removeEventListener: (e: string, f: () => void) => void } };
    const from = performance.now();
    const shown = () => { Blazor.removeEventListener('enhancedload', shown); done(performance.now() - from); };
    Blazor.addEventListener('enhancedload', shown);
    Blazor.navigateTo(to);
  }), path);
}

const stamp = (page: Page) => page.locator('[data-live]').getAttribute('data-live-version');

async function heartElsewhere(browser: Browser, use: object): Promise<void> {
  const context = await browser.newContext(use);
  const other = await context.newPage();
  await other.goto(recipe);
  await afterInstant(other, () => other.locator(heart).click());
  await context.close();
}

test('Stored pages: a tab seen before opens at once on a slow network, a new one waits', async ({ page }) => {
  await start(page, '/week');
  await open(page, '/diary');
  await slowNetwork(page);

  expect(await open(page, '/week')).toBeLessThan(400);
  await expect(page.locator('h1')).toBeVisible();
  expect(await open(page, '/diary')).toBeLessThan(400);
  expect(await open(page, '/shopping')).toBeGreaterThan(delayMs - 50);
});

test('Stored pages: an older copy shows first, then refreshes itself in place', async ({ page, browser }, info) => {
  await start(page, recipe);
  await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'false');
  await open(page, '/week');
  await heartElsewhere(browser, info.project.use);
  await page.waitForTimeout(3000); // a copy younger than this is not fetched again
  await slowNetwork(page);

  expect(await open(page, recipe)).toBeLessThan(400);
  await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'true', { timeout: 10_000 });

  // What the refresh brought is now the stored copy, for a full load as well.
  await page.goto(recipe);
  await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'true');
  await heartElsewhere(browser, info.project.use);
});

test('Stored pages: after an own change the old copy does not come back', async ({ page }) => {
  await start(page, recipe);
  await open(page, '/week');
  await open(page, recipe);
  const pressed = page.locator(heart);
  const before = await pressed.getAttribute('aria-pressed');
  const after = before === 'true' ? 'false' : 'true';

  // A post without script: the browser follows the redirect itself.
  await page.evaluate(sel => { (document.querySelector(sel) as HTMLButtonElement).form!.submit(); }, heart);
  await expect(pressed).toHaveAttribute('aria-pressed', after);
  await open(page, '/week');
  await open(page, recipe);
  expect(await pressed.getAttribute('aria-pressed')).toBe(after);

  await afterInstant(page, () => pressed.click());
  await open(page, '/week');
  await open(page, recipe);
  expect(await pressed.getAttribute('aria-pressed')).toBe(before);
});

test('Stored pages: other people or another look never show the page made for the old ones', async ({ page }) => {
  await start(page, '/');
  const old = await stamp(page);
  await open(page, '/week');
  await open(page, '/for/choose?guests=plus&returnUrl=/week');
  await open(page, '/');
  expect(await stamp(page)).not.toBe(old);

  await open(page, '/profile/language');
  await open(page, '/language?code=en&returnUrl=/profile/language');
  await open(page, '/');
  expect(await page.locator('#dao-texts').getAttribute('data-lang')).toBe('en');
});

test('Stored pages: a tab change patches the page, also from a copy of a full load', async ({ page }) => {
  await start(page, '/week');
  await page.goto('/shopping');
  await page.evaluate(() => { (window as unknown as { kept: boolean }).kept = true; });

  await open(page, '/week');
  expect(await page.evaluate(() => (window as unknown as { kept?: boolean }).kept)).toBe(true);
});

/** Changes a stored copy, as if it were from another time. */
const age = (page: Page, path: string, headers: Record<string, string>, html: [string | RegExp, string] = ['', '']) => page.evaluate(async ([p, set, [from, to]]) => {
  const cache = await caches.open('dao-pages-v2');
  const copy = (await cache.match(p))!;
  const all = new Headers(copy.headers);
  for (const [name, value] of Object.entries(set)) all.set(name, value);
  await cache.put(p, new Response((await copy.text()).replace(from, to), { headers: all }));
}, [path, headers, html] as const);

/** Makes a stored copy one from before a deploy: it names a script file of that time, which is still stored. */
const beforeDeploy = async (page: Page, path: string, headers: Record<string, string> = {}, html?: [string, string]) => {
  const old = 'js/bundle.0123456789abcdef.js';
  await page.evaluate(async to => {
    const current = [...document.scripts].find(el => /js\/bundle\./.test(el.src))!.src;
    await (await caches.open('dao-assets-v1')).put('/' + to, await fetch(current));
  }, old);
  await age(page, path, { ...headers, 'x-dao-files': JSON.stringify([old]) }, html);
  await age(page, path, {}, [/js\/bundle\.[0-9a-f]+\.js/, old]);
};

const askedAt = (page: Page, path: string) => page.evaluate(async p =>
  Number((await (await caches.open('dao-pages-v2')).match(p))?.headers.get('x-dao-asked')), path);

test('Stored pages: a copy from yesterday and the kitchen card wait for the server', async ({ page }) => {
  await start(page, '/week');
  await open(page, '/eating-out');
  await open(page, '/diary');
  await age(page, '/week', { 'x-dao-until': String(Date.now() - 1000) });
  await slowNetwork(page);

  expect(await open(page, '/week')).toBeGreaterThan(delayMs - 50);
  expect(await open(page, '/eating-out')).toBeGreaterThan(delayMs - 50);
  expect(await open(page, '/diary')).toBeLessThan(400);
});

test('Stored pages: what changed without a new stamp is corrected as well, once', async ({ page }) => {
  await start(page, '/week');
  await open(page, '/diary');
  const title = (await page.locator('h1').textContent())!.trim();
  await open(page, '/week');
  await expect.poll(() => askedAt(page, '/diary')).toBeGreaterThan(0);
  await age(page, '/diary', { 'x-dao-asked': String(Date.now() - 5000) }, [`>${title}</h1>`, '>Old news</h1>']);
  await page.evaluate(() => {
    const w = window as unknown as { loads: number; Blazor: { addEventListener: (e: string, f: () => void) => void } };
    w.loads = 0;
    w.Blazor.addEventListener('enhancedload', () => { w.loads++; });
  });
  await slowNetwork(page);

  await open(page, '/diary');
  await expect(page.locator('h1')).toHaveText('Old news');
  await expect(page.locator('h1')).toHaveText(title);
  await page.waitForTimeout(2 * delayMs);
  expect(await page.evaluate(() => (window as unknown as { loads: number }).loads)).toBe(2);
});

test('Stored pages: every stored page looks the same when asked twice, so none refreshes for nothing', async ({ page }) => {
  await start(page, '/week');
  const paths = ['/', '/recipes', recipe, '/shopping', '/week', '/diary', '/profile', '/help', '/roadmap', '/eating-out/restaurants', '/eating-out/menu'];
  for (const path of paths) await open(page, path); // hints that show only once are gone after this
  for (const path of paths) {
    await open(page, path);
    await page.waitForTimeout(200);
    await open(page, path === '/' ? '/week' : '/');
    if (!await askedAt(page, path)) continue; // follows a running job
    await age(page, path, { 'x-dao-asked': String(Date.now() - 3500) });
    const loads = page.evaluate(() => new Promise<number>(done => {
      let n = 0;
      const { Blazor } = window as unknown as { Blazor: { addEventListener: (e: string, f: () => void) => void } };
      Blazor.addEventListener('enhancedload', () => { n++; });
      setTimeout(() => done(n), 1500);
    }));
    await open(page, path);
    expect(await loads, path).toBe(1);
  }
});

test('Stored pages: the time in the diary is that of opening, not of the stored copy', async ({ page }) => {
  await page.clock.install();
  await start(page, '/diary');
  const field = page.locator('#diary-meal-at');
  const made = Date.parse(await field.inputValue() + 'Z');
  await page.clock.fastForward('05:00:00');
  await page.locator('[popovertarget="diary-meal"]').first().click();
  await expect.poll(async () => Date.parse(await field.inputValue() + 'Z') - made).toBeGreaterThanOrEqual(5 * 3600_000);
  expect(await field.evaluate(el => (el as HTMLInputElement).validity.valid)).toBe(true);

  // Opened again and again on the same page, it does not fall behind.
  const shown = await field.evaluate(el => ({ value: (el as HTMLInputElement).value, now: Number((el as HTMLElement).dataset.now) }));
  for (let i = 0; i < 6; i++) {
    await page.locator('#diary-meal [popovertargetaction="hide"]').click();
    await page.clock.fastForward(119_000);
    await page.locator('[popovertarget="diary-meal"]').first().click();
  }
  await expect.poll(() => field.evaluate((el, from) => {
    const input = el as HTMLInputElement;
    const minutes = (Date.parse(input.value + 'Z') - Date.parse(from.value + 'Z')) / 60_000;
    return Math.floor(Date.now() / 60_000) - Math.floor(from.now / 60_000) - minutes;
  }, shown)).toBeLessThanOrEqual(1); // 1: the minute changed since the sheet opened
  expect(await field.evaluate(el => (el as HTMLInputElement).validity.valid)).toBe(true);

  // A time someone picked stays.
  await field.fill(new Date(made).toISOString().slice(0, 16));
  await page.clock.fastForward('00:10:00');
  await page.locator('#diary-meal [popovertargetaction="hide"]').click();
  await page.locator('[popovertarget="diary-meal"]').first().click();
  expect(Date.parse(await field.inputValue() + 'Z')).toBe(made);
});

test('Stored pages: a check still running at sign-out puts nothing back', async ({ page }) => {
  await start(page, '/week');
  await open(page, '/shopping');
  const old = Date.now() - 5000;
  await age(page, '/week', { 'x-dao-asked': String(old) });
  await page.context().route('**/week', async route => {
    await new Promise(done => setTimeout(done, 1500));
    await route.continue().catch(() => { /* the test is over */ });
  });
  await open(page, '/week');
  // Without the form key the server refuses, so the store stays as it is and shows what the check does.
  await page.evaluate(() => fetch('/account/sign-out', { method: 'POST', body: new URLSearchParams({ x: '1' }) }));
  await page.waitForTimeout(2500);
  expect(await askedAt(page, '/week')).toBe(old);
});

test('Stored pages: a full load waits for the server when files of the copy are gone', async ({ page }) => {
  await start(page, '/week');
  await page.goto('/shopping');
  await age(page, '/week', {}, ['</h1>', ' from the store</h1>']);
  // No delayed network here: Playwright's routes make a full load count as a reload.
  const load = async () => (await page.goto('/week'))!.text();
  expect(await load()).toContain('from the store');

  await page.goto('/shopping');
  await age(page, '/week', {}, ['</h1>', ' from the store</h1>']);
  await page.evaluate(async () => {
    const cache = await caches.open('dao-assets-v1');
    for (const key of await cache.keys()) if (/\/bundle\.[^/]*js$/.test(new URL(key.url).pathname)) await cache.delete(key);
  });
  expect(await load()).not.toContain('from the store');
});

/** Opens the app anew at this path: a full load with no other window of ours on screen. */
async function reopen(page: Page, path: string): Promise<{ app: Page; html: string }> {
  const app = await page.context().newPage();
  await page.close();
  return { app, html: await (await app.goto(path))!.text() };
}
const yesterday = () => ({ 'x-dao-until': String(Date.now() - 1000) });
const marked: [string, string] = ['</h1>', ' from the store</h1>'];

test('Opening the app: a stored page from yesterday shows at once, then the fresh one', async ({ page }) => {
  await start(page, recipe);
  await page.goto('/shopping');
  await age(page, recipe, yesterday(), marked);
  const { app, html } = await reopen(page, recipe);
  expect(html).toContain('from the store');
  // "Today" on this copy is yesterday: nothing is stored for it until the fresh page is there.
  expect(html).toContain(' disabled data-day-bound');
  await expect(app.locator('h1')).not.toContainText('from the store', { timeout: 10_000 });
  await expect(app.locator('main [data-day-bound]').first()).toHaveJSProperty('disabled', false);

  // Also when nothing else on the page differs, the buttons come back.
  await app.goto('/shopping');
  await age(app, recipe, yesterday());
  const same = await reopen(app, recipe);
  expect(same.html).toContain(' disabled data-day-bound');
  await expect(same.app.locator('main [data-day-bound]').first()).toHaveJSProperty('disabled', false);

  // A full load while a window is open is no opening: a copy from yesterday waits for the server.
  await same.app.goto('/shopping');
  await age(same.app, recipe, yesterday(), marked);
  const second = await same.app.context().newPage();
  expect(await (await second.goto(recipe))!.text()).not.toContain('from the store');
});

test('Opening the app: "Gut" on a start page from yesterday waits for today', async ({ page }) => {
  await start(page, '/');
  await page.goto('/shopping');
  await age(page, '/', yesterday(), marked);
  const { app, html } = await reopen(page, '/');
  expect(html).toContain('from the store');
  expect(html).toMatch(/<button disabled data-day-bound[^>]*>Gut</);
  await expect(app.locator('h1')).not.toContainText('from the store', { timeout: 10_000 });
  await expect(app.locator('.diary-today').getByRole('button', { name: 'Gut', exact: true })).toBeEnabled();
});

for (const [what, headers] of Object.entries({
  'older than a week': () => ({ ...yesterday(), 'x-dao-asked': String(Date.now() - 8 * 24 * 3600 * 1000) }),
  'of a running job': () => ({ ...yesterday(), 'x-dao-polls': '1' }),
  'in another look': () => ({ ...yesterday(), 'x-dao-look': 'other' }),
  'from before the last own post': () => ({ 'x-dao-asked': '1' }),
})) {
  test(`Opening the app: a copy ${what} waits for the server`, async ({ page }) => {
    await start(page, '/week');
    await page.goto('/shopping');
    if (what.includes('own post')) await page.evaluate(() => fetch('/none', { method: 'POST', body: new URLSearchParams({ x: '1' }) }));
    await age(page, '/week', headers(), marked);
    expect((await reopen(page, '/week')).html).not.toContain('from the store');
  });
}

test('Opening the app: a copy for guests of a day that is over waits for the server', async ({ page, baseURL }) => {
  await page.context().addCookies([{ name: 'dao-gaeste', value: '2', url: baseURL! }]);
  await start(page, '/week');
  await page.goto('/shopping');
  await age(page, '/week', {}, marked);
  const today = await reopen(page, '/week');
  expect(today.html).toContain('from the store');

  await today.app.goto('/shopping');
  await age(today.app, '/week', yesterday(), marked);
  await page.context().clearCookies({ name: 'dao-gaeste' });
  expect((await reopen(today.app, '/week')).html).not.toContain('from the store');
});

test('Opening the app: the start page opens at once also after an own tap elsewhere', async ({ page }) => {
  await start(page, '/');
  await page.goto(recipe);
  const before = Date.now();
  await afterInstant(page, () => page.locator(heart).click());
  await expect.poll(() => askedAt(page, '/')).toBeGreaterThan(before);
  await age(page, '/', {}, marked);
  const { app, html } = await reopen(page, '/');
  expect(html).toContain('from the store');
  await app.goto(recipe);
  await afterInstant(app, () => app.locator(heart).click()); // as it was
});

test('Opening the app: a page from before a deploy is loaded in full once the new files are there', async ({ page }) => {
  await start(page, '/week');
  await page.goto('/shopping');
  await beforeDeploy(page, '/week', yesterday(), marked);
  const app = await page.context().newPage();
  await page.close();
  const opened = (await app.goto('/week', { waitUntil: 'commit' }))!;
  expect(opened.fromServiceWorker()).toBe(true);
  await expect.poll(() => app.evaluate(() => (performance.getEntriesByType('navigation')[0] as PerformanceNavigationTiming).type)
    .catch(() => 'loading')).toBe('reload');
  await expect(app.locator('h1')).not.toContainText('from the store');
});

test('Stored pages: after a deploy a tab change to an older copy refreshes in place when the scripts running are the new ones', async ({ page }) => {
  await start(page, '/week');
  await open(page, '/shopping');
  await beforeDeploy(page, '/week', { 'x-dao-asked': String(Date.now() - 5000) }, marked);
  await page.evaluate(() => { (window as unknown as { same: boolean }).same = true; });
  await slowNetwork(page);
  expect(await open(page, '/week')).toBeLessThan(400);
  await expect(page.locator('h1')).toContainText('from the store');
  await expect(page.locator('h1')).not.toContainText('from the store', { timeout: 10_000 });
  await page.waitForTimeout(1500); // a full load would wait up to a second
  expect(await page.evaluate(() => (window as unknown as { same?: boolean }).same)).toBe(true);
});

test('Opening the app: a sheet tapped before the check answers opens after the full load of a deploy', async ({ page }) => {
  await start(page, recipe);
  await page.goto('/shopping');
  await beforeDeploy(page, recipe);
  await slowChecks(page, recipe, 1500);
  const { app } = await reopen(page, recipe);
  await app.evaluate(() => { (window as unknown as { old: boolean }).old = true; });
  await app.locator('[popovertarget="note-sheet"]').first().evaluate(el => (el as HTMLElement).click());
  await expect.poll(() => app.evaluate(() => (window as unknown as { old?: boolean }).old ?? false).catch(() => true), { timeout: 10_000 }).toBe(false);
  await expect(app.locator('#note-sheet')).toBeVisible();

  // For that one load only.
  await app.reload();
  await app.waitForTimeout(500);
  await expect(app.locator('#note-sheet')).toBeHidden();
});

/** The worker answers pages at this path late (or never); in the worker, because routes make a full load count as a reload. */
const slowChecks = (page: Page, path: string, ms: number) => page.context().serviceWorkers()[0].evaluate(([p, wait]) => {
  const real = self.fetch.bind(self);
  self.fetch = async (...args) => {
    if (new URL(new Request(...args).url).pathname === p) {
      if (wait === 0) throw new TypeError('offline');
      await new Promise(done => setTimeout(done, wait as number));
    }
    return real(...args);
  };
}, [path, ms] as const);

test('Opening the app: after a deploy a tab change before the check answers does not lose the full load', async ({ page }) => {
  await start(page, '/diary');
  await page.goto('/week');
  await page.goto('/shopping');
  await beforeDeploy(page, '/week', yesterday());
  await slowChecks(page, '/week', 2000);
  const { app } = await reopen(page, '/week');
  await app.evaluate(() => { (window as unknown as { old: boolean }).old = true; });
  await open(app, '/diary');
  await expect.poll(() => app.evaluate(() => (window as unknown as { old?: boolean }).old ?? false).catch(() => true), { timeout: 10_000 }).toBe(false);
  expect(new URL(app.url()).pathname).toBe('/diary');
});

test('Opening the app: a complaint on a copy of yesterday does not carry its day marks to today', async ({ page }) => {
  await start(page, '/diary');
  await page.goto('/shopping');
  const mark = 'name="factor" value="Alcohol"';
  expect(await storedText(page, '/diary')).toContain(mark);
  await age(page, '/diary', yesterday(), [new RegExp(mark, 'g'), `checked ${mark}`]);
  await slowChecks(page, '/diary', 1500);
  const { app, html } = await reopen(page, '/diary');
  expect(html).toContain(`checked ${mark}`);

  // The tap waits for the page of today and then opens the sheet there, ready to be sent.
  await app.locator('.diary-today [popovertarget="diary-complaint"]').click();
  const sheet = app.locator('#diary-complaint');
  expect(await sheet.evaluate(el => el.matches(':popover-open'))).toBe(false);
  await expect(sheet).toBeVisible();
  await expect(sheet.locator('input[value="Alcohol"]')).not.toBeChecked();
  await expect(sheet.locator('[data-day-bound]')).toBeEnabled();
});

// With the stamp unchanged as well: the device heard of nothing while the app was closed.
for (const [what, headers] of Object.entries({ 'an older stamp': { 'x-dao-stamp': 'older' }, 'the stamp last heard': {} as Record<string, string> })) {
test(`Opening the app: on a copy with ${what} a sheet waits for the check, so it neither sends old values nor ends in a dead button`, async ({ page }) => {
  await start(page, recipe);
  await page.goto('/shopping');
  // Not a day old, but someone else may have changed the note since.
  await age(page, recipe, headers, ['id="note-sheet-title"', 'id="note-sheet-title" data-old']);
  await slowChecks(page, recipe, 1500);
  const { app, html } = await reopen(page, recipe);
  expect(html).toContain('data-opening="unchecked"');
  await app.locator('[popovertarget="note-sheet"]').first().evaluate(el => (el as HTMLElement).click());
  await expect(app.locator('#note-sheet')).toBeHidden();
  // The tap shows that it was noticed, on a button that is in sight.
  await expect(app.locator('[data-tap-kept][aria-busy="true"]')).toBeVisible();
  await expect(app.locator('html')).toHaveClass(/dao-pending/);
  await expect(app.locator('#note-sheet')).toBeVisible();
  await expect(app.locator('[data-tap-kept], [aria-busy="true"]')).toHaveCount(0);
  await expect(app.locator('html')).not.toHaveClass(/dao-pending/);
  await expect(app.locator('[data-opening]')).toHaveCount(0);
  await expect(app.locator('#note-sheet [data-old]')).toHaveCount(0);

  // Without an answer the stored page is all there is: the sheet opens.
  await app.goto('/shopping');
  await age(app, recipe, headers);
  await slowChecks(app, recipe, 0);
  const alone = await reopen(app, recipe);
  await alone.app.locator('[popovertarget="note-sheet"]').first().evaluate(el => (el as HTMLElement).click());
  await expect(alone.app.locator('#note-sheet')).toBeVisible();
});
}

test('Opening the app: settings and copies from before this rule wait for the server', async ({ page }) => {
  await start(page, '/profile/areas');
  await page.goto('/week');
  await page.goto('/shopping');
  await age(page, '/profile/areas', { 'x-dao-stamp': 'older' }, marked);
  await age(page, '/week', { 'x-dao-stamp': 'older' }, marked);
  await page.evaluate(async () => {
    const cache = await caches.open('dao-pages-v2');
    const copy = (await cache.match('/week'))!;
    const headers = new Headers(copy.headers);
    headers.delete('x-dao-day-choice');
    await cache.put('/week', new Response(await copy.text(), { headers }));
  });
  const { app, html } = await reopen(page, '/profile/areas');
  expect(html).not.toContain('from the store');
  await app.goto('/shopping');
  expect((await reopen(app, '/week')).html).not.toContain('from the store');
});

test('Opening the app: the check behind the page waits for a server that restarts', async ({ page }) => {
  await start(page, '/week');
  await page.goto('/shopping');
  await age(page, '/week', yesterday(), marked);
  // In the worker, because Playwright's routes make a full load count as a reload.
  await page.context().serviceWorkers()[0].evaluate(() => {
    const real = self.fetch.bind(self);
    let refused = 0;
    self.fetch = (...args) => (new Request(...args).url.endsWith('/week') && refused++ === 0
      ? Promise.resolve(new Response('', { status: 503 })) : real(...args));
  });
  const { app, html } = await reopen(page, '/week');
  expect(html).toContain('from the store');
  await expect(app.locator('h1')).not.toContainText('from the store', { timeout: 10_000 });
});

/** Holds back what the service worker asks for at this path: the first request, the second, … */
const delayInTurn = async (page: Page, path: string, delays: number[]) => page.context().route(`**${path}`, async route => {
  const wait = route.request().serviceWorker() ? delays.shift() ?? 0 : 0;
  await new Promise(done => setTimeout(done, wait));
  await route.continue().catch(() => { /* the test is over */ });
});

const storedText = (page: Page, path: string) => page.evaluate(async p => (await (await caches.open('dao-pages-v2')).match(p))!.text(), path);

test('Stored pages: an answer that comes after the old copy was shown is still stored', async ({ page }) => {
  await start(page, '/shopping');
  await open(page, '/week');
  await age(page, '/shopping', { 'x-dao-stamp': 'older', 'x-dao-asked': '1000' }, ['</h1>', ' from the store</h1>']);
  await delayInTurn(page, '/shopping', [8000]);

  expect(await open(page, '/shopping')).toBeLessThan(7500);
  await expect(page.locator('h1')).toContainText('from the store');
  await expect.poll(() => askedAt(page, '/shopping'), { timeout: 10_000 }).toBeGreaterThan(1000);
  expect(await storedText(page, '/shopping')).not.toContain('from the store');
});

test('Stored pages: a slow check from before a tap neither undoes it nor replaces the newer copy', async ({ page }) => {
  test.slow();
  await start(page, recipe);
  await open(page, '/week');
  await age(page, recipe, { 'x-dao-asked': String(Date.now() - 5000) });
  const pressed = page.locator(heart);
  // The check behind the stored page, the page after the tap (longer than the worker waits before
  // it shows a stored copy), then a check that a later page overtakes.
  await delayInTurn(page, recipe, [1500, 7500, 2500]);

  await open(page, recipe);
  const before = await pressed.getAttribute('aria-pressed');
  const after = before === 'true' ? 'false' : 'true';
  await afterInstant(page, () => pressed.click());
  expect(await open(page, recipe)).toBeGreaterThan(7000);
  expect(await pressed.getAttribute('aria-pressed')).toBe(after);

  await open(page, '/week');
  await age(page, recipe, { 'x-dao-asked': String(Date.now() - 5000) });
  await open(page, recipe);
  await afterInstant(page, () => pressed.click());
  await open(page, recipe);
  await expect.poll(() => askedAt(page, recipe)).toBeGreaterThan(Date.now() - 2000);
  const newest = await askedAt(page, recipe);
  await page.waitForTimeout(3000);
  expect(await askedAt(page, recipe)).toBe(newest);
});

test('Stored pages: an own entry stays when a check from before it found something newer', async ({ page }) => {
  test.slow();
  await start(page, '/shopping');
  await open(page, '/week');
  await age(page, '/shopping', { 'x-dao-asked': String(Date.now() - 5000) }, ['</h1>', ' from the store</h1>']);
  // The check ends while the name is being typed; whatever asks for the page after the entry takes
  // longer than the worker waits before it shows a stored copy.
  await delayInTurn(page, '/shopping', [1000, 9000, 9000]);
  const name = `Backpapier ${Date.now()}`;
  const field = page.locator('.shop-add input[name="name"]');

  await open(page, '/shopping');
  await field.fill(name); // typing holds the refresh back
  await expect.poll(() => storedText(page, '/shopping')).not.toContain('from the store');
  await page.waitForTimeout(500);
  await age(page, '/shopping', {}, ['</h1>', ' from the store</h1>']);
  await field.press('Enter');
  const entry = page.locator('.shop-item__name', { hasText: name });
  await expect(entry).toBeVisible();
  try {
    await page.waitForTimeout(8000);
    await expect(entry).toBeVisible();
    await expect(page.locator('h1')).not.toContainText('from the store');
  } finally {
    await page.context().unrouteAll({ behavior: 'ignoreErrors' });
    await page.goto('/shopping');
    await tickLine(page, name);
  }
});

const isStored = (page: Page, path: string) => page.evaluate(async p => !!await caches.match(p), path);

for (const answer of [{ name: 'is refused', status: 401 }, { name: 'leads to the sign-in page', status: 302, headers: { location: '/sign-in?back=%2Fdiary' } }]) {
  for (const way of ['behind the stored page', 'by a tab change', 'by a full load'] as const) {
    test(`Stored pages: a sign-in ended elsewhere empties the store (${answer.name}, ${way})`, async ({ page }) => {
      await start(page, '/week');
      await open(page, '/diary');
      await open(page, '/shopping');
      await expect.poll(() => isStored(page, '/diary')).toBe(true);
      const behind = way === 'behind the stored page';
      await age(page, '/diary', behind ? { 'x-dao-asked': String(Date.now() - 5000) } : { 'x-dao-until': '1' });
      // Stands for everything a device keeps outside the page store, such as taps not sent yet.
      await page.evaluate(() => localStorage.setItem('e2e-kept', '1'));
      await page.context().route('**/diary', route => (route.request().serviceWorker()
        ? route.fulfill({ status: answer.status, headers: answer.headers ?? {}, body: '' }) : route.continue()));

      if (way === 'by a full load') await page.goto('/diary').catch(() => { /* an empty 401 is an error page */ });
      else void open(page, '/diary').catch(() => { /* the page may load anew */ });
      const other = await page.context().newPage();
      await other.goto('/privacy');
      await expect.poll(() => isStored(other, '/diary')).toBe(false);
      expect(await isStored(other, '/week')).toBe(false);
      expect(await other.evaluate(() => localStorage.getItem('e2e-kept'))).toBe('1');
    });
  }
}

test('Stored pages: with full storage the newer page still replaces the old one', async ({ page }) => {
  await start(page, '/diary');
  await open(page, '/week');
  await age(page, '/diary', { 'x-dao-asked': String(Date.now() - 5000) }, ['</h1>', ' from the store</h1>']);
  const worker = page.context().serviceWorkers()[0];
  await worker.evaluate(() => { Cache.prototype.put = () => Promise.reject(new DOMException('full', 'QuotaExceededError')); });

  await open(page, '/diary');
  await expect(page.locator('h1')).not.toContainText('from the store');
});
