import { test, expect, watchClosedSheets, closedSheetsSeen } from './fixtures';
import type { Page } from '@playwright/test';

// Pages that move with you (ADR 0077): js/page-motion.js wraps Blazor's enhanced
// navigation in a view transition. These tests follow list -> recipe -> back like a person and
// check that the page still arrives in place (no reload), the move matches the direction, the
// tab bar switches places without a move, reduced motion only cross-fades, a slow page skips the
// move, and a sheet and the cooking mode close when pulled down.

type MotionWindow = Window & {
  __moves: string[];
  __stay?: number;
  daoPageMove: (from: string, to: string, o?: { popped?: boolean; inBars?: boolean; inTabs?: boolean; inSeg?: boolean; inSheet?: boolean; inTheme?: boolean; inFilter?: boolean }) => string;
};

// Records every move the script starts (the type of each view transition) for the whole test.
async function recordMoves(page: Page): Promise<void> {
  await page.addInitScript(() => {
    const w = window as unknown as MotionWindow;
    w.__moves = [];
    const start = document.startViewTransition?.bind(document);
    if (!start) return;
    document.startViewTransition = ((arg: { types?: string[] }) => {
      if (arg && typeof arg === 'object') w.__moves.push(...(arg.types ?? []));
      return start(arg as never);
    }) as typeof document.startViewTransition;
  });
}

const moves = (page: Page) => page.evaluate(() => (window as unknown as MotionWindow).__moves);
const settled = (page: Page) =>
  expect.poll(() => page.evaluate(() => document.documentElement.matches(':active-view-transition'))).toBe(false);

