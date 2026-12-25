import { test, expect } from './fixtures';
import { recordRows, played, addToPantry, usedUp } from './list-motion-pantry';

// js/list-motion.js on a list that goes with its last row: only the fresh household has an empty pantry.
test('Pantry: what comes back after the page was empty is new again', async ({ page }) => {
  await recordRows(page);
  const name = `Reis ${Date.now()}`;
  const grown = async () => (await played(page)).filter(r => r.grew).length;

  await page.goto('/shopping/pantry');
  await expect(page.locator('[data-moves]')).toHaveCount(0);
  await addToPantry(page, name);
  const first = await grown();
  expect(first).toBeGreaterThan(0);

  await usedUp(page, name);
  await expect(page.locator('[data-moves]')).toHaveCount(0);
  await addToPantry(page, name);
  expect(await grown()).toBe(2 * first);

  await usedUp(page, name);
});
