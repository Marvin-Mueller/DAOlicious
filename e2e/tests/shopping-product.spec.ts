import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Our product" in the item sheet (wish 11c): the signpost next to an open line opens the
// sheet, the household types the product it buys, and the line shows it. Opening the sheet
// again puts the product in; saving it empty removes it. Shared list, so phone run only.

test('Our product: set in the item sheet, shown on the line, removed when saved empty', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf');
  const item = `Hafermilch ${Date.now()}`;
  await page.locator('#shop-add-name').fill(item);
  await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());

  const opener = page.getByRole('button', { name: `${item}: Abteilung und Produkt` });
  await opener.click();
  const sheet = page.locator('#shop-move');
  await expect(sheet).toBeVisible();
  const field = sheet.getByLabel('Produkt', { exact: true });
  await expect(field).toHaveValue('');
  await field.fill('Oatly Barista 1 l');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Produkt speichern' }).click());

  await expect(sheet).toBeHidden();
  const line = page.locator('.shop-item', { hasText: item });
  await expect(line).toContainText('Unser Produkt: Oatly Barista 1 l');

  // Opening the sheet again shows the product to edit; saving it empty removes it.
  await opener.click();
  await expect(sheet).toBeVisible();
  await expect(field).toHaveValue('Oatly Barista 1 l');
  await expectNoHorizontalScroll(page);
  await field.fill('');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Produkt speichern' }).click());
  await expect(sheet).toBeHidden();
  await expect(line).not.toContainText('Unser Produkt');
  expect(errors).toEqual([]);

  await afterPost(page, () => line.click());
});
