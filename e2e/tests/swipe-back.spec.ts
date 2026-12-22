import { test, expect } from './fixtures';
import type { Page } from '@playwright/test';

// Swipe back from the left edge (js/swipe-back.js): only in the installed app, where the system
// gesture is missing. Past a third of the width the page goes back; a short pull springs back.

async function installed(page: Page): Promise<void> {
  await page.addInitScript(() => Object.defineProperty(navigator, 'standalone', { get: () => true }));
}

async function swipe(page: Page, toX: number, midway?: () => Promise<void>): Promise<void> {
  const cdp = await page.context().newCDPSession(page);
  const y = 400;
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: 4, y }] });
  for (let x = 20; x <= toX; x += 20) {
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x, y }] });
  }
  await midway?.();
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
}

test('A swipe from the left edge goes back; a short one springs back', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a swipe is a touch gesture');
  await installed(page);
  await page.goto('/');
  await page.locator('.topbar__help').click();
  await expect(page).toHaveURL(/\/help/);
  await expect(page.locator('.main .back-link')).toBeVisible();

  await swipe(page, 60);
  await expect(page).toHaveURL(/\/help/);
  await expect.poll(() => page.locator('.main').evaluate(el => el.style.transform)).toBe('');

  await swipe(page, 300, async () => {
    expect(await page.locator('.main').evaluate(el => el.style.transform)).toMatch(/translateX\(\d+/);
  });
  await expect(page).toHaveURL(/\/$/);
  await expect.poll(() => page.locator('.main').evaluate(el => el.style.transform)).toBe('');
});

test('In the browser the edge belongs to the system gesture: the page does not follow', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a swipe is a touch gesture');
  await page.goto('/');
  await page.locator('.topbar__help').click();
  await expect(page).toHaveURL(/\/help/);
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: 4, y: 400 }] });
  for (let x = 20; x <= 160; x += 20) {
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x, y: 400 }] });
  }
  expect(await page.locator('.main').evaluate(el => el.style.transform)).toBe('');
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchCancel', touchPoints: [] });
});
