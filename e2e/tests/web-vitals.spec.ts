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
