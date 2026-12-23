import type { Locator } from '@playwright/test';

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
