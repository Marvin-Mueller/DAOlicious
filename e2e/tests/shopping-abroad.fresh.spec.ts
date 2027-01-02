import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, afterPost, addOwnLine, openItem, pickMarket, tickLine, unfoldTrip, openDone } from './fixtures';

// A trip across the border on the household without favourite markets (project "handy-alone"): an own
// shop abroad joins the markets, and the list counts what may come home without duty. The test puts
// the household back at the end, so a retry starts from the same state.

// Receipts are dated with the household's day, which begins before the runner's (UTC).
process.env.TZ = 'Europe/Zurich';

const shop = 'Testladen Konstanz';
const line = 'Hackfleisch 900 g';

async function addShop(page: Page, name: string, address: string, lat: number, lon: number): Promise<void> {
  await page.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 204 }));
  await page.goto('/shopping/markets');
  await page.getByRole('button', { name: 'Eigenen Laden hinzufügen' }).click();
  const own = page.locator('#market-own-sheet');
  await own.getByLabel('Name').fill(name);
  await own.getByLabel('Adresse (freiwillig)').fill(address);
  // The place comes from a tap on the map, which has no tiles here.
  await own.locator('input[name="lat"]').evaluate((el: HTMLInputElement, v) => { el.value = String(v); }, lat);
  await own.locator('input[name="lon"]').evaluate((el: HTMLInputElement, v) => { el.value = String(v); }, lon);
  await afterPost(page, () => own.getByRole('button', { name: 'Laden hinzufügen' }).click());
}

async function removeShop(page: Page, name: string): Promise<void> {
  await page.goto('/shopping/markets');
  const market = page.locator('section[aria-labelledby="markets-fav-heading"] .market', { hasText: name });
  await market.locator(`summary[aria-label="${name} entfernen"]`).click();
  await afterPost(page, () => market.getByRole('button', { name: 'Laden entfernen' }).click());
}

/** Ticks the line off at the trip's market, notes what it cost there and puts it back on the list. */
async function notePrice(page: Page, name: string, price: string): Promise<void> {
  await tickLine(page, name);
  await openDone(page);
  const form = page.locator('#shop-prices');
  if (await form.getAttribute('open') === null) await form.locator('summary').click();
  await form.getByLabel(name).fill(price);
  await afterPost(page, () => form.getByRole('button', { name: 'Preise speichern' }).click());
  await openDone(page);
  await tickLine(page, name);
}

test('Shopping abroad: who comes along moves the limits, and the row can be hidden and shown again', async ({ page }) => {
  await addShop(page, shop, 'Beispielplatz 1, 78462 Konstanz', 47.66, 9.17);

  await page.goto('/shopping');
  await addOwnLine(page, line);
  const row = page.locator('button.abroad');
  await expect(row).toHaveCount(0);
  await pickMarket(page, new RegExp(`einkaufen \\(${shop}\\)`));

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
  await unfoldTrip(page);
  await afterPost(page, () => page.getByRole('button', { name: 'Ohne Markt' }).click());
  await expect(page.locator('#shop-abroad')).toHaveCount(0);
  await removeShop(page, shop);
});

