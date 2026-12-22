import { test, expect, expectNoHorizontalScroll, afterPost, openItem } from './fixtures';

// "Move to another department" on the shopping list: "Artikel anpassen" shows a button on each open
// line that opens the item sheet, a tap on a department moves the line under that heading. The list is shared
// server state, so only the phone run taps it.

test('Move a line: the sheet names the line, and the line lands under the new heading', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/shopping');
  const stamp = Date.now();
  const item = `Kerzen ${stamp}`;
  const anchor = `Batterien ${stamp}`;
  for (const [name, department] of [[anchor, 'other'], [item, 'other']]) {
    await page.locator('#shop-add-name').fill(name);
    await page.getByLabel('Abteilung', { exact: true }).selectOption(department);
    await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  }

  await openItem(page, item);
  const sheet = page.locator('#shop-move');
  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('heading', { level: 2 })).toHaveText(item);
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

  // "Fertig" ends adjusting: the rows are just the items again.
  await expect(page.locator('.shop-move__open').first()).toBeVisible();
  await page.locator('.shop-edit__done').click();
  await expect(page.locator('.page-header__tools > [popovertarget="shop-more"]')).toBeFocused();
  await expect(page.locator('.shop-move__open').filter({ visible: true })).toHaveCount(0);

  // Tidy up: tick both off (other specs share the list, so nothing is removed).
  for (const name of [item, anchor]) {
    await afterPost(page, () => page.locator('.shop-item', { hasText: name }).click());
  }
});

test('Forget a remembered aisle: the sheet names it, and after "Forget" it is gone', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/shopping');
  const item = `Lampions ${Date.now()}`;
  await page.locator('#shop-add-name').fill(item);
  await page.getByLabel('Abteilung', { exact: true }).selectOption('frozen');
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());

  // Picked by hand, so remembered: the sheet says where it goes next time.
  const opener = page.getByRole('button', { name: `${item}: Abteilung und Produkt` });
  await openItem(page, item);
  const sheet = page.locator('#shop-move');
  const forget = sheet.locator('form[data-move-forget]');
  await expect(forget).toBeVisible();
  await expect(forget).toContainText('Gemerkt: kommt nächstes Mal wieder zu Tiefkühl.');

  await afterPost(page, () => forget.getByRole('button', { name: 'Vergessen' }).click());
  await expect(sheet).toBeHidden();

  // The line stays where it is (headings only show with several departments), only the memory is gone.
  await expect(opener).toHaveAttribute('data-move-department', 'frozen');
  await expect(opener).not.toHaveAttribute('data-move-remembered', /./);
  await openItem(page, item);
  await expect(sheet).toBeVisible();
  await expect(forget).toBeHidden();
  await expectNoHorizontalScroll(page);
  await page.keyboard.press('Escape');
  expect(errors).toEqual([]);

  await afterPost(page, () => page.locator('.shop-item', { hasText: item }).click());
});
