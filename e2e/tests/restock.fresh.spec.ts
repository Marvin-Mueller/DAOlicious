import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Wish 47b (docs/features/restock.md points 2 to 4): "Immer im Haus" in the item sheet of "Zu Hause";
// once the item is used up it is back on the shopping list by itself, marked "Nachkaufen".
// Fresh household (*.fresh.spec.ts): the list and the pantry change.
test('A staple goes back on the list when it is used up', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf/zuhause');
  await page.locator('#pantry-add-name').fill('Hafercreme');
  await afterPost(page, () => page.getByRole('button', { name: 'Zu Hause eintragen' }).click());
  const row = page.getByRole('button', { name: /^Hafercreme: / });
  await expect(row).toBeVisible();

  await row.click();
  const sheet = page.locator('.pantry-sheet:popover-open');
  const staple = sheet.getByRole('switch', { name: /Immer im Haus/ });
  await expect(staple).not.toBeChecked();
  await sheet.locator('label.toggle', { hasText: 'Immer im Haus' }).click();
  await expect(staple).toBeChecked();
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => sheet.getByRole('button', { name: 'Speichern' }).click());
  await expect(page.locator('.pantry-sheet:popover-open')).toHaveCount(0);

  // The switch stays on when the sheet opens again.
  await row.click();
  const again = page.locator('.pantry-sheet:popover-open');
  await expect(again.getByRole('switch', { name: /Immer im Haus/ })).toBeChecked();
  await afterPost(page, () => again.getByRole('button', { name: 'Aufgebraucht' }).click());
  // Used up, it stays as a muted staple row (47b part 2) and the line is on the list.
  await expect(page.locator('.pantry-item:not([data-absent-staple])', { hasText: 'Hafercreme' })).toHaveCount(0);
  await expect(page.locator('[data-absent-staple]', { hasText: 'Hafercreme' })).toContainText('Nicht da · steht auf der Liste');

  await page.goto('/einkauf');
  const line = page.locator('.shop-item', { hasText: 'Hafercreme' });
  await expect(line).toBeVisible();
  await expect(line.locator('[data-restock-note]')).toHaveText('Nachkaufen');
  expect(errors).toEqual([]);
});

// Wish 47b part 2: the same switch in the list's item sheet; a staple that is not at home shows
// muted as "Nicht da" on "Zu Hause", and its sheet takes it off again.
test('A staple marked on the list shows as "Nicht da" at home', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf');
  await page.locator('#shop-add-name').fill('Reisnudeln');
  await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
  await page.getByRole('button', { name: /Reisnudeln/ }).and(page.locator('.shop-move__open')).click();
  const sheet = page.locator('.shop-move:popover-open');
  const staple = sheet.getByRole('switch', { name: /Immer im Haus/ });
  await expect(staple).not.toBeChecked();
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => sheet.locator('label.toggle', { hasText: 'Immer im Haus' }).click());
  await expect(page.locator('.shop-move:popover-open')).toHaveCount(0);

  // Opened again, the switch is on.
  await page.getByRole('button', { name: /Reisnudeln/ }).and(page.locator('.shop-move__open')).click();
  await expect(page.locator('.shop-move:popover-open').getByRole('switch', { name: /Immer im Haus/ })).toBeChecked();
  await page.keyboard.press('Escape');

  await page.goto('/einkauf/zuhause');
  const row = page.locator('[data-absent-staple]', { hasText: 'Reisnudeln' });
  await expect(row).toContainText('Nicht da · steht auf der Liste');
  await row.click();
  const absent = page.locator('.pantry-sheet:popover-open');
  await expect(absent.getByRole('switch', { name: /Immer im Haus/ })).toBeChecked();
  await afterPost(page, () => absent.locator('label.toggle', { hasText: 'Immer im Haus' }).click());
  await expect(page.locator('[data-absent-staple]', { hasText: 'Reisnudeln' })).toHaveCount(0);
  expect(errors).toEqual([]);
});