test('Two currencies: the arrow across the border, a suggestion taken, and the currency changed', async ({ page }) => {
  const swiss = 'Testladen Kreuzlingen';
  const item = 'Testnudeln';
  await addShop(page, shop, 'Beispielplatz 1, 78462 Konstanz', 47.66, 9.17);
  await addShop(page, swiss, 'Beispielweg 2, 8280 Kreuzlingen', 47.65, 9.17);
  await page.goto('/shopping');
  await addOwnLine(page, item);
  await pickMarket(page, new RegExp(`einkaufen \\(${shop}\\)`));
  await notePrice(page, item, '2,00');
  await pickMarket(page, new RegExp(`einkaufen \\(${swiss}\\)`));
  await notePrice(page, item, '4,00');

  // At home the line says what it cost, and that it was about half of that abroad.
  const row = page.locator('.shop-item', { hasText: item });
  await expect(row.locator('.shop-item__price [aria-hidden=true]')).toHaveText('4.00\u00a0CHF');
  await expect(row.locator('.shop-item__note--price')).toContainText(/2\.00\s€ ≈\s1\.\d\d\sCHF/);
  await expect(row.getByTestId('price-gap')).toContainText(/5\d\s?%/);
  await expect(page.getByTestId('shop-count')).toContainText(/4\.00\sCHF/);
  await expectNoHorizontalScroll(page);

  // Another currency for everything added up: the sheet stays open, the list follows.
  await page.goto('/profile');
  await page.getByTestId('currency-row').click();
  const sheet = page.locator('#waehrung');
  const euro = sheet.getByRole('button', { name: '€' });
  const franc = sheet.getByRole('button', { name: 'CHF' });
  await expect(franc).toHaveAttribute('aria-pressed', 'true');
  await afterPost(page, () => euro.click());
  await expect(sheet).toBeVisible();
  await expect(euro).toHaveAttribute('aria-pressed', 'true');
  await expect(franc).toHaveAttribute('aria-pressed', 'false');
  await page.goto('/shopping');
  await expect(row.locator('.shop-item__price [aria-hidden=true]')).toHaveText('4.00\u00a0CHF'); // what was paid stays
  await expect(page.getByTestId('shop-count')).toContainText(/4\.\d\d\s€/);
  await page.goto('/profile?sheet=waehrung');
  await afterPost(page, () => franc.click());
  await expect(franc).toHaveAttribute('aria-pressed', 'true');

  // With both shops on the round the suggestion moves the line across the border.
  await page.goto('/shopping');
  await unfoldTrip(page);
  await page.locator('button[popovertarget="shop-markets"]').first().click();
  await afterPost(page, () => page.locator('#shop-markets').getByRole('button', { name: new RegExp(`Auch hier.*${shop}`) }).click());
  const suggest = page.locator('#shop-suggest');
  await suggest.locator('summary').click();
  await expect(suggest.getByTestId('price-gap')).toContainText(/5\d\s?%/);
  await afterPost(page, () => suggest.getByRole('button', { name: `Übernehmen (${item})` }).click());
  const moved = page.locator('.market-section', { hasText: shop }).locator('.shop-item', { hasText: item });
  await expect(moved.locator('.shop-item__price [aria-hidden=true]')).toHaveText('2.00\u00a0€');
  await expect(moved.getByTestId('price-gap')).toHaveCount(0);
  await expect(suggest).toHaveCount(0);

  // Back to the empty state.
  await tickLine(page, item);
  await openDone(page);
  await afterPost(page, () => page.locator('form[action="/shopping/remove-done"] button').click());
  await unfoldTrip(page);
  await afterPost(page, () => page.getByRole('button', { name: 'Ohne Markt' }).click());
  await removeShop(page, swiss);
  await removeShop(page, shop);
});

test('The final price stays inside its line on a narrow phone', async ({ page }) => {
  const swiss = 'Testladen Kreuzlingen';
  const item = 'Testreis';
  const basket = 'Testkorb';
  const row = page.locator('.shop-item', { hasText: item });
  const note = row.locator('.shop-item__note--price');
  const gap = row.getByTestId('price-gap');

  /** What a receipt says about the pack goes with the price. */
  const readReceipt = async (line: string, currency: string) => {
    await tickLine(page, item);
    await page.goto('/shopping/receipt');
    await page.getByText('Text einfügen').click();
    await page.getByLabel('Text vom Kassenzettel').fill(`LADEN\n${line} A\nTotal ${currency} ${line.split(' ').at(-1)}\n`);
    await afterPost(page, () => page.getByRole('button', { name: 'Kassenzettel lesen' }).click());
    await afterPost(page, () => page.getByRole('button', { name: 'Preise speichern' }).click());
    await page.goto('/shopping');
    await openDone(page);
    await tickLine(page, item);
  };
  const expectInside = async () => {
    for (const width of [390, 360]) {
      await page.setViewportSize({ width, height: 844 });
      const [line, price] = [await row.boundingBox(), await gap.boundingBox()];
      expect(price!.x + price!.width, `right edge at ${width} px`).toBeLessThanOrEqual(line!.x + line!.width);
      expect(await note.evaluate(el => el.scrollWidth - el.clientWidth), `overflow at ${width} px`).toBeLessThanOrEqual(0);
    }
  };

  await addShop(page, shop, 'Beispielplatz 1, 78462 Konstanz', 47.66, 9.17);
  await addShop(page, swiss, 'Beispielweg 2, 8280 Kreuzlingen', 47.65, 9.17);
  await page.goto('/shopping');
  await addOwnLine(page, item);
  await pickMarket(page, new RegExp(`einkaufen \\(${shop}\\)`));
  await readReceipt(`${item} 1kg 1.50`, 'EUR');
  await pickMarket(page, new RegExp(`einkaufen \\(${swiss}\\)`));
  await readReceipt(`${item} 500g 1.80`, 'CHF');

  // Different packs: the price per kilogram is named.
  await expect(gap).toContainText(/6\d\s?%.*CHF\/kg/s);
  await expectInside();

  // A receipt above 50 euros brings the export slip, whose symbol comes on top.
  await page.setViewportSize({ width: 412, height: 839 });
  await addOwnLine(page, basket);
  await pickMarket(page, new RegExp(`einkaufen \\(${shop}\\)`));
  await notePrice(page, basket, '60,00');
  await page.locator('button[popovertarget="shop-markets"]').first().click();
  await afterPost(page, () => page.locator('#shop-markets').getByRole('button', { name: new RegExp(`Auch hier.*${swiss}`) }).click());
  await openItem(page, item);
  await afterPost(page, () => page.locator('#shop-move').getByRole('button', { name: swiss }).click());
  await expect(gap.locator('.icon')).toHaveCount(2);
  await expectInside();

  // Back to the empty state.
  await page.setViewportSize({ width: 412, height: 839 });
  await page.goto('/shopping');
  await tickLine(page, item);
  await tickLine(page, basket);
  await openDone(page);
  await afterPost(page, () => page.locator('form[action="/shopping/remove-done"] button').click());
  await unfoldTrip(page);
  await afterPost(page, () => page.getByRole('button', { name: 'Ohne Markt' }).click());
  await removeShop(page, swiss);
  await removeShop(page, shop);
});

