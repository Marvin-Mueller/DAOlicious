import { test, expect, expectNoHorizontalScroll } from './fixtures';
import type { Page } from '@playwright/test';

// "Move to another department" on the shopping list: the signpost next to an open line opens
// one sheet, a tap on a department moves the line under that heading. The list is shared
// server state, so only the phone run taps it.

async function afterPost(page: Page, action: () => Promise<void>): Promise<void> {
  const done = page.evaluate(() => new Promise<void>(resolve => {
    (window as unknown as { Blazor: { addEventListener: (e: string, f: () => void) => void } })
      .Blazor.addEventListener('enhancedload', () => resolve());
  }));
  await action();
  await done;
}

test('Move a line: the sheet names the line, and the line lands under the new heading', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf');
  const stamp = Date.now();
  const item = `Kerzen ${stamp}`;
  const anchor = `Batterien ${stamp}`;
  for (const [name, department] of [[anchor, 'other'], [item, 'other']]) {
    await page.locator('#shop-add-name').fill(name);
    await page.getByLabel('Abteilung', { exact: true }).selectOption(department);
    await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
  }

  await page.getByRole('button', { name: `${item} in eine andere Abteilung verschieben` }).click();
  const sheet = page.locator('#shop-move');
  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('heading')).toHaveText(`„${item}“ verschieben nach`);
  // The department the line sits in now is marked.
  await expect(sheet.locator('[aria-current]')).toHaveAttribute('data-department', 'other');

  await afterPost(page, () => sheet.getByRole('button', { name: 'Tiefkühl' }).click());

  await expect(sheet).toBeHidden();
  const frozen = page.locator('.shop-group', { has: page.locator('#shop-dept-frozen') });
  await expect(frozen.getByText(item)).toBeVisible();
  // The other line stays where it was.
  await expect(frozen.getByText(anchor)).toHaveCount(0);
  await expectNoHorizontalScroll(page);
  expect(errors).toEqual([]);

  // Tidy up: tick both off (other specs share the list, so nothing is removed).
  for (const name of [item, anchor]) {
    await afterPost(page, () => page.locator('.shop-item', { hasText: name }).click());
  }
});

test('A moved own item lands in the same department when added again on "automatic"', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf');
  const item = `Lampions ${Date.now()}`;
  const add = async (department: string) => {
    await page.locator('#shop-add-name').fill(item);
    await page.getByLabel('Abteilung', { exact: true }).selectOption(department);
    await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
  };
  await add('other');

  await page.getByRole('button', { name: `${item} in eine andere Abteilung verschieben` }).click();
  await afterPost(page, () => page.locator('#shop-move').getByRole('button', { name: 'Tiefkühl' }).click());

  // Bought and cleared away, then needed again next week.
  await afterPost(page, () => page.locator('.shop-item', { hasText: item }).click());
  await page.locator('.shop-done__summary').click();
  await afterPost(page, () => page.locator('form[action="/einkauf/erledigte-entfernen"] button').click());
  await expect(page.locator('.shop-item', { hasText: item })).toHaveCount(0);
  await add('');

  // The list may hold this line alone (no headings then): the move sheet marks its department.
  await page.getByRole('button', { name: `${item} in eine andere Abteilung verschieben` }).click();
  const sheet = page.locator('#shop-move');
  await expect(sheet.locator('[aria-current]')).toHaveAttribute('data-department', 'frozen');
  await page.keyboard.press('Escape');
  await expect(sheet).toBeHidden();
  expect(errors).toEqual([]);

  // Tidy up: tick it off and clear it away again.
  await afterPost(page, () => page.locator('.shop-item', { hasText: item }).click());
  await page.locator('.shop-done__summary').click();
  await afterPost(page, () => page.locator('form[action="/einkauf/erledigte-entfernen"] button').click());
  await expect(page.locator('.shop-item', { hasText: item })).toHaveCount(0);
});
