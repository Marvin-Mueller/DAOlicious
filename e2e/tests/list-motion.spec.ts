import { test, expect, afterPost } from './fixtures';
import type { Page } from '@playwright/test';

// js/list-motion.js: a list shows what the person's own form changed in it. Recorded are the
// animations it starts, per row key, so the test needs no timing. Shared pantry, phone run only.

type Played = { key: string; moved: boolean; grew: boolean };
type RecordingWindow = Window & { __played: Played[] };

async function recordRows(page: Page): Promise<void> {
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

const played = (page: Page) => page.evaluate(() => (window as unknown as RecordingWindow).__played);

async function addToPantry(page: Page, name: string): Promise<void> {
  await page.locator('#pantry-add-name').fill(name);
  await afterPost(page, () => page.locator('.shop-add__btn').click());
  await expect(page.getByRole('button', { name: new RegExp(`^${name}`) })).toBeVisible();
}

const usedUp = async (page: Page, name: string) => {
  await page.getByRole('button', { name: new RegExp(`^${name}`) }).click();
  await afterPost(page, () => page.locator('.pantry-sheet:popover-open').getByRole('button', { name: 'Aufgebraucht' }).click());
};

for (const reducedMotion of ['no-preference', 'reduce'] as const) {
  test(`Pantry: a new row shows itself, a load does not (${reducedMotion})`, async ({ page }, info) => {
    test.skip(info.project.name !== 'handy', 'shared pantry state, phone run only');
    await page.emulateMedia({ reducedMotion });
    await recordRows(page);
    const stamp = Date.now();
    const [first, second] = [`Aareis ${stamp}`, `Zzreis ${stamp}`];

    await page.goto('/shopping/pantry');
    await addToPantry(page, second);
    await page.reload();
    await expect(page.getByRole('button', { name: new RegExp(`^${second}`) })).toBeVisible();
    expect(await played(page)).toEqual([]);

    await addToPantry(page, first);
    const rows = await played(page);
    const still = reducedMotion === 'reduce';
    expect(rows.filter(r => r.grew).length > 0).toBe(!still);
    expect(rows.some(r => r.key.toLowerCase().includes(`aareis ${stamp}`) && !r.moved)).toBe(true);
    if (still) expect(rows.every(r => !r.moved && !r.grew)).toBe(true);

    await usedUp(page, first);
    await usedUp(page, second);
  });
}
