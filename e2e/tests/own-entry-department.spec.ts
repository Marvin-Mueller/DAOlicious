import { test, expect, expectNoHorizontalScroll } from './fixtures';
import type { Page } from '@playwright/test';

// Own entries on the shopping list: the department picker next to the field puts a line
// under the picked heading. The list is shared server state, so only the phone run taps it.

async function afterPost(page: Page, action: () => Promise<void>): Promise<void> {
  const done = page.evaluate(() => new Promise<void>(resolve => {
    (window as unknown as { Blazor: { addEventListener: (e: string, f: () => void) => void } })
      .Blazor.addEventListener('enhancedload', () => resolve());
  }));
  await action();
  await done;
}

test('Own entry: a picked department puts the line under that heading', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');

  await page.goto('/einkauf');
  const picker = page.getByLabel('Abteilung', { exact: true });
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
  await expectNoHorizontalScroll(page);
});
