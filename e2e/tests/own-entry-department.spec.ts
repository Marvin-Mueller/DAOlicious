import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Own entries on the shopping list: the department picker next to the field puts a line
// under the picked heading. The list is shared server state, so only the phone run taps it.

test('Own entry: a picked department puts the line under that heading', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');

  await page.goto('/einkauf');
  const picker = page.getByLabel('Abteilung', { exact: true });
  // Part of adding, not of the list: the picker only shows once something is typed.
  await expect(picker).toBeHidden();
  await page.locator('#shop-add-name').fill('E');
  await expect(picker).toBeVisible();
  await expect(picker).toHaveValue('');
  await expect(picker.locator('option').first()).toHaveText('Abteilung: automatisch');

  // Two own lines in different departments, so the list shows headings.
  const stamp = Date.now();
  const frozen = `Erbsen ${stamp}`;
  const other = `Batterien ${stamp}`;
  await page.locator('#shop-add-name').fill(other);
  await picker.selectOption('other');
  await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
  await page.locator('#shop-add-name').fill(frozen);
  await page.getByLabel('Abteilung', { exact: true }).selectOption('frozen');
  await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());

  const group = page.locator('.shop-group', { has: page.locator('#shop-dept-frozen') });
  await expect(group.getByText(frozen)).toBeVisible();
  await expect(page.locator('#shop-dept-frozen')).toHaveText('Tiefkühl');
  // The picker is back on "Automatic" for the next line.
  await expect(page.getByLabel('Abteilung', { exact: true })).toHaveValue('');
  await expect(page.getByLabel('Abteilung', { exact: true })).toBeHidden();
  await expectNoHorizontalScroll(page);
});
