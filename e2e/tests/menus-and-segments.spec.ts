import { test, expect } from './fixtures';
import { ownPerson } from './diary-person';

type Page = import('@playwright/test').Page;

// Redesign R7 (docs/plans/redesign.md): the knob of a segmented control glides to the chosen
// item (js/seg-knob.js), and a "⋯" opens a small glass menu that grows out of its button
// (js/more-menu.js) instead of a sheet from below.

const box = (page: Page, selector: string) => page.locator(selector).first().evaluate(el => {
  const r = el.getBoundingClientRect();
  return { x: Math.round(r.x), y: Math.round(r.y), w: Math.round(r.width), h: Math.round(r.height) };
});

test('Segments: the knob stands under the chosen item and follows a new choice', async ({ page }) => {
  await page.goto('/eating-out');
  const knob = '.eat__tabs > .segmented__knob';
  const current = '.eat__tabs [aria-current="page"]';
  await expect(page.locator(knob)).toHaveCount(1);
  await expect.poll(async () => JSON.stringify(await box(page, knob)) === JSON.stringify(await box(page, current))).toBe(true);

  await page.locator('.eat__tabs a[href="/eating-out/menu"]').click();
  await expect(page).toHaveURL(/\/eating-out\/menu$/);
  await expect(page.locator('.eat__tabs a[href="/eating-out/menu"]')).toHaveAttribute('aria-current', 'page');
  await expect(page.locator(knob)).toHaveCount(1);
  await expect.poll(async () => JSON.stringify(await box(page, knob)) === JSON.stringify(await box(page, current))).toBe(true);
  await expect(page.locator(knob)).toHaveAttribute('aria-hidden', 'true');
});

type Frame = { x: number; w: number; h: number };
type MotionWindow = Window & { __frames: Frame[]; __moves: number };

// Taps a link and follows the marker (knob or pill) frame by frame until it has come to rest.
async function glideOf(page: Page, link: string, marker: string): Promise<Frame[]> {
  await page.evaluate(([l, m]) => {
    const w = window as unknown as MotionWindow;
    w.__frames = [];
    const until = performance.now() + 1500;
    const step = () => {
      const r = document.querySelector(m)?.getBoundingClientRect();
      if (r) w.__frames.push({ x: r.x, w: r.width, h: r.height });
      if (performance.now() < until) requestAnimationFrame(step);
    };
    document.querySelector<HTMLElement>(l)!.click();
    requestAnimationFrame(step);
  }, [link, marker] as const);
  await page.waitForTimeout(1600);
  return page.evaluate(() => (window as unknown as MotionWindow).__frames);
}

function expectCleanGlide(frames: Frame[]): void {
  const first = frames[0];
  const end = frames.at(-1)!;
  expect(Math.abs(end.x - first.x)).toBeGreaterThan(20);
  // It travels (frames between start and end) and keeps its height; it may stretch, never shrink.
  expect(frames.some(f => Math.abs(f.x - first.x) > 2 && Math.abs(f.x - end.x) > 2)).toBe(true);
  for (const frame of frames) {
    expect(Math.abs(frame.h - end.h)).toBeLessThan(1.5);
    expect(frame.w).toBeGreaterThan(Math.min(first.w, end.w) - 1.5);
  }
}

test('Segments: the knob keeps its height and never shrinks on its way to the next page', async ({ page }) => {
  await page.goto('/eating-out');
  await expect(page.locator('.eat__tabs > .segmented__knob')).toHaveCount(1);
  expectCleanGlide(await glideOf(page, '.eat__tabs a:last-of-type', '.eat__tabs > .segmented__knob'));
});

test('Tabs: the pill keeps its height and passes under the labels', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name === 'desktop', 'the rail stacks its tabs');
  await page.goto('/');
  expectCleanGlide(await glideOf(page, '.tabbar a[href="/week"]', '.tabbar .nav-item__pill'));
  expect(await page.locator('.tabbar .nav-item.active').evaluate(el => getComputedStyle(el).zIndex)).toBe('-1');
});

