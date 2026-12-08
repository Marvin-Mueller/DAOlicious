import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Prices from a receipt: from "Note prices", paste a receipt's text, check the prefilled
// amount and save. The list is shared server state, so only the phone run touches it, and
// it removes its own line again.

test('Shopping list: prices from a pasted receipt', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');
  test.setTimeout(120_000);

  // Letters only: digits in the name would read as a quantity on the receipt line.
  const item = `Belegtest ${Date.now().toString().replace(/\d/g, d => 'abcdefghij'[Number(d)])}`;

  // Other phone specs clear ticked-off lines; retry the whole step with a fresh line then.
  await expect(async () => {
    await page.goto('/einkauf');
    await page.locator('#shop-add-name').fill(item);
    await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
    await afterPost(page, () => page.locator('.shop-item', { hasText: item }).tap({ timeout: 3_000 }));

    await page.locator('.shop-done__summary').tap({ timeout: 3_000 });
    const prices = page.locator('#shop-prices');
    await prices.locator('summary').tap({ timeout: 3_000 });
    await prices.getByRole('link', { name: 'Vom Kassenzettel übernehmen' }).tap({ timeout: 3_000 });
    await expect(page).toHaveURL(/\/einkauf\/beleg$/);

    await page.getByLabel('Text vom Kassenzettel').fill(`COOP\n${item} Bio   3.10 A\nTotal CHF   3.10\n`);
    await afterPost(page, () => page.getByRole('button', { name: 'Kassenzettel lesen' }).tap());

    // The check form: the line was found, its amount is prefilled and editable.
    await expect(page.getByText(/1 Zeilen gelesen, [1-9]\d* passen zu deiner Liste\./)).toBeVisible({ timeout: 3_000 });
    const amount = page.getByLabel(item, { exact: false });
    await expect(amount).toHaveValue(/^3[.,]10$/, { timeout: 3_000 });
    await expect(page.locator('.receipt-check__source', { hasText: `${item} Bio` })).toBeVisible();
    await expectNoHorizontalScroll(page);
  }).toPass({ timeout: 60_000 });

  await afterPost(page, () => page.getByRole('button', { name: 'Preise speichern' }).tap());
  await expect(page.getByRole('status').filter({ hasText: /\d+ Preise? gespeichert/ })).toBeVisible();
  await page.getByRole('link', { name: 'Zur Einkaufsliste' }).tap();
  await expect(page).toHaveURL(/\/einkauf$/);

  // Clean up: remove the ticked-off lines (ours among them, if no other spec did already).
  await page.locator('.shop-done__summary').tap();
  await afterPost(page, () => page.locator('form[action="/einkauf/erledigte-entfernen"] button').tap());
  await expect(page.locator('.shop-item', { hasText: item })).toHaveCount(0);
});
