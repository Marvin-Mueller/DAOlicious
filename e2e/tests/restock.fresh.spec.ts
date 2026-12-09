import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Wish 47b (docs/plans/restock.md points 2 to 4): "Immer im Haus" in the item sheet of "Zu Hause";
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
  await expect(row).toHaveCount(0);

  await page.goto('/einkauf');
  const line = page.locator('.shop-item', { hasText: 'Hafercreme' });
  await expect(line).toBeVisible();
  await expect(line.locator('[data-restock-note]')).toHaveText('Nachkaufen');
  expect(errors).toEqual([]);
});
