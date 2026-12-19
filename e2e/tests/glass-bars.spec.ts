import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Glass bars (wish 49b, ADR 0077): the bars are translucent over the page, the tab bar floats
// as a round pill, the active tab sits on a pill, and back on a detail page is one round
// button that still names its destination for screen readers.
test('Recipe: the round back button returns to the list', async ({ page, isMobile }) => {
  await page.goto('/recipe/yellow-pasta-cremefraiche');
  const back = page.locator('a.back-link');
  await expect(back).toHaveAccessibleName('Rezepte');
  const box = await back.boundingBox();
  expect(box).not.toBeNull();
  expect(box!.width).toBeGreaterThanOrEqual(44);
  expect(Math.abs(box!.width - box!.height)).toBeLessThan(1);
  expect(await back.evaluate(el => getComputedStyle(el).borderRadius)).toBe('50%');
  await expectNoHorizontalScroll(page);
  // Photo first: no app bar on the recipe page, the button sits on the photo's top left,
  // save and "⋯" on its top right.
  await expect(page.locator('header.topbar')).toBeHidden();
  const hero = (await page.locator('.recipe-hero').boundingBox())!;
  expect(box!.y).toBeGreaterThanOrEqual(hero.y);
  expect(box!.y + box!.height).toBeLessThan(hero.y + hero.height / 2);
  const more = (await page.locator('.recipe__bar .more-btn').boundingBox())!;
  expect(Math.abs(more.y - box!.y)).toBeLessThan(1);
  expect(more.x).toBeGreaterThan(box!.x + hero.width / 2);
  if (isMobile) expect(hero.y).toBeLessThanOrEqual(0); // up to the top edge, under the status bar

  await back.click();
  await expect(page).toHaveURL(/\/$/);
  await expect(page.locator('h1')).toBeVisible();
});

test('Tab bar: glass over the page and a pill on the active tab', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'the tab bar shows on phones only');
  await page.goto('/week');
  const bar = page.locator('nav.tabbar');
  // Translucent tint: the page shows through (alpha below 1), unless the browser asked
  // for reduced transparency.
  const bg = await bar.evaluate(el => getComputedStyle(el).backgroundColor);
  expect(bg).toMatch(/rgba\(.+, 0\.\d+\)/);
  // Liquid glass: the bar floats, inset from the sides and lifted off the bottom, fully round.
  const box = (await bar.boundingBox())!;
  const viewport = page.viewportSize()!;
  expect(box.x).toBeGreaterThan(0);
  expect(box.y + box.height).toBeLessThan(viewport.height);
  expect(parseFloat(await bar.evaluate(el => getComputedStyle(el).borderTopLeftRadius))).toBeGreaterThanOrEqual(box.height / 2);

  const active = bar.locator('.nav-item.active');
  await expect(active).toHaveCount(1);
  await expect(active).toHaveAttribute('href', '/week');
  // The pill is its own element, so a tab change can slide it over (view transition).
  const pill = await active.locator('.nav-item__pill').evaluate(el => getComputedStyle(el).backgroundColor);
  expect(pill).not.toBe('rgba(0, 0, 0, 0)');
  await expect(bar.locator('.nav-item__pill')).toHaveCount(1);
  const other = await bar.locator('.nav-item:not(.active)').first().evaluate(el => getComputedStyle(el).backgroundColor);
  expect(other).toBe('rgba(0, 0, 0, 0)');

  // Tapping another tab moves the pill.
  await bar.locator('a[href="/shopping"]').click();
  await expect(page).toHaveURL(/\/shopping$/);
  await expect(page.locator('nav.tabbar .nav-item.active')).toHaveAttribute('href', '/shopping');
});

// Redesign (ADR 0085): the top bar is a scroll edge, not a glass slab, and buttons are
// neutral so the traffic light stays the only loud colour.
test('Top bar is a scroll edge and the primary button is ink', async ({ page }) => {
  await page.goto('/week');
  const bar = page.locator('header.topbar');
  expect(await bar.evaluate(el => getComputedStyle(el).backgroundColor)).toBe('rgba(0, 0, 0, 0)');
  const mask = await bar.evaluate(el => getComputedStyle(el, '::before').maskImage || getComputedStyle(el, '::before').webkitMaskImage);
  expect(mask).toContain('gradient');

  // A probe painted with the ink token gives the colour to compare with.
  const ink = await page.evaluate(() => {
    const probe = document.createElement('div');
    probe.style.background = 'var(--color-ink)';
    document.body.append(probe);
    const colour = getComputedStyle(probe).backgroundColor;
    probe.remove();
    return colour;
  });
  const primary = page.locator('.btn--primary').first();
  if (await primary.count()) {
    expect(await primary.evaluate(el => getComputedStyle(el).backgroundColor)).toBe(ink);
  }
});
