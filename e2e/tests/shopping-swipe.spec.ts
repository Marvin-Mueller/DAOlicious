import { test, expect, afterPost } from './fixtures';

// Swipe right to tick (prototype, js/swipe-tick.js): the open line scrolls sideways over the
// "Erledigt" underlay; coming to rest there ticks it off like a tap.
test('A line swiped onto "Erledigt" is ticked off', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'one shared list, phone run only');
  const item = `Wischtest ${Date.now()}`;
  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(item);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());

  const swipe = page.locator('[data-swipe-tick]', { hasText: item });
  await expect(swipe.locator('.shop-swipe__under')).toHaveAttribute('aria-hidden', 'true');
  await afterPost(page, () => swipe.evaluate(r => { r.scrollLeft = -r.scrollWidth; }));

  await expect(page.locator('form[action="/shopping/tick"] button', { hasText: item })).toHaveAttribute('aria-pressed', 'true');
});
