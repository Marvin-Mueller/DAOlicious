import { test, expect, expectNoHorizontalScroll, afterPost, addOwnLine, tickLine } from './fixtures';

// A trip across the border on the household without favourite markets (project "handy-alone"): an own
// shop abroad joins the markets, and the list counts what may come home without duty. The test puts
// the household back at the end, so a retry starts from the same state.

const shop = 'Testladen Konstanz';
const line = 'Hackfleisch 900 g';

test('Shopping abroad: who comes along moves the limits, and the row can be hidden and shown again', async ({ page }) => {
  await page.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 204 }));
  await page.goto('/shopping/markets');
  await page.getByRole('button', { name: 'Eigenen Laden hinzufügen' }).click();
  const own = page.locator('#market-own-sheet');
  await own.getByLabel('Name').fill(shop);
  await own.getByLabel('Adresse (freiwillig)').fill('Beispielplatz 1, 78462 Konstanz');
  // The place comes from a tap on the map, which has no tiles here.
  await own.locator('input[name="lat"]').evaluate((el: HTMLInputElement) => { el.value = '47.66'; });
  await own.locator('input[name="lon"]').evaluate((el: HTMLInputElement) => { el.value = '9.17'; });
  await afterPost(page, () => own.getByRole('button', { name: 'Laden hinzufügen' }).click());

  await page.goto('/shopping');
  await addOwnLine(page, line);
  const row = page.locator('button.abroad');
  await expect(row).toHaveCount(0);
  await page.locator('button[popovertarget="shop-markets"]').first().click();
  await afterPost(page, () => page.locator('#shop-markets').getByRole('button', { name: new RegExp(`einkaufen \\(${shop}\\)`) }).click());

  // Close to the limit of the household: the row shows, a tap opens the sheet.
  const sheet = page.locator('#shop-abroad');
  await row.click();
  await expect(sheet).toBeVisible();
  const meat = sheet.locator('.share-row', { hasText: 'Fleisch' }).first();
  const limit = async () => Number(/von (\d+)/.exec(await meat.innerText())?.[1]);
  const before = await limit();
  await expect(meat).toContainText('0.9 von');
  await expectNoHorizontalScroll(page);

  // One more guest, one more kilo, and the sheet stays open under the finger.
  await afterPost(page, () => sheet.getByRole('button', { name: 'Ein Gast mehr' }).click());
  await expect(meat).toContainText(`von ${before + 1} kg`);
  await expect(sheet).toBeVisible();
  await afterPost(page, () => sheet.getByRole('button', { name: 'Ein Gast weniger' }).click());
  await expect(meat).toContainText(`von ${before} kg`);

  // Hidden: the row is gone, the menu still opens the sheet and brings it back.
  await sheet.getByText('Alle Freimengen').click();
  await afterPost(page, () => sheet.getByRole('button', { name: 'Nicht mehr zeigen' }).click());
  await expect(sheet).toBeHidden();
  await expect(row).toHaveCount(0);
  await page.locator('.page-header__tools > button[popovertarget="shop-more"]').click();
  await page.locator('#shop-more').getByRole('button', { name: 'Über die Grenze' }).click();
  await expect(sheet).toBeVisible();
  // The fold is still open from before.
  await afterPost(page, () => sheet.getByRole('button', { name: 'Wieder zeigen' }).click());
  await expect(row).toBeVisible();

  // Back to the empty state.
  await page.goto('/shopping');
  await tickLine(page, line);
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
  await expect(page.locator('#shop-abroad')).toHaveCount(0);
  await page.goto('/shopping/markets');
  const market = page.locator('section[aria-labelledby="markets-fav-heading"] .market', { hasText: shop });
  await market.locator(`summary[aria-label="${shop} entfernen"]`).click();
  await afterPost(page, () => market.getByRole('button', { name: 'Laden entfernen' }).click());
});
