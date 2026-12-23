import { test, expect, expectNoHorizontalScroll, afterPost, openItem } from './fixtures';

// A scanned product that does not suit names the household's own product, if that one was kept
// from a scan and suits: a tap opens its answer. The number field stands in for the camera. The
// list line "Demo" is a word of both demo products. Second household (project "handy-fresh"),
// and it puts list and product back as it found them.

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
  await page.locator('.shop-done > summary').click();
  const line = page.locator('.shop-item', { hasText: 'Demo' }).first();
  await afterPost(page, () => line.click());
  await openItem(page, 'Demo');
  const itemSheet = page.locator('#shop-move');
  await itemSheet.getByLabel('Produkt', { exact: true }).fill('');
  await afterPost(page, () => itemSheet.getByRole('button', { name: 'Produkt speichern' }).click());
  await afterPost(page, () => page.locator('.shop-item', { hasText: 'Demo' }).first().click());
  expect(errors).toEqual([]);
});
