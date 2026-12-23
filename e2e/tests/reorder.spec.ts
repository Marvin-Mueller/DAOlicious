import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { dragRow } from './drag-row';
import type { Locator, Page } from '@playwright/test';

// The rows of the recipe form move by their grip (js/pages/reorder.js, js/recipe-rows.js): by
// drag, by a tap on two grips, and by arrow keys. Read-only: nothing is saved. The other list
// with a grip, the walking order, is in walk-order.spec.ts.

const open = async (page: Page) => {
  await page.goto('/recipe/yellow-kartoffelstock/edit');
  const list = page.locator('[data-rows="Ingredient"] [data-rows-list]');
  await expect(list.locator('[data-reorder-grip]').first()).toBeVisible();
  const fields = list.locator('[data-row-field]');
  return { grips: list.locator('[data-reorder-grip]'), fields, texts: () => fields.evaluateAll(all => all.map(f => (f as HTMLInputElement).value)) };
};
const names = (fields: Locator) => fields.evaluateAll(all => all.map(f => (f as HTMLInputElement).name));

test('Dragging the first ingredient below the third moves it, and the numbering follows', async ({ page }) => {
  const { grips, fields, texts } = await open(page);
  const before = await texts();
  await dragRow(page, grips.nth(0), grips.nth(2));
  await expect.poll(texts).toEqual([before[1], before[2], before[0], ...before.slice(3)]);
  expect(await names(fields)).toEqual(before.map((_, i) => `Form.IngredientRows[${i}]`));
  await expect(grips.nth(2)).toHaveAccessibleName('Zutat 3 verschieben');
  await expectNoHorizontalScroll(page);
});

test('Without dragging: two taps or the arrow keys move a row, and the focus goes with it', async ({ page }) => {
  const { grips, fields, texts } = await open(page);
  const before = await texts();
  await grips.nth(0).click();
  await expect(grips.nth(0)).toHaveAttribute('aria-pressed', 'true');
  await grips.nth(1).click();
  expect(await texts()).toEqual([before[1], before[0], ...before.slice(2)]);
  await expect(grips.nth(1)).toBeFocused();
  await expect(page.locator('[data-reorder-grip][aria-pressed="true"]')).toHaveCount(0);

  await page.keyboard.press('ArrowUp');
  expect(await texts()).toEqual(before);
  await expect(grips.nth(0)).toBeFocused();
  await page.keyboard.press('ArrowUp'); // already first
  expect(await texts()).toEqual(before);
  expect(await names(fields)).toEqual(before.map((_, i) => `Form.IngredientRows[${i}]`));
});

test('A lifted step does not count itself: the steps keep their numbers while it is carried', async ({ page }) => {
  await open(page);
  const list = page.locator('[data-rows="Step"] [data-rows-list]');
  const grip = list.locator('[data-reorder-grip]').first();
  await grip.scrollIntoViewIfNeeded();
  const box = (await grip.boundingBox())!;
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
  await page.mouse.down();
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2 + 20, { steps: 5 });
  const lifted = list.locator('.is-lifted');
  await expect(lifted).toHaveCSS('counter-increment', 'none');
  expect(await lifted.evaluate(el => getComputedStyle(el, '::before').visibility)).toBe('hidden');
  await page.mouse.up();
  await expect(lifted).toHaveCount(0);
});
