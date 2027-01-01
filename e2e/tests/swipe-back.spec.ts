import { test, expect } from './fixtures';
import type { Page } from '@playwright/test';

// Swipe back from the left edge (js/swipe-back.js): only in the installed app, where the system
// gesture is missing. Past a third of the width the page goes back; a short pull springs back.

async function installed(page: Page): Promise<void> {
  await page.addInitScript(() => Object.defineProperty(navigator, 'standalone', { get: () => true }));
}

async function swipe(page: Page, toX: number, midway?: (cdp: import('@playwright/test').CDPSession) => Promise<void>): Promise<void> {
  const cdp = await page.context().newCDPSession(page);
  const y = 400;
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: 4, y }] });
  for (let x = 20; x <= toX; x += 20) {
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x, y }] });
  }
  await midway?.(cdp);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
}

test('A swipe from the left edge goes back; a short one springs back', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a swipe is a touch gesture');
  await installed(page);
  await page.goto('/recipes');
  await page.locator('.topbar__me').click();
  await expect(page).toHaveURL(/\/profile/);
  await expect(page.locator('.main .back-link')).toBeVisible();

  await swipe(page, 60);
  await expect(page).toHaveURL(/\/profile/);
  await expect.poll(() => page.locator('.main').evaluate(el => el.style.left)).toBe('');

  await swipe(page, 300, async () => {
    expect(await page.locator('.main').evaluate(el => el.style.left)).toMatch(/^\d+(\.\d+)?px$/);
  });
  await expect(page).toHaveURL(/\/recipes$/);
  await expect.poll(() => page.locator('.main').evaluate(el => el.style.left)).toBe('');
});

test('In the browser the edge belongs to the system gesture: the page does not follow', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a swipe is a touch gesture');
  await page.goto('/recipes');
  await page.locator('.topbar__me').click();
  await expect(page).toHaveURL(/\/profile/);
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: 4, y: 400 }] });
  for (let x = 20; x <= 160; x += 20) {
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x, y: 400 }] });
  }
  expect(await page.locator('.main').evaluate(el => el.style.left)).toBe('');
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchCancel', touchPoints: [] });
});

test('A tap at the edge leaves nothing behind, and a swipe whose page never lands comes back', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a swipe is a touch gesture');
  await installed(page);
  await page.goto('/recipes');
  await page.locator('.topbar__me').click();
  await expect(page).toHaveURL(/\/profile/);
  const main = page.locator('.main');

  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: 4, y: 400 }] });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  expect(await main.evaluate(el => el.style.transition)).toBe('');

  // The fixed bars stay where they are while the page is pulled.
  const back = page.locator('.main .back-link');
  const before = await back.boundingBox();
  await swipe(page, 120, async touch => {
    const during = await back.boundingBox();
    expect(Math.abs(during!.y - before!.y)).toBeLessThan(2);
    // Let go near the edge again: a pull that is called off, not a flick that goes back.
    await touch.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: 10, y: 400 }] });
  });
  await expect.poll(() => main.evaluate(el => el.style.left)).toBe('');

  // Going back that lands nowhere (offline without a stored copy) is a back that does nothing.
  await page.evaluate(() => { history.back = () => {}; });
  await swipe(page, 300);
  await expect.poll(() => main.evaluate(el => el.style.left), { timeout: 4000 }).toBe('');
  await expect(page).toHaveURL(/\/profile/);
});

test('While the page is pulled, the recipe dock stays on screen', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a swipe is a touch gesture');
  await installed(page);
  await page.goto('/recipes');
  await page.goto('/recipe/green-haehnchen-reis');
  const dock = page.locator('.section-dock');
  // The dock slides in when the page opens, sometimes only after a moment: measure once it has
  // no animation left and stood still several times in a row.
  let before = await dock.boundingBox();
  let still = 0;
  await expect.poll(async () => {
    const moving = await dock.evaluate(el => el.getAnimations().length > 0);
    const now = await dock.boundingBox();
    still = !moving && now?.y === before?.y ? still + 1 : 0;
    before = now;
    return still;
  }, { intervals: [200] }).toBeGreaterThanOrEqual(4);
  await swipe(page, 120, async () => {
    const during = await dock.boundingBox();
    expect(Math.abs(during!.y - before!.y)).toBeLessThan(2);
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(await page.evaluate(() => window.innerWidth));
  });
});