test('Export slips: from the receipt over packing to redeeming', async ({ page }) => {
  test.slow(); // three receipts
  const item = 'Testmilch';
  const ago = (days: number) => {
    const day = new Date(Date.now() - days * 86_400_000);
    return `${String(day.getDate()).padStart(2, '0')}.${String(day.getMonth() + 1).padStart(2, '0')}.${day.getFullYear()}`;
  };
  const read = async (days: number, total: string) => {
    await page.goto('/shopping/receipt');
    await page.locator('.group--add summary').click();
    await page.locator('#receipt-text').fill(`${ago(days)} 10:15\n${item} ${total} A\nSUMME ${total} €`);
    await afterPost(page, () => page.getByRole('button', { name: 'Kassenzettel lesen' }).click());
  };
  const save = () => afterPost(page, () => page.getByRole('button', { name: 'Preise speichern' }).click());
  const slip = page.getByTestId('export-slip');
  const stamp = async () => {
    await afterPost(page, () => slip.getByRole('button', { name: 'Abgestempelt' }).click());
    await expect(slip.getByRole('button', { name: 'Abgestempelt' })).toHaveAttribute('aria-pressed', 'true');
  };

  await addShop(page, shop, 'Beispielplatz 1, 78462 Konstanz', 47.66, 9.17);
  await page.goto('/shopping');
  await addOwnLine(page, item);
  await pickMarket(page, new RegExp(`einkaufen \\(${shop}\\)`));

  // The slip is there by itself and asks for its stamp; the tap stays on the page.
  await read(20, '61,20');
  await save();
  await expect(slip).toContainText(/61\.20\s€/);
  const saved = page.url();
  // In the customs app there is nothing to stamp; a second tap makes it paper again.
  const digital = slip.getByRole('button', { name: 'Digital' });
  await afterPost(page, () => digital.click());
  await expect(digital).toHaveAttribute('aria-pressed', 'true');
  await expect(slip.getByRole('button', { name: 'Abgestempelt' })).toHaveCount(0);
  await afterPost(page, () => digital.click());
  await expect(digital).toHaveAttribute('aria-pressed', 'false');
  await page.goto('/shopping');
  const row = page.locator('.slips__row');
  await expect(row).toContainText('am Zoll stempeln lassen');
  await expectNoHorizontalScroll(page);
  await page.goto(saved);
  await stamp();
  await read(18, '72,40');
  await save();
  await stamp();

  // Planning the next trip: everything packed, only the next step is left.
  await page.goto('/shopping');
  const take = page.locator('.slips__take');
  await expect(row).not.toContainText('an der Kasse einlösen');
  await afterPost(page, () => take.getByRole('button', { name: 'Ausweis' }).click());
  await expect(take.getByRole('button', { name: 'Ausweis' })).toHaveAttribute('aria-pressed', 'true');
  for (let open = await take.locator('[aria-pressed="false"]').count(); open > 0; open--) {
    await afterPost(page, () => take.locator('[aria-pressed="false"]').first().click());
  }
  await expect(take).toHaveCount(0);
  await expect(row).toContainText('an der Kasse einlösen');

  // The next receipt asks, for its shop and day only; one slip is left out.
  await read(15, '20,00');
  const asked = page.getByTestId('receipt-slips');
  await expect(asked).toBeVisible();
  await page.getByLabel('Markt').selectOption('');
  await expect(asked).toBeHidden();
  await page.getByLabel('Markt').selectOption({ label: shop });
  await expect(asked).toBeVisible();
  await asked.getByRole('switch').click();
  await expect(asked.locator('.chip')).toHaveCount(2);
  await asked.locator('.chip', { hasText: ago(18) }).click();
  await save();

  // The menu opens the slips: exactly the other one is redeemed.
  await page.goto('/shopping');
  await page.locator('.page-header__tools > button[popovertarget="shop-more"]').click();
  await page.locator('#shop-more').getByRole('button', { name: 'Ausfuhrscheine' }).click();
  const sheet = page.locator('#shop-slips');
  await expect(sheet).toBeVisible();
  const redeemed = (days: number) => sheet.getByTestId('export-slip').filter({ hasText: ago(days) }).getByRole('button', { name: 'Eingelöst' });
  await expect(redeemed(20)).toHaveAttribute('aria-pressed', 'true');
  await expect(redeemed(18)).toHaveAttribute('aria-pressed', 'false');
  await afterPost(page, () => redeemed(18).click());
  await expect(sheet).toBeVisible();
  await expect(row).toHaveCount(0);

  // Back to the empty state: a second tap takes the stamp back, then the slip can go.
  for (let left = 2; left > 0; left--) {
    await afterPost(page, () => slip.first().getByRole('button', { name: 'Abgestempelt' }).click());
    await afterPost(page, () => slip.getByRole('button', { name: /^Kein Schein/ }).click());
    await expect(slip).toHaveCount(left - 1);
  }
  await page.goto('/shopping');
  await tickLine(page, item);
  await unfoldTrip(page);
  await afterPost(page, () => page.getByRole('button', { name: 'Ohne Markt' }).click());
  await removeShop(page, shop);
});

