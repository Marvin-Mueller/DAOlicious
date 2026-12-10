import { test, expect } from './fixtures';
import type { Page } from '@playwright/test';

// Turning steps in the cooking mode by gesture (docs/features/cooking-mode.md): a touch swipe
// anywhere on the page (also below a short step's text), a touch that iOS ends with
// touchcancel, and a sideways trackpad gesture on a laptop.
const current = (page: Page) => page.locator('.cook-step.is-current');

test('Phone: a swipe anywhere turns the step, also one that ends in touchcancel', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a swipe is a touch gesture');
  await page.goto('/recipe/yellow-pasta-cremefraiche/kochen');
  await expect(current(page)).toHaveId('schritt-0');

  const cdp = await page.context().newCDPSession(page);
  const swipe = async (x1: number, x2: number, y: number, end = 'touchEnd') => {
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: x1, y }] });
    for (let i = 1; i <= 5; i++) {
      await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: x1 + ((x2 - x1) * i) / 5, y }] });
    }
    await cdp.send('Input.dispatchTouchEvent', { type: end, touchPoints: [] });
  };
  const width = page.viewportSize()!.width;
  const nav = (await page.locator('.cook-step.is-current .cook-step__nav').boundingBox())!;
  // Below the step's text, just above the back/next bar: empty space on a short step.
  const low = nav.y - 20;

  await swipe(width - 40, 40, low);
  await expect(current(page)).toHaveId('schritt-1');
  await swipe(width - 40, 40, low, 'touchCancel');
  await expect(current(page)).toHaveId('schritt-2');
  await swipe(40, width - 40, low);
  await expect(current(page)).toHaveId('schritt-1');
  // A short, tap-like move turns nothing.
  await swipe(200, 215, low);
  await expect(current(page)).toHaveId('schritt-1');
});

test('Laptop: two fingers sideways on the trackpad turn one step per gesture', async ({ page, isMobile }) => {
  test.skip(isMobile, 'a trackpad gesture');
  await page.goto('/recipe/yellow-pasta-cremefraiche/kochen');
  await expect(current(page)).toHaveId('schritt-0');
  await page.mouse.move(600, 400);
  const gesture = async (dx: number) => {
    for (let i = 0; i < 10; i++) await page.mouse.wheel(dx, 0);
    await page.waitForTimeout(400); // quiet: the next gesture starts fresh
  };

  await gesture(30);
  await expect(current(page)).toHaveId('schritt-1');
  await gesture(30);
  await expect(current(page)).toHaveId('schritt-2');
  await gesture(-30);
  await expect(current(page)).toHaveId('schritt-1');
  await page.mouse.wheel(0, 300);
  await page.waitForTimeout(400);
  await expect(current(page)).toHaveId('schritt-1');
});
