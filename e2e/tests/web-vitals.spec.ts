import { test, expect } from './fixtures';

// The browser reports how fast a page felt (LCP, slowest tap, layout shift) to /ops/status,
// next to the server time (js/connection.js, Operations/WebVitals.cs).

type Status = { vitals: { areas: { area: string; lcp: { p75: number } | null }[] } };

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
    return status.vitals.areas.find(a => a.area === '/diary')?.lcp?.p75 ?? 0;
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

test('opening the installed app reports its start times', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  // The home-screen app on the iPhone says so through navigator.standalone.
  await page.addInitScript(() => Object.defineProperty(navigator, 'standalone', { value: true }));
  const beacon = page.waitForRequest(r => r.url().endsWith('/ops/vitals') && r.method() === 'POST');
  await page.goto('/week', { waitUntil: 'load' });
  await beacon;

  await expect.poll(async () => {
    const status = await (await page.request.get('/ops/status')).json() as { vitals: { launches: { area: string; ttfb: number | null }[] } };
    return status.vitals.launches.find(l => l.area === '/week')?.ttfb ?? 0;
  }).toBeGreaterThan(0);
});