test('A scanned export slip: a new one is saved as its stamp says, a known one is marked with a tap', async ({ page }) => {
  const day = new Date(Date.now() - 12 * 86_400_000);
  const printed = `${String(day.getDate()).padStart(2, '0')}.${String(day.getMonth() + 1).padStart(2, '0')}.${day.getFullYear()}`;
  // What the ingest leaves behind for a photographed customs form, without a model.
  const scanned = async (total: string, slip: string, rows = '') => {
    const id = crypto.randomUUID().replaceAll('-', '');
    const folder = join(process.env.E2E_FRESH_DATA!, 'import-drafts', id);
    await mkdir(folder, { recursive: true });
    await writeFile(join(folder, 'kind.txt'), 'receipt');
    await writeFile(join(folder, 'receipt.json'), JSON.stringify({ text: `${printed}\n${rows}Total ${total}`, source: 'claude', slip }));
    await page.goto(`/shopping/receipt?file=${id}`);
    await expect(page.getByRole('heading', { level: 1, name: 'Ausfuhrschein' })).toBeVisible();
  };
  const stamp = page.locator('.receipt-check .chip', { hasText: 'Abgestempelt' });
  const save = page.getByRole('button', { name: 'Speichern', exact: true });
  const slip = page.getByTestId('export-slip');

  // No saved shop gives slips yet: one way on, to the shops.
  await scanned('71,20', 'stamped');
  await expect(page.getByLabel('Markt')).toHaveCount(0);
  await expect(page.getByText('Markt wählen')).toHaveCount(1);
  await expect(page.getByRole('link', { name: 'Markt wählen' })).toHaveAttribute('href', '/shopping/markets');

  await addShop(page, shop, 'Beispielplatz 1, 78462 Konstanz', 47.66, 9.17);

  // Nobody knows the purchase: the chip shows what the photo says and a tap corrects it.
  await scanned('71,20', 'stamped');
  await expect(stamp.getByRole('checkbox')).toBeChecked();
  await stamp.click();
  await expect(stamp.getByRole('checkbox')).not.toBeChecked();
  await expectNoHorizontalScroll(page);
  // Without a shop nothing is sent, and the form stays.
  await page.getByLabel('Markt').selectOption('');
  await save.click();
  await expect(page.getByLabel('Markt')).toHaveJSProperty('validity.valueMissing', true);
  await expect(save).toBeVisible();
  await page.getByLabel('Markt').selectOption({ label: shop });
  await afterPost(page, () => save.click());
  await expect(slip).toContainText(/71\.20\s€/);
  await expect(slip.getByRole('button', { name: 'Abgestempelt' })).toHaveAttribute('aria-pressed', 'false');

  await expect(page.getByRole('heading', { name: 'Ausfuhrschein' })).toHaveCount(1);
  await expect(slip.getByRole('button', { name: 'Digital' })).toHaveCount(0); // it is on paper

  // The same day with another amount: the slip it could be, and its own purchase below.
  await scanned('55,10', 'open');
  await expect(page.getByTestId('paper-slips')).toContainText(/71\.20\s€/);
  await expect(page.getByRole('heading', { name: 'Anderer Einkauf' })).toBeVisible();
  await expect(page.locator('.receipt-check')).toContainText(/55\.10\s€/);
  await expect(save).toBeVisible();

  // The same form again, now stamped on paper: its slip is known, one tap marks it.
  await scanned('71,20', 'unsure');
  await expect(page.getByTestId('paper-slips').getByTestId('export-slip')).toHaveCount(1);
  await expect(save).toHaveCount(0);
  await afterPost(page, () => slip.getByRole('button', { name: 'Abgestempelt' }).click());
  await expect(page).toHaveURL(/\/shopping$/);
  await page.locator('.page-header__tools > button[popovertarget="shop-more"]').click();
  await page.locator('#shop-more').getByRole('button', { name: 'Ausfuhrscheine' }).click();
  await expect(slip.getByRole('button', { name: 'Abgestempelt' })).toHaveAttribute('aria-pressed', 'true');

  // Three trips there on tomorrow's weekday: the start page says what to take along, until it is packed.
  const walks = join(process.env.E2E_FRESH_DATA!, 'market-walks.json');
  const before = await readFile(walks, 'utf8').catch(() => '[]');
  const favourites = JSON.parse(await readFile(join(process.env.E2E_FRESH_DATA!, 'market-favourites.json'), 'utf8')) as { id: string; name: string }[];
  const marketId = favourites.find(m => m.name === shop)!.id;
  // Open every day, so that the test does not depend on whether tomorrow is a public holiday there.
  const openDaily = favourites.map(m => m.id === marketId
    ? { ...m, hours: [0, 1, 2, 3, 4, 5, 6].map(day => ({ day, from: '08:00', to: '20:00' })) } : m);
  await writeFile(join(process.env.E2E_FRESH_DATA!, 'market-favourites.json'), JSON.stringify(openDaily));
  const trips = [6, 13, 20].flatMap(days => [0, 1, 2, 3, 4].map(n => (
    { marketId, item: `ding${n}`, department: 'other', at: new Date(Date.now() - days * 86_400_000 + n * 1000).toISOString() })));
  await writeFile(walks, JSON.stringify([...JSON.parse(before), ...trips]));
  // What the slip test above packed a minute ago would still count for this trip.
  await writeFile(join(process.env.E2E_FRESH_DATA!, 'border-trip.json'), '[]');
  await page.goto('/');
  const take = page.getByTestId('take-along');
  await expect(take).toContainText('Morgen mitnehmen');
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => take.getByRole('button', { name: 'Ausweis' }).click());
  await expect(page).toHaveURL(/\/$/);
  await expect(take.getByRole('button', { name: 'Ausweis' })).toHaveAttribute('aria-pressed', 'true');
  for (let open = await take.locator('[aria-pressed="false"]').count(); open > 0; open--) {
    await afterPost(page, () => take.locator('[aria-pressed="false"]').first().click());
  }
  await expect(take).toHaveCount(0);
  await writeFile(walks, before);

  await page.goto('/shopping');
  await page.locator('.page-header__tools > button[popovertarget="shop-more"]').click();
  await page.locator('#shop-more').getByRole('button', { name: 'Ausfuhrscheine' }).click();
  await afterPost(page, () => slip.getByRole('button', { name: 'Abgestempelt' }).click());
  await afterPost(page, () => slip.getByRole('button', { name: /^Kein Schein/ }).click());
  await expect(slip).toHaveCount(0);

  // A form that also lists something of the list: the check of a receipt, and its shop decides about the slip.
  const soap = 'Testseife';
  await addOwnLine(page, soap);
  const market = page.getByLabel('Markt', { exact: true });
  const savePrices = page.getByRole('button', { name: 'Preise speichern' });
  await scanned('64,30', 'open', `${soap} 20,10 A\n`);
  await expect(page.locator('.receipt-check__row', { hasText: soap }).getByRole('textbox')).toHaveValue('20.10');
  await expectNoHorizontalScroll(page);
  // Without a shop nothing is sent.
  await market.selectOption('');
  await savePrices.click();
  await expect(market).toHaveJSProperty('validity.valueMissing', true);
  // The form is from a shop that is not saved: the price is kept, and no slip.
  await market.selectOption({ label: 'Kein Markt' });
  await afterPost(page, () => savePrices.click());
  await expect(page.getByText('1 Preis gespeichert.')).toBeVisible();
  await expect(slip).toHaveCount(0);
  await expect(page.getByRole('link', { name: 'Zur Einkaufsliste' })).toBeVisible();
  // From the saved shop: the price and the slip, which is on paper.
  await scanned('64,30', 'open', `${soap} 20,10 A\n`);
  await market.selectOption({ label: shop });
  await afterPost(page, () => savePrices.click());
  await expect(page.getByText('1 Preis gespeichert.')).toBeVisible();
  await expect(slip).toContainText(/64\.30\s€/);
  await expect(slip.getByRole('button', { name: 'Abgestempelt' })).toHaveAttribute('aria-pressed', 'false');
  await expect(slip.getByRole('button', { name: 'Digital' })).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  await page.goto('/shopping');
  await page.locator('.page-header__tools > button[popovertarget="shop-more"]').click();
  await page.locator('#shop-more').getByRole('button', { name: 'Ausfuhrscheine' }).click();
  await afterPost(page, () => slip.getByRole('button', { name: /^Kein Schein/ }).click());
  await expect(slip).toHaveCount(0);
  await page.goto('/shopping');
  await tickLine(page, soap);
  await openDone(page);
  await afterPost(page, () => page.locator('form[action="/shopping/remove-done"] button').click());
  await removeShop(page, shop);
});

