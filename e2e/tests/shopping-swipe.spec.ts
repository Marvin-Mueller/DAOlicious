import { test, expect, afterPost } from './fixtures';
import type { Locator, Page } from '@playwright/test';

// Swipe right to tick (prototype, js/swipe-tick.js): the open line scrolls sideways over the
// "Erledigt" underlay; coming to rest there after a sideways finger swipe ticks it off like a tap.
// Headless Chromium does not scroll on synthetic touches, so the specs send the touch and move
// the row themselves.
async function ownLine(page: Page, name: string): Promise<Locator> {
  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(name);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  return page.locator('[data-swipe-tick]', { hasText: name });
}

const tick = (page: Page, name: string) => page.locator('form[action="/shopping/tick"] button', { hasText: name });

test('A line swiped onto "Erledigt" is ticked off', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'one shared list, phone run only');
  const item = `Wischtest ${Date.now()}`;
  const swipe = await ownLine(page, item);
  await expect(swipe.locator('.shop-swipe__under')).toHaveAttribute('aria-hidden', 'true');

  await afterPost(page, () => swipe.evaluate(row => {
    const at = (x: number) => [new Touch({ identifier: 1, target: row, clientX: x, clientY: 200 })];
    row.dispatchEvent(new TouchEvent('touchstart', { bubbles: true, touches: at(40), changedTouches: at(40) }));
    row.dispatchEvent(new TouchEvent('touchend', { bubbles: true, touches: [], changedTouches: at(220) }));
    row.scrollLeft = -row.scrollWidth;
  }));

  await expect(tick(page, item)).toHaveAttribute('aria-pressed', 'true');
});

test('A sideways scroll without a finger swipe snaps back and leaves the line open', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'one shared list, phone run only');
  const item = `Wischtest ohne ${Date.now()}`;
  const swipe = await ownLine(page, item);

  await swipe.evaluate(row => { row.scrollLeft = -row.scrollWidth; });

  await expect.poll(() => swipe.evaluate(row => row.scrollLeft)).toBe(0);
  await expect(tick(page, item)).not.toHaveAttribute('aria-pressed', 'true');
});
