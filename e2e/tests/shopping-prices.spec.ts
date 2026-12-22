import { test, expect, expectNoHorizontalScroll, afterPost, openDone } from './fixtures';

// "Note prices" under the ticked-off lines: type what you paid, and the next time the item
// is on the list its line shows the last price. The list is shared server state, so only
// the phone run taps it, and it removes its own lines again.

test('Shopping list: a noted price shows on the line next time', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');
  test.setTimeout(120_000); // room for the retries of the price steps below

  let item = '';
  const add = async () => {
    await page.locator('#shop-add-name').fill(item);
    await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  };

  // Other phone specs share the list and clear its ticked-off lines (print-lists, own lines),
  // which can take this line away between ticking it off and saving its price. Then the whole
  // step runs again with a fresh item, instead of failing on someone else's clean-up.
  await expect(async () => {
    item = `Preistest ${Date.now()}`;
    await page.goto('/shopping');
    await add();
    const line = page.locator('.shop-item', { hasText: item });
    await afterPost(page, () => line.tap({ timeout: 3_000 }));

    await openDone(page);
    const prices = page.locator('#shop-prices');
    await prices.locator('summary').tap({ timeout: 3_000 });
    const input = prices.getByLabel(item);
    await expect(input).toBeVisible({ timeout: 3_000 });
    await expectNoHorizontalScroll(page);
    await input.fill('2,40');
    await afterPost(page, () => prices.getByRole('button', { name: 'Preise speichern' }).tap({ timeout: 3_000 }));

    // The confirmation shows where the price was typed, the field keeps the amount.
    await expect(page.locator('#shop-prices')).toHaveAttribute('open', '', { timeout: 3_000 });
    await expect(page.locator('#shop-prices [role=status]')).toContainText(/\d+ Preise? gespeichert/, { timeout: 3_000 });
    await expect(page.locator('#shop-prices').getByLabel(item)).toHaveValue('2.40', { timeout: 3_000 });
  }).toPass({ timeout: 45_000 });
  // A "together" line sums the noted prices (other specs may tick off lines too, so no exact sum).
  await expect(page.locator('.shop-prices__total')).toBeVisible();

  // Clear the ticked-off lines, put the item on the list again: the line shows the price.
  // Retried like the step above: another spec may clear or tick lines in between, and one
  // that picks a market for the trip adds "bei <market>" to what screen readers hear.
  await afterPost(page, () => page.locator('form[action="/shopping/remove-done"] button').tap());
  await expect(async () => {
    await page.goto('/shopping');
    if (await page.locator('.shop-item', { hasText: item }).count() === 0) {
      await add();
    }
    // The number at the row's end, the whole sentence for screen readers.
    const price = page.locator('.shop-item', { hasText: item }).locator('.shop-item__price');
    await expect(price.locator('[aria-hidden=true]')).toHaveText('2.40', { timeout: 3_000 });
    await expect(price.locator('.visually-hidden')).toHaveText(/^Zuletzt 2\.40\b/, { timeout: 3_000 });
  }).toPass({ timeout: 30_000 });

  // Clean up: tick it off and remove the ticked-off lines.
  await afterPost(page, () => page.locator('.shop-item', { hasText: item }).tap());
  await openDone(page);
  await afterPost(page, () => page.locator('form[action="/shopping/remove-done"] button').tap());
  await expect(page.locator('.shop-item', { hasText: item })).toHaveCount(0);
});