test('Shopping abroad: every shop has its own way to the slip, and the list says what would get it there', async ({ page }) => {
  test.slow();
  const [first, second] = ['Testladen Konstanz', 'Testladen Waldshut'];
  await addShop(page, first, 'Beispielplatz 1, 78462 Konstanz', 47.66, 9.17);
  await addShop(page, second, 'Beispielplatz 2, 79761 Waldshut', 47.62, 8.21);
  await page.goto('/shopping');
  for (const item of ['Testkaffee', 'Testlinsen']) await addOwnLine(page, item);
  await pickMarket(page, new RegExp(`einkaufen \\(${second}\\)`));
  await notePrice(page, 'Testkaffee', '45.00');
  await notePrice(page, 'Testlinsen', '9.00');

  // The coffee stays there, the lentils would be bought at the first shop.
  await pickMarket(page, new RegExp(`Auch hier.*${first}`));
  await openItem(page, 'Testkaffee');
  await afterPost(page, () => page.locator('#shop-move').getByRole('button', { name: second }).click());
  await unfoldTrip(page);
  await afterPost(page, () => page.getByRole('button', { name: new RegExp(`Jetzt hier.*${first}`) }).click());

  const hint = page.locator('.shop-suggest');
  await hint.locator('summary').click();
  await expect(hint.locator('.shop-suggest__item')).toHaveCount(1);
  await expect(hint).toContainText(`Testlinsen bei ${second}`);
  await expect(hint).toContainText('über 50 €');
  const rings = page.locator('.abroad .fill-ring');
  await expect(rings).toHaveCount(1);
  await expect(page.locator('.abroad .fill-ring[data-reached]')).toHaveCount(0);
  await afterPost(page, () => hint.getByRole('button', { name: /Übernehmen/ }).click());
  await expect(hint).toHaveCount(0);
  // Receipts the tests before saved today count too; only without them does the price bar show the limit itself.
  await expect(page.locator('.border-scale__mark[data-reached], .abroad .fill-ring[data-reached]')).toHaveCount(1);

  // A receipt of the day counts with what it came to, and only the shop still to come has a ring.
  // Something without a price is still open at the shop that was paid.
  await addOwnLine(page, 'Testsalz');
  const now = new Date();
  await page.goto('/shopping/receipt');
  await page.locator('.group--add summary').click();
  await page.locator('#receipt-text').fill(`${now.getDate()}.${now.getMonth() + 1}.${now.getFullYear()} 10:15\nTestbrot 20,00 A\nSUMME 20,00 €`);
  await afterPost(page, () => page.getByRole('button', { name: 'Kassenzettel lesen' }).click());
  await page.getByLabel('Markt').selectOption({ label: first });
  await afterPost(page, () => page.getByRole('button', { name: 'Preise speichern' }).click());
  await page.goto('/shopping');
  await expect(rings).toHaveCount(1);
  await expect(rings).toHaveAttribute('data-reached', '');
  await expectNoHorizontalScroll(page);
  await page.locator('button.abroad').click();
  const shops = page.getByTestId('abroad-shops');
  await expect(shops.locator('.share-row', { hasText: first }).filter({ hasText: /20\.00\s€/ }).first()).toBeVisible();
  await expect(shops.locator('[data-reached]')).toContainText(/54\.00\s€/);
  await page.keyboard.press('Escape');

  for (const item of ['Testkaffee', 'Testlinsen', 'Testsalz']) await tickLine(page, item);
  await unfoldTrip(page);
  for (const name of [second, first]) await removeShop(page, name);
});

