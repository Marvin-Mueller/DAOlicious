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
    await expect(page.getByText(/1 Zeile gelesen, [1-9]\d* passen zu deiner Liste\./)).toBeVisible({ timeout: 3_000 });
    const amount = page.getByRole('textbox', { name: item });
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

// Wish 11b: a receipt line nobody matched is picked once for its item; the price is taken
// over and the next receipt with that line matches it by itself.
test('Shopping list: a picked receipt line is remembered', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');
  test.setTimeout(120_000);

  const suffix = Date.now().toString().replace(/\d/g, d => 'abcdefghij'[Number(d)]);
  const item = `Belegpick ${suffix}`;
  const line = `Ware ${suffix} Spezial`;
  const receipt = `MIGROS\n${line}   2.40 A\nTotal CHF   2.40\n`;
  const readReceipt = async () => {
    await page.goto('/einkauf/beleg');
    await page.getByLabel('Text vom Kassenzettel').fill(receipt);
    await afterPost(page, () => page.getByRole('button', { name: 'Kassenzettel lesen' }).tap());
  };

  await expect(async () => {
    await page.goto('/einkauf');
    await page.locator('#shop-add-name').fill(item);
    await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
    await afterPost(page, () => page.locator('.shop-item', { hasText: item }).tap({ timeout: 3_000 }));
    await readReceipt();

    // No word of the line fits the item: pick it by hand, the price field stays empty.
    const pick = page.getByLabel(`Zeile vom Kassenzettel für ${item}`);
    await expect(pick).toBeVisible({ timeout: 3_000 });
    await expect(page.getByText('Fehlt die Zeile zu einem Artikel?')).toBeVisible();
    await pick.selectOption(`2.40||${line}`);
    await expectNoHorizontalScroll(page);
  }).toPass({ timeout: 60_000 });

  await afterPost(page, () => page.getByRole('button', { name: 'Preise speichern' }).tap());
  await expect(page.getByRole('status').filter({ hasText: /\d+ Preise? gespeichert/ })).toBeVisible();

  // The same receipt again: the line now goes to the item on its own, with its price.
  await readReceipt();
  await expect(page.locator('.receipt-check__source', { hasText: line })).toBeVisible({ timeout: 3_000 });
  await expect(page.getByLabel(`Zeile vom Kassenzettel für ${item}`)).toHaveCount(0);

  // Clean up: remove the ticked-off lines (ours among them, if no other spec did already).
  await page.goto('/einkauf');
  await page.locator('.shop-done__summary').tap();
  await afterPost(page, () => page.locator('form[action="/einkauf/erledigte-entfernen"] button').tap());
  await expect(page.locator('.shop-item', { hasText: item })).toHaveCount(0);
});

// Wish 11c: a matched line can become the item's product with one switch on the check page;
// the list then shows it, and the next receipt no longer offers to replace it.
test('Shopping list: a receipt line kept as our product', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');
  test.setTimeout(120_000);

  const suffix = Date.now().toString().replace(/\d/g, d => 'abcdefghij'[Number(d)]);
  const item = `Belegprodukt ${suffix}`;
  const line = `${item} Bio`;
  const readReceipt = async () => {
    await page.goto('/einkauf/beleg');
    await page.getByLabel('Text vom Kassenzettel').fill(`COOP\n${line}   1.95 A\nTotal CHF   1.95\n`);
    await afterPost(page, () => page.getByRole('button', { name: 'Kassenzettel lesen' }).tap());
  };
  const keep = page.getByRole('switch', { name: `${item}: diese Zeile als unser Produkt merken` });

  await expect(async () => {
    await page.goto('/einkauf');
    await page.locator('#shop-add-name').fill(item);
    await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
    await afterPost(page, () => page.locator('.shop-item', { hasText: item }).tap({ timeout: 3_000 }));
    await readReceipt();
    await expect(keep).not.toBeChecked({ timeout: 3_000 });
    await keep.tap();
    await expect(keep).toBeChecked();
    await expectNoHorizontalScroll(page);
  }).toPass({ timeout: 60_000 });

  await afterPost(page, () => page.getByRole('button', { name: 'Preise speichern' }).tap());
  await expect(page.getByRole('status').filter({ hasText: /\d+ Preise? gespeichert/ })).toBeVisible();

  // The same receipt again does not offer to replace it.
  await readReceipt();
  await expect(page.locator('.receipt-check__source', { hasText: line })).toBeVisible({ timeout: 3_000 });
  await expect(keep).toHaveCount(0);

  // Open lines show the product: untick ours, read the note, tick it again.
  await page.goto('/einkauf');
  await page.locator('.shop-done__summary').tap();
  const shopLine = page.locator('.shop-item', { hasText: item });
  await afterPost(page, () => shopLine.tap());
  await expect(shopLine).toContainText(new RegExp(`Unser Produkt( bei [^:]+)?: ${line}`));
  await afterPost(page, () => shopLine.tap());

  // Clean up: remove the ticked-off lines (ours among them, if no other spec did already).
  await page.locator('.shop-done__summary').tap();
  await afterPost(page, () => page.locator('form[action="/einkauf/erledigte-entfernen"] button').tap());
  await expect(page.locator('.shop-item', { hasText: item })).toHaveCount(0);
});