// Wish 47b part 2: a staple that is neither at home nor open on the list offers "Auf die Liste"
// in its sheet; one tap puts it on the list, marked "Nachkaufen".
test('A missing staple goes on the list from its sheet at home', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf');
  await page.locator('#shop-add-name').fill('Kokosmilch');
  await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
  await page.getByRole('button', { name: /Kokosmilch/ }).and(page.locator('.shop-move__open')).click();
  const sheet = page.locator('.shop-move:popover-open');
  await afterPost(page, () => sheet.locator('label.toggle', { hasText: 'Immer im Haus' }).click());
  await expect(page.locator('.shop-move:popover-open')).toHaveCount(0);
  // Ticked off (bought, not put away): no longer open on the list, not at home either.
  await afterPost(page, () => page.locator('.shop-item', { hasText: 'Kokosmilch' }).click());

  await page.goto('/einkauf/zuhause');
  const row = page.locator('[data-absent-staple]', { hasText: 'Kokosmilch' });
  await expect(row).toContainText('Nicht da');
  await expect(row).not.toContainText('steht auf der Liste');
  await row.click();
  const absent = page.locator('.pantry-sheet:popover-open');
  const toList = absent.getByRole('button', { name: 'Auf die Liste' });
  await expect(toList).toBeVisible();
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => toList.click());
  await expect(page.locator('.pantry-sheet:popover-open')).toHaveCount(0);
  await expect(page.locator('[data-absent-staple]', { hasText: 'Kokosmilch' })).toContainText('Nicht da · steht auf der Liste');

  await page.goto('/einkauf');
  const line = page.locator('.shop-item[aria-pressed="false"]', { hasText: 'Kokosmilch' });
  await expect(line.locator('[data-restock-note]')).toHaveText('Nachkaufen');
  expect(errors).toEqual([]);
});

// Wish 47b part 3 (ADR 0017): without a connection the list sheet's switch waits on the phone
// as an explicit state and reaches the household with the next sync.
test('A staple marked on the list offline is kept once back online', async ({ page, context }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error' && !/net::ERR_INTERNET_DISCONNECTED|Failed to fetch/.test(m.text())) errors.push(m.text()); });

  await page.goto('/einkauf');
  await page.locator('#shop-add-name').fill('Dinkelnudeln');
  await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  await page.reload({ waitUntil: 'load' });
  await page.waitForTimeout(500);

  await context.setOffline(true);
  const open = page.getByRole('button', { name: /Dinkelnudeln/ }).and(page.locator('.shop-move__open'));
  await open.click();
  const sheet = page.locator('.shop-move:popover-open');
  await expect(sheet.getByRole('switch', { name: /Immer im Haus/ })).not.toBeChecked();
  await sheet.locator('label.toggle', { hasText: 'Immer im Haus' }).click();
  await expect(page.locator('.shop-move:popover-open')).toHaveCount(0);
  await expect(page.locator('[data-shop-pending]')).toBeVisible();

  // Opened again on the phone, the switch shows what was set.
  await open.click();
  await expect(page.locator('.shop-move:popover-open').getByRole('switch', { name: /Immer im Haus/ })).toBeChecked();
  await page.keyboard.press('Escape');

  await context.setOffline(false);
  await expect(page.locator('[data-shop-pending]')).toBeHidden();
  await expect.poll(() => page.evaluate(() => localStorage.getItem('dao-shop-staples'))).toBeNull();

  // The household has it now: the list sheet shows it from the server, "Zu Hause" lists it.
  await page.reload();
  await open.click();
  await expect(page.locator('.shop-move:popover-open').getByRole('switch', { name: /Immer im Haus/ })).toBeChecked();
  await page.keyboard.press('Escape');
  await page.goto('/einkauf/zuhause');
  await expect(page.locator('[data-absent-staple]', { hasText: 'Dinkelnudeln' })).toContainText('Nicht da · steht auf der Liste');
  expect(errors).toEqual([]);
});