test('Shopping abroad: what is bought every week and keeps long is suggested in a larger amount', async ({ page }) => {
  test.slow();
  const [there, home] = ['Testladen Konstanz', 'Testladen Kreuzlingen'];
  const [item, meat] = ['Basmatireis', 'Hackfleisch'];
  await addShop(page, there, 'Beispielplatz 1, 78462 Konstanz', 47.66, 9.17);
  await addShop(page, home, 'Beispielplatz 3, 8280 Kreuzlingen', 47.65, 9.17);
  await page.goto('/shopping');
  for (const name of [item, meat]) await addOwnLine(page, name);

  // Four weekly receipts make a habit, the first of them from home with the higher price.
  for (const [weeks, market, rice, mince] of [[4, home, '4.50', '11.00'], [3, there, '2.00', '5.00'], [2, there, '2.00', '5.00'], [1, there, '2.00', '5.00']] as const) {
    const day = new Date();
    day.setDate(day.getDate() - weeks * 7);
    await page.goto('/shopping/receipt');
    await page.locator('.group--add summary').click();
    await page.locator('#receipt-text').fill(`${day.getDate()}.${day.getMonth() + 1}.${day.getFullYear()} 10:15\n${item} 1kg ${rice} A\n${meat} 500g ${mince} A\nSUMME ${(Number(rice) + Number(mince)).toFixed(2)}`);
    await afterPost(page, () => page.getByRole('button', { name: 'Kassenzettel lesen' }).click());
    await page.getByLabel('Markt').selectOption({ label: market });
    await afterPost(page, () => page.getByRole('button', { name: 'Preise speichern' }).click());
  }

  await page.goto('/shopping');
  await pickMarket(page, new RegExp(`einkaufen \\(${there}\\)`));
  const stock = page.locator('#shop-stock');
  await stock.locator('summary').click();
  await expect(stock.locator('.shop-suggest__item')).toHaveCount(2);
  const rice = stock.locator('.shop-suggest__item', { hasText: item });
  await expect(rice).toContainText(/6\skg/);
  await expect(rice).toContainText('6 Wochen');
  // One person comes along: a kilo of meat is free, and it has to go into the freezer.
  const mince = stock.locator('.shop-suggest__item', { hasText: meat });
  await expect(mince).toContainText(/1\skg/);
  await expect(mince).toContainText('einfrieren');
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => rice.getByRole('button', { name: /Übernehmen/ }).click());
  // The block stays open for the other one.
  await expect(stock.locator('.shop-suggest__item')).toHaveCount(1);
  await afterPost(page, () => mince.getByRole('button', { name: /Übernehmen/ }).click());
  await expect(stock).toHaveCount(0);
  await expect(page.locator('.shop-item', { hasText: item })).toHaveCount(1);
  await expect(page.locator('.shop-item', { hasText: item })).toContainText(/6\skg/);
  // All packs count: six kilos of rice at 2 and two packs of meat at 5 euros.
  // Read from the way to the slip, because receipts the tests before saved today are in the sum.
  await expect(page.locator('button.abroad')).toContainText(/29\s€ bis zum Ausfuhrschein/);
  await page.locator('button.abroad').click();
  await expect(page.locator('#shop-abroad .share-row', { hasText: 'Fleisch' }).first()).not.toContainText('ohne Gewicht');
  await page.keyboard.press('Escape');

  for (const name of [item, meat]) await tickLine(page, name);
  // Both are in the trolley: nothing more to stock up on, also after a fresh load.
  await expect(stock).toHaveCount(0);
  await page.goto('/shopping');
  await expect(stock).toHaveCount(0);
  await unfoldTrip(page);
  for (const name of [home, there]) await removeShop(page, name);
});

