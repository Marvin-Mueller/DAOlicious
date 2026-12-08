import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Untick all" clears the ingredients ticked off for a recipe on the recipe page and in the
// cooking mode (they share the ticks per recipe for the browser session). It only shows
// while something is ticked.

const recipe = '/recipe/green-haehnchen-reis';

test('Untick all clears the ticks on the recipe page and in the cooking mode', async ({ page, hasTouch }) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());

  await page.goto(recipe);
  const boxes = page.locator('[data-checks] input[data-check-key]');
  const reset = page.getByRole('button', { name: 'Alle Häkchen weg' });
  await expect(boxes.first()).toBeAttached();
  await expect(reset).toBeHidden();

  await tap(boxes.nth(0).locator('xpath=..'));
  await tap(boxes.nth(1).locator('xpath=..'));
  await expect(boxes.nth(1)).toBeChecked();
  await expect(reset).toBeVisible();
  await expectNoHorizontalScroll(page);

  await tap(reset);
  await expect(boxes.nth(0)).not.toBeChecked();
  await expect(boxes.nth(1)).not.toBeChecked();
  await expect(reset).toBeHidden();
  await page.reload();
  await expect(boxes.nth(0)).not.toBeChecked();
  await expect(reset).toBeHidden();

  // In the cooking mode: tick a line, the button shows on the first screen; clear it there.
  await page.goto(`${recipe}/kochen`);
  const first = page.locator('#schritt-0 [data-cook-check="0"]');
  const cookReset = page.locator('#schritt-0').getByRole('button', { name: 'Alle Häkchen weg' });
  await expect(cookReset).toBeHidden();
  await tap(first);
  await expect(first).toHaveAttribute('aria-pressed', 'true');
  await expect(cookReset).toBeVisible();
  await tap(cookReset);
  await expect(first).toHaveAttribute('aria-pressed', 'false');
  await expect(cookReset).toBeHidden();

  // Back on the recipe page nothing is ticked.
  await page.goto(recipe);
  await expect(boxes.nth(0)).not.toBeChecked();
  await expect(reset).toBeHidden();
});
