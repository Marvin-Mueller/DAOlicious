import { test, expect, expectNoHorizontalScroll, afterPost, openDone, openItem } from './fixtures';

// Scan to tick off: the answer for a scanned product lists the open list lines it
// probably is; a tap ticks the line off and the sheet stays on the answer with a confirmation.
// "Keep as our product" also stores the product for the item (store of). The number
// field stands in for the camera. Runs in the second household of scripts/e2e.sh (project
// "handy-fresh"), so it does not share the list or the scanned demo product with
// scanner.spec.ts, and it puts the list back as it found it.

test('Scan to tick off: the matching line is offered, ticked off and the product kept', { tag: '@ingest' }, async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill('Kartoffel-Pfanne');
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());

  await page.getByRole('button', { name: 'Produkt prüfen' }).click();
  const sheet = page.locator('#scan');
  await sheet.getByLabel('Oder Nummer eintippen').fill('2000000000022');
  await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());
  await expect(sheet.getByRole('heading', { name: 'Reis-Kartoffel-Pfanne Demo' })).toBeVisible();

  const lines = sheet.getByRole('region', { name: 'Auf deiner Liste' });
  const keep = lines.getByLabel('Als unser Produkt merken');
  await expect(keep).not.toBeChecked();
  await keep.check();
  // A matching line goes home with the trip, so "Zu Hause einräumen" (20c) is not offered.
  await expect(sheet.getByRole('button', { name: 'Zu Hause einräumen' })).toHaveCount(0);
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => lines.getByRole('button', { name: 'Kartoffel-Pfanne abhaken' }).click());

  // Same answer, sheet still open, the line confirmed and no longer offered.
  await expect(sheet).toBeVisible();
  await expect(page).toHaveURL(/scan=2000000000022&ticked=/);
  await expect(sheet.getByRole('status')).toHaveText('Kartoffel-Pfanne abgehakt.');
  await expect(lines.getByRole('button', { name: 'Kartoffel-Pfanne abhaken' })).toHaveCount(0);
  await expect(sheet.getByRole('button', { name: 'Zu Hause einräumen' })).toHaveCount(0);

  // Behind the sheet the line is ticked off; opening it again shows the kept product.
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await openDone(page);
  const line = page.locator('.shop-done .shop-item', { hasText: 'Kartoffel-Pfanne' });
  await expect(line).toHaveAttribute('aria-pressed', 'true');
  await afterPost(page, () => line.click()); // open again
  await expect(page.locator('.shop-item', { hasText: 'Kartoffel-Pfanne' })).toContainText(/Unser Produkt( bei [^:]+)?: Reis-Kartoffel-Pfanne Demo/);

  // Clean up: forget the product and tick the line off again.
  await openItem(page, 'Kartoffel-Pfanne');
  const itemSheet = page.locator('#shop-move');
  await itemSheet.getByLabel('Produkt', { exact: true }).fill('');
  await afterPost(page, () => itemSheet.getByRole('button', { name: 'Produkt speichern' }).click());
  await afterPost(page, () => page.locator('.shop-item', { hasText: 'Kartoffel-Pfanne' }).click());
  expect(errors).toEqual([]);
});

// A scanned product that does not suit names the household's own product, if that one was kept
// from a scan and suits: a tap opens its answer. In this file, not one of its own, because both
// tests scan the same product and their list lines would show up in each other's answer; tests
// of one file run one after the other. The list line "Demo" is a word of both demo products.

test('A product that does not suit names our own one', { tag: '@ingest' }, async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  const sheet = page.locator('#scan');
  const check = async (code: string) => {
    await sheet.getByLabel('Oder Nummer eintippen').fill(code);
    await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());
  };

  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill('Demo');
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  await page.getByRole('button', { name: 'Produkt prüfen' }).click();

  // Nothing kept yet: the red answer names nothing.
  await check('2000000000015');
  await expect(sheet.locator('.verdict-panel')).toContainText('Passt nicht');
  const own = sheet.getByRole('region', { name: 'Unser Produkt' });
  await expect(own).toHaveCount(0);

  // Keep the one that suits.
  await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
  await check('2000000000022');
  await sheet.getByLabel('Als unser Produkt merken').check();
  await afterPost(page, () => sheet.getByRole('button', { name: 'Demo abhaken' }).click());
  await expect(own).toHaveCount(0);

  await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
  await check('2000000000015');
  await expect(own).toContainText('Reis-Kartoffel-Pfanne Demo');
  await expect(own).toContainText('Passt');
  await expectNoHorizontalScroll(page);

  await afterPost(page, () => own.getByRole('link').click());
  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('heading', { name: 'Reis-Kartoffel-Pfanne Demo' })).toBeVisible();
  await expect(own).toHaveCount(0);

  // Clean up: open the line again, forget the product, tick it off.
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await openDone(page);
  const line = page.locator('.shop-item', { hasText: 'Demo' }).first();
  await afterPost(page, () => line.click());
  await openItem(page, 'Demo');
  const itemSheet = page.locator('#shop-move');
  await itemSheet.getByLabel('Produkt', { exact: true }).fill('');
  await afterPost(page, () => itemSheet.getByRole('button', { name: 'Produkt speichern' }).click());
  await afterPost(page, () => page.locator('.shop-item', { hasText: 'Demo' }).first().click());
  expect(errors).toEqual([]);
});
