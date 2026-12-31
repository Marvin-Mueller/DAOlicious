import { test, expect } from './fixtures';

// Until our fonts are there, the device's fonts stand in at the same width and line position
// (css/tokens.css, docs/design/README.md "Fallback fonts"), so nothing moves when they arrive.
// Titles in Fraunces are only checked where Georgia, Gelasio or Noto Serif is installed: without
// them (CI) they use the generic serif.

// Held answers come from page.route, which the service worker would bypass.
test.use({ serviceWorkers: 'block' });

test('Text stays where it is when the fonts arrive late', async ({ page }) => {
  let release: () => void = () => {};
  const held = new Promise<void>(resolve => { release = resolve; });
  await page.route('**/*.woff2', async route => {
    await held;
    await route.continue();
  });
  const loaded = () => page.evaluate(() => [...document.fonts]
    .filter(f => /^["']?(Fraunces|Hanken Grotesk)["']?$/.test(f.family) && f.style === 'normal')
    .map(f => f.status));
  const tops = () => page.evaluate(() => [...document.querySelectorAll('main *')]
    .filter(e => e.children.length === 0 && e.textContent!.trim() !== '' && e.getClientRects().length > 0)
    .map(e => `${e.textContent!.trim().slice(0, 40)} @ ${Math.round(e.getBoundingClientRect().top)}`));

  await page.goto('/recipes', { waitUntil: 'domcontentloaded' });
  await expect(page.locator('[data-results] a.row').first()).toBeVisible();
  expect(await loaded()).not.toContain('loaded');
  // Rows skipped off screen (content-visibility, css/base/05-lists.css) get their real height
  // shortly after the first paint, fonts or not: wait until nothing moves on its own.
  let before: string[] = [];
  await expect.poll(async () => {
    const last = before;
    before = await tops();
    return before.length > 0 && before.join('\n') === last.join('\n');
  }).toBe(true);

  release();
  await expect.poll(loaded).toEqual(['loaded', 'loaded']);
  expect(await tops()).toEqual(before);
});

test('The stand-in for the text font is as wide as the font itself', async ({ page }) => {
  await page.goto('/');
  const widths = await page.evaluate(async () => {
    const text = 'Zwiebeln schälen, fein würfeln und in etwas Öl glasig dünsten, dann mit 200 ml Brühe ablöschen.';
    const pen = document.createElement('canvas').getContext('2d')!;
    const result: { weight: number; own: number; standIn: number }[] = [];
    for (const weight of [400, 600]) {
      const width = async (family: string) => {
        // No other family behind it: a stand-in the device lacks must fail here, not pass quietly.
        const faces = await document.fonts.load(`${weight} 16px "${family}"`, text);
        if (faces.length === 0 || faces.some(f => f.status !== 'loaded')) throw new Error(`${family} ${weight} is not there`);
        pen.font = `${weight} 16px "${family}"`;
        return pen.measureText(text).width;
      };
      result.push({ weight, own: await width('Hanken Grotesk'), standIn: await width('Hanken Fallback') });
    }
    return result;
  });
  for (const { weight, own, standIn } of widths) {
    expect(Math.abs(standIn / own - 1), `weight ${weight}: ${standIn} instead of ${own} px`).toBeLessThan(0.02);
  }
});
