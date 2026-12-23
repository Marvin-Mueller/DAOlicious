import type { Locator, Page } from '@playwright/test';

/**
 * Swipes a removable row (SwipeRemove.razor) onto its red underlay. Headless Chromium does not
 * scroll on synthetic touches, so this sends the touch and moves the row itself.
 */
export async function swipeLeft(row: Locator, finger = true): Promise<void> {
  await row.scrollIntoViewIfNeeded(); // a skipped row far down the page does not scroll
  await row.evaluate((el, touched) => {
    const at = (x: number) => [new Touch({ identifier: 1, target: el, clientX: x, clientY: 200 })];
    if (touched) {
      el.dispatchEvent(new TouchEvent('touchstart', { bubbles: true, touches: at(300), changedTouches: at(300) }));
      el.dispatchEvent(new TouchEvent('touchend', { bubbles: true, touches: [], changedTouches: at(80) }));
    }
    el.scrollLeft = el.scrollWidth;
  }, finger);
}

/**
 * Moves a real finger sideways over the row: touches sent through the browser's own input, which
 * do scroll it. Each path entry is a distance from the start in px, reached after stepMs.
 */
export async function dragFinger(page: Page, row: Locator, path: number[], stepMs: number): Promise<void> {
  await row.scrollIntoViewIfNeeded();
  const box = (await row.boundingBox())!;
  const x = path.some(d => d > 0) ? 60 : box.x + box.width - 30;
  const y = box.y + box.height / 2;
  const cdp = await page.context().newCDPSession(page);
  const send = (type: 'touchStart' | 'touchMove' | 'touchEnd', at?: number) =>
    cdp.send('Input.dispatchTouchEvent', { type, touchPoints: at === undefined ? [] : [{ x: x + at, y }] });
  await send('touchStart', 0);
  for (const at of path) {
    await page.waitForTimeout(stepMs); // the pace of the finger is what is tested
    await send('touchMove', at);
  }
  await send('touchEnd');
  await cdp.detach();
}

/** Path of a finger that moves evenly to the given distance in ten steps. */
export const evenly = (to: number): number[] => Array.from({ length: 10 }, (_, i) => to * (i + 1) / 10);