async function openFirstRecipe(page: Page): Promise<void> {
  await page.goto('/recipes');
  await page.evaluate(() => { (window as unknown as MotionWindow).__stay = 1; });
  const row = page.locator('.recipe-list a.row').first();
  const title = (await row.locator('.row__title').innerText()).trim();
  await row.click();
  await expect(page).toHaveURL(/\/recipe\//);
  await expect(page.locator('h1.recipe__title')).toHaveText(title);
}

const stayed = (page: Page) => page.evaluate(() => (window as unknown as MotionWindow).__stay);

test('List to recipe slides forward, back slides back, tabs cross-fade', async ({ page }) => {
  await recordMoves(page);
  await openFirstRecipe(page);
  await settled(page);
  expect(await moves(page)).toEqual(['forward']);

  await page.goBack();
  await expect(page.locator('.recipe-list')).toBeVisible();
  await settled(page);
  expect(await moves(page)).toEqual(['forward', 'back']);

  await page.locator('.tabbar a[href="/week"]').click();
  await expect(page).toHaveURL(/\/week$/);
  await settled(page);
  expect(await moves(page)).toEqual(['forward', 'back', 'tab']);
  // All of it inside one document: enhanced navigation, no reload.
  expect(await stayed(page)).toBe(1);
  // Nothing stays named once a move is over.
  expect(await page.locator('[data-move-photo]').count()).toBe(0);
});

test('The move follows the navigation', async ({ page }) => {
  await page.goto('/recipes');
  const move = (from: string, to: string, o = {}) =>
    page.evaluate(([f, t, opts]) => (window as unknown as MotionWindow).daoPageMove(f, t, opts), [from, to, o] as const);
  expect(await move('/recipes', '/recipe/a')).toBe('forward');
  expect(await move('/recipe/a', '/recipes')).toBe('back');
  expect(await move('/recipe/a', '/recipe/b')).toBe('forward');
  expect(await move('/recipe/a', '/recipe/a')).toBe('none');
  expect(await move('/recipe/a', '/week', { inBars: true })).toBe('none');
  expect(await move('/recipe/a', '/week', { inBars: true, inTabs: true })).toBe('tab');
  expect(await move('/recipe/a', '/recipes', { popped: true })).toBe('back');
  expect(await move('/recipes', '/recipe/a', { popped: true })).toBe('forward');
  expect(await move('/recipe/a', '/recipe/a/cook')).toBe('rise');
  expect(await move('/recipe/a/cook', '/recipe/a', { popped: true })).toBe('sink');
  expect(await move('/eating-out', '/eating-out/restaurants', { inSeg: true })).toBe('seg');
  expect(await move('/profile', '/appearance', { inSheet: true })).toBe('none');
  expect(await move('/eating-out/restaurants', '/eating-out', { inSeg: true, popped: true })).toBe('back');
  expect(await move('/profile', '/profile', { inSheet: true, inTheme: true })).toBe('theme');
  expect(await move('/appearance', '/profile', { inTheme: true, popped: true })).not.toBe('theme');
  // Help and settings are sub-pages, whatever the depth of the page they open from.
  expect(await move('/week', '/profile', { inBars: true, inSub: true })).toBe('forward');
  expect(await move('/profile', '/week', { inBack: true })).toBe('back');
  expect(await move('/recipes', '/recipes', { inFilter: true })).toBe('filter');
  expect(await move('/recipes', '/recipes', { inFilter: true, popped: true })).toBe('none');
});

// Each light/dark choice spreads its new look in a circle from the finger, every time; the
// theme already chosen, a reload and reduced motion do not.
test('Dark mode spreads from the tapped switch', async ({ page }) => {
  await recordMoves(page);
  await page.goto('/profile?sheet=darstellung');
  const sheet = page.locator('#darstellung');
  await expect(sheet).toBeVisible();
  const wipes = () => page.evaluate(() => document.getAnimations()
    .filter(a => a instanceof CSSAnimation && a.animationName === 'theme-wipe')
    .map(a => getComputedStyle(document.documentElement, '::view-transition-new(root)').clipPath));
  const pick = async (label: string) => {
    const link = sheet.locator('[data-theme-switch] a', { hasText: label });
    // Measured once the sheet has sprung open and stands still.
    await page.waitForFunction(() => document.getAnimations().every(a => a.playState !== 'running'));
    const box = (await link.boundingBox())!;
    await link.click();
    await expect.poll(wipes).toHaveLength(1);
    // The circle grows from where the finger was.
    const at = (await wipes())[0].match(/at ([\d.]+)px ([\d.]+)px/)!;
    expect(Math.abs(Number(at[1]) - (box.x + box.width / 2))).toBeLessThan(2);
    expect(Math.abs(Number(at[2]) - (box.y + box.height / 2))).toBeLessThan(2);
    await expect.poll(wipes).toHaveLength(0);
  };
  await pick('Dunkel');
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
  await pick('Hell');
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'light');
  // The look already chosen moves nothing, and neither does opening the page again.
  await sheet.locator('[data-theme-switch] a', { hasText: 'Hell' }).click();
  await page.waitForTimeout(500);
  expect(await moves(page)).toEqual(['theme', 'theme']);
  await page.reload();
  await expect(sheet).toBeVisible();
  expect(await wipes()).toHaveLength(0);
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await sheet.locator('[data-theme-switch] a', { hasText: 'Automatisch' }).click();
  await expect(page.locator('html')).not.toHaveAttribute('data-theme', 'light');
  expect(await moves(page)).toEqual(['fade']);
});

test('Reduced motion: pages only cross-fade', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await recordMoves(page);
  await openFirstRecipe(page);
  await page.goBack();
  await expect(page.locator('.recipe-list')).toBeVisible();
  expect(await moves(page)).toEqual(['fade', 'fade']);
  expect(await stayed(page)).toBe(1);
});

test.describe('slow network', () => {
  // The service worker would answer from its cache; the delay has to reach the page.
  test.use({ serviceWorkers: 'block' });

  test('A page that takes longer than the wait budget still arrives', async ({ page }) => {
    await recordMoves(page);
    await page.route('**/recipe/**', async route => {
      await new Promise(r => setTimeout(r, 700));
      await route.continue();
    });
    await openFirstRecipe(page);
    await settled(page);
    expect(await stayed(page)).toBe(1);
  });
});

