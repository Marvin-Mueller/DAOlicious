import type { Page } from '@playwright/test';
import { expect, afterPost } from './fixtures';

// Shared by the list motion specs (js/list-motion.js): recorded are the animations a list starts,
// per row key, so the tests need no timing.

type Played = { key: string; moved: boolean; grew: boolean };
type RecordingWindow = Window & { __played: Played[] };

export async function recordRows(page: Page): Promise<void> {
  await page.addInitScript(() => {
    const w = window as unknown as RecordingWindow;
    w.__played = [];
    const animate = Element.prototype.animate;
    Element.prototype.animate = function (this: Element, frames, options) {
      const key = this.getAttribute('data-row-key');
      const what = frames as PropertyIndexedKeyframes;
      if (key !== null) w.__played.push({ key, moved: 'translate' in what, grew: 'scale' in what });
      return animate.call(this, frames, options);
    };
  });
}

export const played = (page: Page) => page.evaluate(() => (window as unknown as RecordingWindow).__played);

export async function addToPantry(page: Page, name: string): Promise<void> {
  await page.locator('#pantry-add-name').fill(name);
  await afterPost(page, () => page.locator('.shop-add__btn').click());
  await expect(page.getByRole('button', { name: new RegExp(`^${name}`) })).toBeVisible();
}

export const usedUp = async (page: Page, name: string) => {
  await page.getByRole('button', { name: new RegExp(`^${name}`) }).click();
  await afterPost(page, () => page.locator('.pantry-sheet:popover-open').getByRole('button', { name: 'Aufgebraucht' }).click());
};
