import type { Page } from '@playwright/test';
import { test, expect } from './fixtures';

// The browser reports how fast a page felt (LCP, slowest tap, layout shift) to /ops/status,
// next to the server time (js/connection.js, Operations/WebVitals.cs).

type Status = { vitals: { areas: { area: string; lcp: { p75: number } | null; coldLcp: { p75: number } | null }[] } };

test('a page view reports its browser measures per area', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  await page.goto('/diary', { waitUntil: 'load' });
  // A tap, so the slowest interaction has something to measure.
  await page.locator('h1').first().click();
  const beacon = page.waitForRequest(r => r.url().endsWith('/ops/vitals') && r.method() === 'POST');
  // An enhanced navigation (no full load) ends the view as well.
  await page.locator('a[href="/shopping"]').first().click();
  await beacon;

  await expect.poll(async () => {
    const status = await (await page.request.get('/ops/status')).json() as Status;
    const diary = status.vitals.areas.find(a => a.area === '/diary');
    // The very first page of a test server counts as cold.
    return (diary?.lcp ?? diary?.coldLcp)?.p75 ?? 0;
  }).toBeGreaterThan(0);
});

test('a view whose taps were all fast counts as fast, not as unmeasured', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  await page.addInitScript(() => {
    const sent: Promise<string>[] = [];
    Object.assign(window, { sentVitals: sent });
    const send = navigator.sendBeacon.bind(navigator);
    navigator.sendBeacon = (url, data) => {
      if (data instanceof Blob) sent.push(data.text());
      return send(url, data);
    };
    // No tap reaches the reporting threshold, however busy the test machine is.
    const observe = PerformanceObserver.prototype.observe;
    PerformanceObserver.prototype.observe = function (options) {
      if (options?.type !== 'event') observe.call(this, options);
    };
  });
  await page.goto('/diary', { waitUntil: 'load' });
  await page.locator('h1').first().click();
  await page.locator('a[href="/shopping"]').first().click();
  await expect(page).toHaveURL(/\/shopping$/);

  const reports = () => page.evaluate(async () =>
    (await Promise.all((window as unknown as { sentVitals: Promise<string>[] }).sentVitals)).map(t => JSON.parse(t) as { path: string; inp: number | null }));
  await expect.poll(async () => (await reports()).find(r => r.path === '/diary')?.inp).toBe(40);
});

for (const [mark, cold] of [['cold', true], ['', false]] as const) {
  test(`a page ${cold ? 'the machine had to wake up for' : 'from a machine that was awake'} is reported as such`, async ({ page }, info) => {
    test.skip(info.project.name !== 'handy', 'phone run only');
    await page.route('**/diary', async route => {
      const response = await route.fetch();
      const headers = Object.fromEntries(Object.entries(response.headers()).filter(([name]) => name !== 'server-timing'));
      await route.fulfill({ response, headers: mark ? { ...headers, 'server-timing': mark } : headers });
    });
    await page.goto('/diary', { waitUntil: 'load' });
    const beacon = page.waitForRequest(r => r.url().endsWith('/ops/vitals') && r.method() === 'POST');
    await page.locator('a[href="/shopping"]').first().click();
    expect((await beacon).postDataJSON()).toMatchObject({ path: '/diary', cold });
  });
}

test('a stored page shown after a long wait for the server does not count as a slow page', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  await page.goto('/shopping', { waitUntil: 'load' });
  await page.waitForFunction(() => navigator.serviceWorker.controller !== null);
  await page.reload({ waitUntil: 'load' }); // the service worker keeps a copy
  // Any change makes the copy outdated: the next look at the page asks the server first.
  await context.route('**/some-change', route => route.fulfill({ status: 204 }));
  await page.evaluate(() => fetch('/some-change', { method: 'POST' }));
  await context.route('**/shopping', async route => {
    await new Promise(resolve => setTimeout(resolve, 8000)); // longer than NETWORK_WAIT_MS
    await route.continue().catch(() => { /* the page is closed by then */ });
  });
  await page.goto('/shopping', { waitUntil: 'load' });

  const beacon = page.waitForRequest(r => r.url().endsWith('/ops/vitals') && r.method() === 'POST');
  await page.locator('a[href="/diary"]').first().click();
  const report = (await beacon).postDataJSON() as { path: string; lcp: number; cold: boolean };
  expect(report).toMatchObject({ path: '/shopping', cold: true });
  expect(report.lcp).toBeGreaterThan(5000);
});

