import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Action dock on the recipe page (css/section-dock.css): Kochen · Einplanen · Liste on one
// floating glass pill. On phones it replaces the tab bar; Einplanen opens the plan sheet,
// Liste puts the recipe on the shopping list and turns into a check.
test('Recipe: the action dock replaces the tab bar and plans, shops and cooks', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'the tab bar gives way on phones only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/recipe/yellow-pasta-cremefraiche');
  const dock = page.getByRole('group', { name: 'Aktionen' });
  await expect(dock).toBeVisible();
  await expect(page.locator('nav.tabbar')).toBeHidden();

  // A floating pill: inset from both sides and lifted off the bottom edge (once it has risen in).
  const viewport = page.viewportSize()!;
  await expect.poll(async () => {
    const b = (await dock.boundingBox())!;
    return viewport.height - (b.y + b.height);
  }).toBeGreaterThan(4);
  const box = (await dock.boundingBox())!;
  expect(box.x).toBeGreaterThan(4);
  expect(viewport.width - (box.x + box.width)).toBeGreaterThan(4);
  await expectNoHorizontalScroll(page);

  // Einplanen opens the plan sheet over the page; Done-less: × closes it.
  await dock.getByRole('button', { name: 'Einplanen' }).click();
  const sheet = page.locator('#plan-sheet');
  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('button', { name: 'Planen' })).toBeVisible();
  await sheet.getByRole('button', { name: 'Schliessen' }).click();
  await expect(sheet).toBeHidden();

  // The last part of the page is not covered by the pill.
  const last = page.locator('.recipe__categories');
  const dockBox = (await dock.boundingBox())!;
  await expect.poll(async () => {
    await page.evaluate(() => window.scrollTo({ top: document.documentElement.scrollHeight, behavior: 'instant' }));
    const b = (await last.boundingBox())!;
    return b.y + b.height;
  }).toBeLessThanOrEqual(dockBox.y);

  // Cooking opens the cooking mode.
  await dock.getByRole('link', { name: 'Kochen' }).click();
  await expect(page).toHaveURL(/\/cook/);
  await page.goBack();
  await expect(page).toHaveURL(/\/recipe\/yellow-pasta-cremefraiche$/);

  // Back to the list: the full tab bar is back, the pill is gone.
  await page.locator('a.back-link').click();
  await expect(page).toHaveURL(/\/$/);
  await expect(page.locator('nav.tabbar')).toBeVisible();
  await expect(page.locator('.section-dock')).toHaveCount(0);
  expect(errors).toEqual([]);
});

test('Recipe: on wide screens the dock floats right of the rail', async ({ page, isMobile }) => {
  test.skip(isMobile, 'desktop only');
  await page.goto('/recipe/yellow-pasta-cremefraiche');
  const dock = page.getByRole('group', { name: 'Aktionen' });
  await expect(dock).toBeVisible();
  const rail = (await page.locator('nav.tabbar').boundingBox())!;
  const box = (await dock.boundingBox())!;
  expect(box.x).toBeGreaterThan(rail.x + rail.width);
});

test('Recipe: a time in a step starts its timer as a pill above the dock, a tap ends it', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelgratin');
  const chip = page.locator('.steps__item .timer-chip').first();
  await expect(chip).toHaveText(/Minuten/);
  await chip.click();
  await expect(page).toHaveURL(/\/recipe\/yellow-kartoffelgratin$/); // stays on the recipe
  const pill = page.locator('.recipe__timers .cook-timer');
  await expect(pill).toHaveCount(1);
  await expect(pill.locator('.cook-timer__left')).toHaveText(/^\d+:\d{2}$/);
  // Above the dock, not over it.
  const dock = (await page.getByRole('group', { name: 'Aktionen' }).boundingBox())!;
  expect((await pill.boundingBox())!.y + (await pill.boundingBox())!.height).toBeLessThanOrEqual(dock.y);
  await pill.locator('.cook-timer__open').click();
  await expect(pill).toHaveCount(0);
  await expect(page.locator('.recipe__timers')).toBeHidden();
});
