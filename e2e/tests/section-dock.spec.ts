import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Jump bar on the recipe page (wish 49e, css/section-dock.css, js/section-dock.js): on a
// detail page the tab bar gives way to a floating glass pill with the verdict, the
// ingredients, the steps and cooking; a tap jumps to the section and marks where you are.
// Back on a main place the full tab bar returns.
test('Recipe: the jump bar replaces the tab bar and jumps to the sections', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'the jump bar shows on phones only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/recipe/yellow-pasta-cremefraiche');
  const dock = page.getByRole('navigation', { name: 'Auf dieser Seite' });
  await expect(dock).toBeVisible();
  await expect(page.locator('nav.tabbar')).toBeHidden();
  await expect(dock.locator('.verdict')).toHaveText('Mit Anpassung');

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

  // Steps: the heading comes up below the top bar, the bar marks it, no history entry.
  const before = await page.evaluate(() => history.length);
  await dock.getByRole('link', { name: 'Schritte' }).click();
  const steps = page.getByRole('heading', { name: 'Zubereitung' });
  await expect(steps).toBeInViewport();
  await expect(dock.getByRole('link', { name: 'Schritte' })).toHaveAttribute('aria-current', 'location');
  expect(await page.evaluate(() => history.length)).toBe(before);
  await expect(page.locator('#zubereitung')).toBeFocused();

  // Ingredients, then the verdict: the mark follows.
  await dock.getByRole('link', { name: 'Zutaten' }).click();
  await expect(page.getByRole('heading', { name: 'Zutaten' })).toBeInViewport();
  await expect(dock.getByRole('link', { name: 'Zutaten' })).toHaveAttribute('aria-current', 'location');
  await dock.locator('.section-dock__verdict').click();
  await expect(page.locator('#warum')).toBeInViewport();

  // The last line of the page is not covered by the pill.
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  // The last section of the recipe page (videos follow only when one is linked).
  const last = page.locator('#vertragen');
  const dockBox = (await dock.boundingBox())!;
  // Polled: the page may still be gliding to the end, or grow once late parts arrive.
  await expect.poll(async () => {
    await page.evaluate(() => window.scrollTo({ top: document.documentElement.scrollHeight, behavior: 'instant' }));
    const box = (await last.boundingBox())!;
    return box.y + box.height;
  }).toBeLessThanOrEqual(dockBox.y);

  // Cooking opens the cooking mode.
  await dock.getByRole('link', { name: 'Kochen' }).click();
  await expect(page).toHaveURL(/\/kochen/);
  await page.goBack();
  await expect(page).toHaveURL(/\/recipe\/yellow-pasta-cremefraiche$/);

  // Back to the list: the full tab bar is back, the pill is gone.
  await page.locator('a.back-link').click();
  await expect(page).toHaveURL(/\/$/);
  await expect(page.locator('nav.tabbar')).toBeVisible();
  await expect(page.locator('.section-dock')).toHaveCount(0);
  expect(errors).toEqual([]);
});

test('Recipe: no jump bar on wide screens, where ingredients and steps stand side by side', async ({ page, isMobile }) => {
  test.skip(isMobile, 'desktop only');
  await page.goto('/recipe/yellow-pasta-cremefraiche');
  await expect(page.locator('.section-dock')).toBeHidden();
});
