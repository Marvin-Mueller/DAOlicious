import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Scan to tick off (wish 13e): the answer for a scanned product lists the open list lines it
// probably is; a tap ticks the line off and the sheet stays on the answer with a confirmation.
// "Keep as our product" also stores the product for the item (store of wish 11c). The number
// field stands in for the camera. Runs in the second household of scripts/e2e.sh (project
// "handy-fresh"), so it does not share the list or the scanned demo product with
// scanner.spec.ts, and it puts the list back as it found it.

test('Scan to tick off: the matching line is offered, ticked off and the product kept', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf');
  await page.locator('#shop-add-name').fill('Kartoffel-Pfanne');
  await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());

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
  await expect(page).toHaveURL(/scan=2000000000022&abgehakt=/);
  await expect(sheet.getByRole('status')).toHaveText('Kartoffel-Pfanne abgehakt.');
  await expect(lines.getByRole('button', { name: 'Kartoffel-Pfanne abhaken' })).toHaveCount(0);
  await expect(sheet.getByRole('button', { name: 'Zu Hause einräumen' })).toHaveCount(0);

  // Behind the sheet the line is ticked off; opening it again shows the kept product.
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await page.locator('.shop-done__summary').click();
  const line = page.locator('.shop-done .shop-item', { hasText: 'Kartoffel-Pfanne' });
  await expect(line).toHaveAttribute('aria-pressed', 'true');
  await afterPost(page, () => line.click()); // open again
  await expect(page.locator('.shop-item', { hasText: 'Kartoffel-Pfanne' })).toContainText(/Unser Produkt( bei [^:]+)?: Reis-Kartoffel-Pfanne Demo/);

  // Clean up: forget the product and tick the line off again.
  await page.getByRole('button', { name: 'Kartoffel-Pfanne: Abteilung und Produkt' }).click();
  const itemSheet = page.locator('#shop-move');
  await itemSheet.getByLabel('Produkt', { exact: true }).fill('');
  await afterPost(page, () => itemSheet.getByRole('button', { name: 'Produkt speichern' }).click());
  await afterPost(page, () => page.locator('.shop-item', { hasText: 'Kartoffel-Pfanne' }).click());
  expect(errors).toEqual([]);
});