test('A page that lands before the move has begun is shown at once', async ({ page }) => {
  await page.goto('/recipes');
  // A browser that calls `update` only after the page is in, as happens now and then with stored pages.
  await page.evaluate(() => {
    const w = window as unknown as { __waited?: number; __skipped?: boolean; Blazor: { addEventListener: (e: string, f: () => void) => void } };
    document.startViewTransition = ((arg: { update: () => Promise<void> }) => {
      const finished = new Promise<void>(done => w.Blazor.addEventListener('enhancedload', () => setTimeout(async () => {
        const from = performance.now();
        await arg.update();
        w.__waited ??= performance.now() - from;
        done();
      }, 20)));
      return { ready: finished, finished, skipTransition: () => { w.__skipped = true; } };
    }) as unknown as typeof document.startViewTransition;
  });
  await page.locator('.recipe-list a.row').first().click();
  await expect(page.locator('h1.recipe__title')).toBeVisible();
  const waited = await page.waitForFunction(() => (window as unknown as { __waited?: number }).__waited !== undefined)
    .then(() => page.evaluate(() => (window as unknown as { __waited: number }).__waited));
  expect(waited).toBeLessThan(100); // --nav-wait would be several times that
  expect(await page.evaluate(() => (window as unknown as { __skipped?: boolean }).__skipped)).toBe(true);
  expect(await page.locator('[data-move-photo]').count()).toBe(0);
});

test('Without a page transition no closed sheet of the new page shows', async ({ page }) => {
  await page.addInitScript(() => { delete (Document.prototype as Partial<Document>).startViewTransition; });
  await watchClosedSheets(page);
  await page.goto('/shopping'); // stored now, so it lands at once below
  await page.goto('/');
  await page.evaluate(() => (window as unknown as { Blazor: { navigateTo: (to: string) => void } }).Blazor.navigateTo('/shopping'));
  await expect(page).toHaveURL(/\/shopping$/);
  await expect(page.locator('.shop-head')).toBeVisible();
  await page.waitForTimeout(400); // as long as a sheet takes to sink
  expect(await closedSheetsSeen(page)).toEqual([]);
});

test('A sheet closes when pulled down by its top edge', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a pull is a touch gesture');
  await page.goto('/recipes');
  const sheet = page.locator('#audience-label-guest');
  await page.locator('.audience__pill').first().click();
  await expect(sheet).toBeVisible();
  // Let it finish rising before the finger lands.
  await expect.poll(() => sheet.evaluate(el => getComputedStyle(el).transform)).toMatch(/^(none|matrix\(1, 0, 0, 1, 0, 0\))$/);

  const box = (await sheet.boundingBox())!;
  const x = box.x + box.width / 2;
  const y = box.y + 12;
  const cdp = await page.context().newCDPSession(page);
  const touch = (type: string, ty?: number) =>
    cdp.send('Input.dispatchTouchEvent', { type, touchPoints: ty === undefined ? [] : [{ x, y: ty }] });

  // A short pull springs back.
  await touch('touchStart', y);
  for (let i = 1; i <= 4; i++) await touch('touchMove', y + i * 5);
  await touch('touchEnd');
  await expect(sheet).toBeVisible();
  expect(await sheet.evaluate(el => el.matches(':popover-open'))).toBe(true);

  // A long one closes it.
  await page.waitForTimeout(400);
  await touch('touchStart', y);
  for (let i = 1; i <= 12; i++) await touch('touchMove', y + i * 30);
  await touch('touchEnd');
  await expect(sheet).toBeHidden();
  expect(await sheet.evaluate(el => el.matches(':popover-open'))).toBe(false);
});

test('The cooking mode closes when its top bar is pulled down', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a pull is a touch gesture');
  await page.goto('/recipe/yellow-kartoffelgratin/cook');
  const top = page.locator('.cook__top');
  await expect(top).toBeVisible();
  const box = (await top.boundingBox())!;
  const x = box.x + box.width / 2;
  const y = box.y + 6;
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x, y }] });
  for (let i = 1; i <= 12; i++) await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x, y: y + i * 30 }] });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await expect(page).toHaveURL(/\/recipe\/yellow-kartoffelgratin$/);
  await expect(page.locator('h1.recipe__title')).toBeVisible();
});

test('"Kochen" grows into the cooking mode and the cooking mode shrinks back into it', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'the dock with "Kochen" floats on phones');
  await recordMoves(page);
  await page.goto('/recipe/yellow-kartoffelgratin');
  await page.locator('.section-dock__cook').click();
  await expect(page).toHaveURL(/\/cook$/);
  await settled(page);
  await page.goBack();
  await expect(page.locator('h1.recipe__title')).toBeVisible();
  await settled(page);
  expect(await moves(page)).toEqual(['cook', 'uncook']);
  expect(await page.locator('[data-move-cook]').count()).toBe(0);
});