type Launch = { area: string; ttfb: number | null; fcp: number | null; ready: number | null };

// The home-screen app on the iPhone says so through navigator.standalone. Every load keeps what
// it reports, because the status mixes the openings of all tests.
const asInstalledApp = (page: Page) => page.addInitScript(() => {
  const sent: Promise<string>[] = [];
  Object.assign(window, { sentVitals: sent });
  Object.defineProperty(navigator, 'standalone', { value: true });
  const send = navigator.sendBeacon.bind(navigator);
  navigator.sendBeacon = (url, data) => {
    if (data instanceof Blob) sent.push(data.text());
    return send(url, data);
  };
});
const reported = (page: Page) => page.evaluate(async () =>
  (await Promise.all((window as unknown as { sentVitals: Promise<string>[] }).sentVitals)).map(t => JSON.parse(t) as { launch?: Launch }));
const openings = async (page: Page) => (await reported(page)).flatMap(r => r.launch ?? []);
const leave = (page: Page) => page.evaluate(() => window.dispatchEvent(new Event('pagehide')));

test('opening the installed app reports its start times once', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  await asInstalledApp(page);
  await page.goto('/week', { waitUntil: 'load' });

  await expect.poll(async () => (await openings(page)).length).toBe(1);
  const [opened] = await openings(page);
  expect(opened.ttfb).toBeGreaterThan(0);
  expect(opened.fcp).toBeGreaterThan(0);
  expect(opened.ready).toBeGreaterThan(0);
  await expect.poll(async () => {
    const status = await (await page.request.get('/ops/status')).json() as { vitals: { launches: Launch[] } };
    return status.vitals.launches.find(l => l.area === '/week')?.fcp ?? 0;
  }).toBeGreaterThan(0);

  // Leaving does not send it again, and a later full load in the opened app is no opening: it
  // reports its page measures only, also when it is left.
  await leave(page);
  expect(await openings(page)).toHaveLength(1);
  await page.reload({ waitUntil: 'load' });
  await expect.poll(async () => { await leave(page); return (await reported(page)).length; }).toBeGreaterThan(0);
  expect(await openings(page)).toHaveLength(0);
});

test('an opening left before it was complete still reports what is known', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  await asInstalledApp(page);
  // An image that never arrives: the page never finishes loading.
  await page.route('**/never.png', () => { /* no answer */ });
  await page.addInitScript(() => document.addEventListener('DOMContentLoaded', () => {
    document.body.append(Object.assign(new Image(), { src: '/never.png' }));
  }));
  await page.goto('/help', { waitUntil: 'domcontentloaded' });
  await page.locator('h1').first().waitFor();
  expect(await openings(page)).toHaveLength(0);

  await leave(page);
  const [opened] = await openings(page);
  expect(opened.ttfb).toBeGreaterThan(0);
});

test('an app opened on the sign-in page counts no later load as its opening', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  await asInstalledApp(page);
  await page.goto('/sign-in', { waitUntil: 'load' });
  expect(new URL(page.url()).pathname).toBe('/sign-in');

  await page.goto('/week', { waitUntil: 'load' });
  await expect.poll(async () => { await leave(page); return (await reported(page)).length; }).toBeGreaterThan(0);
  expect(await openings(page)).toHaveLength(0);
});

// "Show me" on the news about the start times: the entries of the privacy page are long, and next
// to a tall spot the text box lands outside the screen.
for (const height of [844, 700]) {
  test(`the step at the privacy page's speed entry is on the screen (${height} px high)`, async ({ page }, info) => {
    test.skip(info.project.name !== 'handy', 'phone run only');
    await page.setViewportSize({ width: 390, height });
    await page.emulateMedia({ reducedMotion: 'reduce' });
    // The news itself leaves the app with time; a step as long as its longest translation stays.
    const step = { path: '/privacy', target: 'privacy-speed', title: 'Tiempos de arranque de la app', text: 'La app instalada mide ahora. '.repeat(7), page: false };
    await page.route('**/privacy?*', async route => {
      const response = await route.fetch();
      await route.fulfill({ response, body: (await response.text()).replace('"tours":{', `"tours":{"probe":${JSON.stringify([step])},`) });
    });
    await page.goto('/privacy?tour=probe&new=1');

    const tip = page.locator('.tour-tip');
    await expect(tip).toBeVisible();
    await expect(tip).toBeInViewport({ ratio: 1 });
  });
}