test('Shopping abroad: what the trip saves, and the way there counts only by car', async ({ page }) => {
  const swiss = 'Testladen Zürich';
  const items = ['Testseife', 'Testkerzen'];
  // Lines other specs left behind have no price, and the trip is only judged when half of the list has one.
  const list = join(process.env.E2E_FRESH_DATA!, 'shopping-list.json');
  const before = await readFile(list, 'utf8').catch(() => '[]');
  await writeFile(list, '[]');
  await addShop(page, shop, 'Beispielplatz 1, 78462 Konstanz', 47.66, 9.17);
  await addShop(page, swiss, 'Beispielweg 2, 8000 Zürich', 47.38, 8.54);
  await page.goto('/shopping');
  for (const item of items) await addOwnLine(page, item);
  await pickMarket(page, new RegExp(`einkaufen \\(${swiss}\\)`));
  for (const item of items) await notePrice(page, item, '40,00');
  await pickMarket(page, new RegExp(`einkaufen \\(${shop}\\)`));
  await expect(page.locator('.abroad__gain')).toHaveCount(0);
  for (const item of items) await notePrice(page, item, '10,00');

  // The row says what is left, the sheet where it comes from.
  const row = page.locator('button.abroad');
  await expect(row.locator('.abroad__gain')).toContainText(/\+\d+\sCHF/);
  await row.click();
  const worth = page.getByTestId('trip-worth');
  const net = async () => Number(/\+(\d+)/.exec(await worth.locator('.trip-worth__net').innerText())?.[1]);
  await expect(worth.locator('.share-row')).toHaveCount(2);
  const driven = await net();
  await expectNoHorizontalScroll(page);

  // On foot or by train the way costs nothing; the sheet stays open, and the next visit remembers it.
  const car = worth.getByRole('button', { name: 'Mit dem Auto' });
  await expect(car).toHaveAttribute('aria-pressed', 'true');
  await afterPost(page, () => car.click());
  await expect(car).toHaveAttribute('aria-pressed', 'false');
  await expect(worth).toBeVisible();
  await expect(worth.locator('.share-row')).toHaveCount(1);
  expect(await net()).toBeGreaterThan(driven);
  await page.goto('/shopping');
  await row.click();
  await expect(car).toHaveAttribute('aria-pressed', 'false');
  await afterPost(page, () => car.click());
  await expect(worth.locator('.share-row')).toHaveCount(2);

  // Back to the empty state.
  await page.goto('/shopping');
  for (const item of items) await tickLine(page, item);
  await openDone(page);
  await afterPost(page, () => page.locator('form[action="/shopping/remove-done"] button').click());
  await unfoldTrip(page);
  await afterPost(page, () => page.getByRole('button', { name: 'Ohne Markt' }).click());
  await removeShop(page, swiss);
  await removeShop(page, shop);
  await writeFile(list, before);
});

