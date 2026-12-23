import type { Page } from '@playwright/test';
import { test, expect, afterPost, openDone } from './fixtures';

// "All done" rises in when the person ticks the last open line (js/offline.js, css/motion.css):
// on every last tick, but not on an earlier one, on load or when somebody else ticked it. On the
// fresh household, because it needs a list that is empty of open lines.

const openLines = (page: Page) => page.locator('form[action="/shopping/tick"] button[type=submit]:not([aria-pressed="true"])');
const allDone = (page: Page) => page.locator('[data-shop-all-done]');

async function addLine(page: Page, name: string): Promise<void> {
  await page.locator('#shop-add-name').fill(name);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  await expect(openLines(page).filter({ hasText: name })).toHaveCount(1);
}

// Names of the animations that started on the notice, kept over a reload.
async function watchRises(page: Page): Promise<() => Promise<string[]>> {
  await page.addInitScript(() => {
    document.addEventListener('animationstart', e => {
      if (!(e.target as Element).matches('[data-shop-all-done]')) return;
      const seen = JSON.parse(sessionStorage.getItem('rises') ?? '[]') as string[];
      sessionStorage.setItem('rises', JSON.stringify([...seen, e.animationName]));
    });
  });
  return () => page.evaluate(() => JSON.parse(sessionStorage.getItem('rises') ?? '[]') as string[]);
}

// Other specs of this household write to the list too: tick what they left until one line is open.
async function tickAllButOne(page: Page): Promise<void> {
  await expect(async () => {
    if (await openLines(page).count() > 1) await openLines(page).first().click({ timeout: 2_000 });
    expect(await openLines(page).count()).toBe(1);
  }).toPass({ timeout: 20_000 });
}

test('"All done" rises in after the last tick, every time, and not on load', async ({ page }) => {
  const rises = await watchRises(page);
  await page.goto('/shopping');
  await addLine(page, `Letzte A ${Date.now()}`);
  await addLine(page, `Letzte B ${Date.now()}`);
  await tickAllButOne(page);
  expect(await rises()).toEqual([]);

  await openLines(page).first().click();
  await expect(allDone(page)).toBeVisible();
  await expect.poll(rises).toEqual(['rise-in']);
  await expect(page.locator('[data-just-emptied]')).toHaveCount(0);

  await page.reload();
  await expect(allDone(page)).toBeVisible();
  expect(await rises()).toEqual(['rise-in']);

  await addLine(page, `Letzte C ${Date.now()}`);
  await openLines(page).first().click();
  await expect(allDone(page)).toBeVisible();
  await expect.poll(rises).toEqual(['rise-in', 'rise-in']);
});

test('A last tick without a connection rises in once it is through', async ({ page, context }) => {
  const rises = await watchRises(page);
  await page.goto('/shopping');
  await addLine(page, `Letzte offline ${Date.now()}`);
  await tickAllButOne(page);

  await context.setOffline(true);
  await openLines(page).first().click();
  await expect(openLines(page)).toHaveCount(0);
  await expect(allDone(page)).toHaveCount(0);
  await context.setOffline(false);
  await expect(allDone(page)).toBeVisible({ timeout: 15_000 });
  await expect.poll(rises).toEqual(['rise-in']);
});

test('"All done" that stays on screen does not rise again', async ({ page, context }) => {
  const rises = await watchRises(page);
  await page.goto('/shopping');
  await addLine(page, `Letzte doch erledigt ${Date.now()}`);
  await tickAllButOne(page);
  await openLines(page).first().click();
  await expect.poll(rises).toEqual(['rise-in']);
  await expect(page.locator('[data-just-emptied]')).toHaveCount(0);

  // A done line opened by mistake and ticked again before the change was sent.
  await context.setOffline(true);
  await openDone(page);
  const line = page.locator('.shop-done form[action="/shopping/tick"] button[type=submit]').first();
  await line.click();
  await expect(line).toHaveAttribute('aria-pressed', 'false');
  await line.click();
  await expect(line).toHaveAttribute('aria-pressed', 'true');

  await afterPost(page, () => context.setOffline(false));
  await expect(allDone(page)).toBeVisible();
  await expect(page.locator('[data-just-emptied]')).toHaveCount(0);
  expect(await rises()).toEqual(['rise-in']);
});

test('Somebody else ticking the last line does not move anything here', async ({ page, context }) => {
  const rises = await watchRises(page);
  await page.goto('/shopping');
  await addLine(page, `Letzte zu zweit ${Date.now()}`);
  await tickAllButOne(page);

  const other = await context.newPage();
  await other.goto('/shopping');
  await openLines(other).first().click();
  await expect(allDone(other)).toBeVisible();

  await expect(allDone(page)).toBeVisible({ timeout: 15_000 });
  expect(await rises()).toEqual([]);
});

test('With reduced motion "all done" only fades in', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  const rises = await watchRises(page);
  await page.goto('/shopping');
  await addLine(page, `Letzte ruhig ${Date.now()}`);
  await tickAllButOne(page);

  await openLines(page).first().click();
  await expect(allDone(page)).toBeVisible();
  await expect.poll(rises).toEqual(['instant-fade']);
});
