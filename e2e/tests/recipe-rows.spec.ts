import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Recipe form rows (prototype "bearbeiten"): one row per ingredient, "+" adds one, "×" removes
// one, and the names stay numbered without gaps. Read-only: nothing is saved.
test('Ingredient rows add and remove, and keep their numbering', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelstock/edit');
  const rows = page.locator('[data-rows="Ingredient"] [data-row-field]');
  const before = await rows.count();

  await page.locator('[data-rows="Ingredient"] [data-row-add]').click();
  await expect(rows).toHaveCount(before + 1);
  await expect(rows.last()).toBeFocused();
  await rows.last().fill('1 Prise Muskat');

  await page.locator('[data-rows="Ingredient"] [data-row-remove]').first().click();
  await expect(rows).toHaveCount(before);
  const names = await rows.evaluateAll(fields => fields.map(f => (f as HTMLInputElement).name));
  expect(names).toEqual(names.map((_, i) => `Form.IngredientRows[${i}]`));
  await expect(rows.last()).toHaveValue('1 Prise Muskat');
  // Enter goes on to a new ingredient; it does not send the form.
  await rows.last().press('Enter');
  await expect(rows).toHaveCount(before + 1);
  await expect(rows.last()).toBeFocused();
  await expect(page).toHaveURL(/\/edit$/);
  await expectNoHorizontalScroll(page);
});

const paste = (field: import('@playwright/test').Locator, text: string) => field.evaluate((f, t) => {
  const data = new DataTransfer();
  data.setData('text/plain', t);
  f.dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }));
}, text);

test('"×" near the top of a long list keeps the place and focuses the row that moved up', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelstock/edit');
  const rows = page.locator('[data-rows="Ingredient"] [data-row-field]');
  await paste(rows.last(), Array.from({ length: 20 }, (_, i) => `${i + 1} g Zutat ${i + 1}`).join('\n'));
  await rows.nth(1).scrollIntoViewIfNeeded();
  const third = await rows.nth(2).inputValue();
  const y = await page.evaluate(() => window.scrollY);
  await page.locator('[data-rows="Ingredient"] [data-row-remove]').nth(1).click();
  const removes = page.locator('[data-rows="Ingredient"] [data-row-remove]');
  await expect(removes.nth(1)).toBeFocused();
  await expect(rows.nth(1)).toHaveValue(third);
  await expect(rows.nth(1)).toHaveAttribute('aria-label', 'Zutat 2');
  await expect(removes.nth(1)).toHaveAttribute('aria-label', 'Zutat 2 entfernen');
  expect(Math.abs(await page.evaluate(() => window.scrollY) - y)).toBeLessThan(80);
});

test('Enter in a step starts a new step right below; Shift+Enter does too, a step has no line breaks', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelstock/edit');
  const steps = page.locator('[data-rows="Step"] [data-row-field]');
  const before = await steps.count();
  const second = await steps.nth(1).inputValue();
  await steps.first().press('End');
  await steps.first().press('Enter');
  await expect(steps).toHaveCount(before + 1);
  await expect(steps.nth(1)).toBeFocused();
  await expect(steps.nth(1)).toHaveValue('');
  await expect(steps.nth(2)).toHaveValue(second);
  await steps.nth(1).pressSequentially('Neu');
  await steps.nth(1).press('Shift+Enter');
  await expect(steps).toHaveCount(before + 2);
  await expect(steps.nth(1)).toHaveValue('Neu');
  await expect(steps.nth(2)).toBeFocused();
});

test('Pasting a list over a selection replaces it; one word with a line break stays in the row', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelstock/edit');
  const rows = page.locator('[data-rows="Ingredient"] [data-row-field]');
  const first = rows.first();
  const old = await first.inputValue();
  await first.selectText();
  await paste(first, '100 ml Milch\n50 g Butter');
  await expect(first).toHaveValue('100 ml Milch');
  await expect(rows.nth(1)).toHaveValue('50 g Butter');
  expect(await rows.evaluateAll(f => f.map(x => (x as HTMLInputElement).value))).not.toContain(old);

  const last = rows.last();
  await last.fill('500 g ');
  await last.press('End');
  const count = await rows.count();
  await paste(last, 'Mehl\n');
  await expect(rows).toHaveCount(count);
  await expect(last).toHaveValue('500 g Mehl');
});