test('Where a kind of food is mostly cheaper stands beside its heading, and a tap shows what it comes from', async ({ page }) => {
  const [here, there] = ['Testladen Dorf', 'Testladen Quartier'];
  const known = ['Testlauch', 'Testfenchel', 'Testkarotten'];
  const data = process.env.E2E_FRESH_DATA!;
  const files = ['shopping-list.json', 'shopping-prices.json', 'shopping-aisles.json'].map(name => join(data, name));
  const before = await Promise.all(files.map(file => readFile(file, 'utf8').catch(() => '[]')));
  const [list, prices, aisles] = files;
  const at = new Date().toISOString();
  await writeFile(list, '[]');
  await writeFile(aisles, JSON.stringify([...known, 'Testspinat'].map(name => ({ item: name.toUpperCase(), department: 'produce', at }))));
  await writeFile(prices, JSON.stringify(known.flatMap((name, i) => [[here, 4], [there, 3 - i / 2]].map(([market, amount]) =>
    ({ item: name.toUpperCase(), name, amount, market, at, currency: 'CHF' })))));
  await addShop(page, here, 'Beispielweg 1, 8000 Zürich', 47.38, 8.54);
  await addShop(page, there, 'Beispielweg 2, 8001 Zürich', 47.37, 8.54);
  await page.goto('/shopping');
  await addOwnLine(page, 'Testlauch');
  await pickMarket(page, new RegExp(`einkaufen \\(${here}\\)`));

  // The leek has both prices and an arrow of its own; only the spinach nobody compared needs the hint.
  const hint = page.getByTestId('shop-kind');
  await expect(hint).toHaveCount(0);
  await addOwnLine(page, 'Testspinat');
  await expect(hint).toContainText(/38\s?%/);
  await expect(hint).toContainText(there);
  await expectNoHorizontalScroll(page);
  await hint.click();
  const sheet = page.locator('.sheet:popover-open');
  await expect(sheet).toContainText(`Meist günstiger bei ${there} als bei ${here}`);
  await expect(sheet.locator('.share-row')).toHaveCount(3);
  await expectNoHorizontalScroll(page);
  await page.keyboard.press('Escape');

  // At the cheaper shop there is nothing to say.
  await pickMarket(page, new RegExp(`einkaufen \\(${there}\\)`));
  await expect(hint).toHaveCount(0);

  await unfoldTrip(page);
  await afterPost(page, () => page.getByRole('button', { name: 'Ohne Markt' }).click());
  for (const name of [there, here]) await removeShop(page, name);
  for (const [i, file] of files.entries()) await writeFile(file, before[i]);
});