test('Segments in an open sheet: the sheet stays, only the knob moves', async ({ page }) => {
  await page.addInitScript(() => {
    const w = window as unknown as MotionWindow;
    w.__moves = 0;
    const start = document.startViewTransition?.bind(document);
    if (start) document.startViewTransition = (arg => { w.__moves++; return start(arg); }) as typeof document.startViewTransition;
  });
  await page.goto('/profile?sheet=darstellung');
  const sheet = page.locator('.settings-sheet:popover-open');
  await expect(sheet).toBeVisible();
  const themes = '.settings-sheet:popover-open nav[aria-labelledby="theme-heading"]';
  await expect(page.locator(`${themes} > .segmented__knob`)).toBeVisible();
  await sheet.getByRole('link', { name: 'Dunkel' }).click();
  await expect(sheet.getByRole('link', { name: 'Dunkel' })).toHaveAttribute('aria-current', 'page');
  await expect(sheet).toBeVisible();
  await expect.poll(async () =>
    JSON.stringify(await box(page, `${themes} > .segmented__knob`)) === JSON.stringify(await box(page, `${themes} > [aria-current="page"]`))).toBe(true);
  expect(await page.evaluate(() => (window as unknown as MotionWindow).__moves)).toBe(0);
});

test('Segments: three text sizes stay on one row on a small phone', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  await page.goto('/profile?sheet=darstellung');
  const sizes = page.locator('.settings-sheet:popover-open .text-size-picker .segmented');
  await expect(sizes.locator('.segmented__knob')).toBeVisible();
  const items = sizes.locator('.segmented__item');
  await expect(items).toHaveCount(3);
  const tops = await items.evaluateAll(els => els.map(el => Math.round(el.getBoundingClientRect().top)));
  expect(new Set(tops).size).toBe(1);
});

test('Menus: "⋯" opens a menu next to its button, on screen, and Escape closes it', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Menü ${testInfo.project.name} ${testInfo.repeatEachIndex}`);
  try {
    await post('/diary/meal', { personId, what: 'Reis' });
    await page.goto(`/diary?person=${personId}`);
    const button = page.locator('.diary-item__more').first();
    await button.click();
    const menu = page.locator('.more-menu:popover-open');
    await expect(menu).toBeVisible();
    await expect(menu.getByRole('button', { name: /Reis/ })).toBeVisible();
    await expect.poll(() => menu.evaluate(el => getComputedStyle(el).transform)).toBe('none');

    const b = (await button.boundingBox())!;
    const m = (await menu.boundingBox())!;
    const viewport = page.viewportSize()!;
    // Right edges line up and the menu starts just below (or ends just above) the button.
    expect(Math.abs(m.x + m.width - (b.x + b.width))).toBeLessThan(2);
    expect(Math.min(Math.abs(m.y - (b.y + b.height)), Math.abs(m.y + m.height - b.y))).toBeLessThan(16);
    expect(m.x).toBeGreaterThanOrEqual(0);
    expect(m.y + m.height).toBeLessThanOrEqual(viewport.height);
    // Its rows are full tap targets.
    for (const row of await menu.locator('.more-row:visible').all()) {
      expect((await row.boundingBox())!.height).toBeGreaterThanOrEqual(44);
    }

    await page.keyboard.press('Escape');
    await expect(page.locator('.more-menu:popover-open')).toHaveCount(0);
    await expect(button).toBeFocused();
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Menus: a button at the left edge keeps its menu on screen', async ({ page }) => {
  await page.goto('/design');
  await page.locator('[popovertarget="ds-more"]').click();
  const menu = page.locator('#ds-more');
  await expect(menu).toBeVisible();
  await expect.poll(() => menu.evaluate(el => getComputedStyle(el).transform)).toBe('none');
  expect((await menu.boundingBox())!.x).toBeGreaterThanOrEqual(0);
});
