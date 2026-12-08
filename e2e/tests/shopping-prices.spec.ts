import { test, expect, expectNoHorizontalScroll } from './fixtures';
import type { Page } from '@playwright/test';

// "Note prices" under the ticked-off lines: type what you paid, and the next time the item
// is on the list its line shows the last price. The list is shared server state, so only
// the phone run taps it, and it removes its own lines again.

async function afterPost(page: Page, action: () => Promise<void>): Promise<void> {
  const done = page.evaluate(() => new Promise<void>(resolve => {
    (window as unknown as { Blazor: { addEventListener: (e: string, f: () => void) => void } })
      .Blazor.addEventListener('enhancedload', () => resolve());
  }));
  await action();
  await done;
}

test('Shopping list: a noted price shows on the line next time', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');

  const item = `Preistest ${Date.now()}`;
  const add = async () => {
    await page.locator('#shop-add-name').fill(item);
    await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
  };

  await page.goto('/einkauf');
  await add();
  const line = page.locator('.shop-item', { hasText: item });
  await afterPost(page, () => line.tap());

  await page.locator('.shop-done__summary').tap();
  const prices = page.locator('#shop-prices');
  await prices.locator('summary').tap();
  const input = prices.getByLabel(item);
  await expect(input).toBeVisible();
  await expectNoHorizontalScroll(page);
  await input.fill('2,40');
  await afterPost(page, () => prices.getByRole('button', { name: 'Preise speichern' }).tap());

  // The confirmation shows where the price was typed, the field keeps the amount.
  await expect(page.locator('#shop-prices')).toHaveAttribute('open', '');
  await expect(page.locator('#shop-prices [role=status]')).toContainText(/\d+ Preise? gespeichert/);
  await expect(page.locator('#shop-prices').getByLabel(item)).toHaveValue('2.40');
  // A "together" line sums the noted prices (other specs may tick off lines too, so no exact sum).
  await expect(page.locator('.shop-prices__total')).toBeVisible();

  // Clear the ticked-off lines, put the item on the list again: the line shows the price.
  await afterPost(page, () => page.locator('form[action="/einkauf/erledigte-entfernen"] button').tap());
  await add();
  await expect(page.locator('.shop-item', { hasText: item }).locator('.shop-item__note--price')).toHaveText('Zuletzt 2.40');

  // Clean up: tick it off and remove the ticked-off lines.
  await afterPost(page, () => page.locator('.shop-item', { hasText: item }).tap());
  await page.locator('.shop-done__summary').tap();
  await afterPost(page, () => page.locator('form[action="/einkauf/erledigte-entfernen"] button').tap());
  await expect(page.locator('.shop-item', { hasText: item })).toHaveCount(0);
});
