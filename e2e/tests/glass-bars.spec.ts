import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Glass bars (wish 49b, ADR 0077): the bars are translucent over the page, the active tab
// sits on a pill, and back on a detail page is one round button that still names its
// destination for screen readers.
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
  if (isMobile) {
    // Phone: in the top bar in place of the logo, not on a row of its own above the page.
    const bar = await page.locator('header.topbar').boundingBox();
    expect(box!.y).toBeGreaterThanOrEqual(bar!.y);
    expect(box!.y + box!.height).toBeLessThanOrEqual(bar!.y + bar!.height + 1);
    await expect(page.locator('header.topbar .brand')).toBeHidden();
  }

  await back.click();
  await expect(page).toHaveURL(/\/$/);
  await expect(page.locator('h1')).toBeVisible();
});

test('Tab bar: glass over the page and a pill on the active tab', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'the tab bar shows on phones only');
  await page.goto('/woche');
  const bar = page.locator('nav.tabbar');
  // Translucent tint: the page shows through (alpha below 1), unless the browser asked
  // for reduced transparency.
  const bg = await bar.evaluate(el => getComputedStyle(el).backgroundColor);
  expect(bg).toMatch(/rgba\(.+, 0\.\d+\)/);

  const active = bar.locator('.nav-item.active');
  await expect(active).toHaveCount(1);
  await expect(active).toHaveAttribute('href', '/woche');
  const pill = await active.evaluate(el => getComputedStyle(el).backgroundColor);
  expect(pill).not.toBe('rgba(0, 0, 0, 0)');
  const other = await bar.locator('.nav-item:not(.active)').first().evaluate(el => getComputedStyle(el).backgroundColor);
  expect(other).toBe('rgba(0, 0, 0, 0)');

  // Tapping another tab moves the pill.
  await bar.locator('a[href="/einkauf"]').click();
  await expect(page).toHaveURL(/\/einkauf$/);
  await expect(page.locator('nav.tabbar .nav-item.active')).toHaveAttribute('href', '/einkauf');
});
