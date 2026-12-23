import type { Page } from '@playwright/test';
import { test, expect, afterPost } from './fixtures';

// A copy button pulses and its status line fades in on every copy (js/app.js, css/motion.css),
// and only then: a sheet that is closed and opened again must stay still.

type Counted = { copyStarts: Record<string, number>; holdPulse: boolean };

// Counts every start inside a share box. With `holdPulse` a started pulse stands still, so the
// sheet can be closed in the middle of it.
async function watchPulses(page: Page): Promise<() => Promise<Record<string, number>>> {
  await page.addInitScript(() => {
    const w = window as unknown as Counted;
    w.copyStarts = { 'confirm-pulse': 0, 'instant-fade': 0 };
    w.holdPulse = false;
    document.addEventListener('animationstart', e => {
      const target = e.target as Element;
      if (!target.closest('[data-share-from]') || !(e.animationName in w.copyStarts)) return;
      w.copyStarts[e.animationName]++;
      if (w.holdPulse) target.getAnimations().forEach(a => a.pause());
    });
  });
  return () => page.evaluate(() => (window as unknown as Counted).copyStarts);
}

test('Every copy pulses once, and opening the sheet again does not', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'one shared list, phone run only');
  await context.grantPermissions(['clipboard-read', 'clipboard-write']);
  const starts = await watchPulses(page);
  const item = `Kopiertest ${Date.now()}`;
  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(item);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());

  const sheet = page.locator('#share');
  const copy = sheet.getByRole('button', { name: 'Text kopieren' });
  const status = sheet.locator('[data-copy-status]');
  const open = async () => {
    await page.locator('[aria-haspopup][popovertarget="shop-more"]').click();
    await page.getByRole('button', { name: 'Einkaufsliste teilen' }).click();
    await expect(copy).toBeVisible();
  };
  const close = async () => {
    await sheet.getByRole('button', { name: 'Fertig' }).click();
    await expect(sheet).toBeHidden();
  };
  // Two frames: enough for an animation of the reopened sheet to have started.
  const settled = () => page.evaluate(() => new Promise<void>(done => requestAnimationFrame(() => requestAnimationFrame(() => done()))));
  const times = (n: number) => ({ 'confirm-pulse': n, 'instant-fade': n });

  await open();
  await copy.click();
  await expect(status).toHaveText(/^Kopiert/);
  await expect(status).toBeVisible();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toContain(item);
  await expect.poll(starts).toEqual(times(1));
  await expect(sheet.locator('[data-copied]')).toHaveCount(0);

  await copy.click();
  await expect.poll(starts).toEqual(times(2));
  await expect(sheet.locator('[data-copied]')).toHaveCount(0);

  await close();
  await open();
  await settled();
  expect(await starts()).toEqual(times(2));

  // Copied again while the pulse still runs, then closed in the middle of it.
  await page.evaluate(() => { (window as unknown as Counted).holdPulse = true; });
  await copy.click();
  await expect.poll(starts).toEqual(times(3));
  await copy.click();
  await expect.poll(starts).toEqual(times(4));
  await settled();
  await expect(sheet.locator('[data-copied]')).toHaveCount(2);
  await close();
  await expect(sheet.locator('[data-copied]')).toHaveCount(0);
  await open();
  await settled();
  expect(await starts()).toEqual(times(4));
});
