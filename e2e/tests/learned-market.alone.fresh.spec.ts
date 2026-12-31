import { type Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, afterPost, addOwnLine, unfoldTrip } from './fixtures';

// Two own brands of one chain tell the shop (docs/features/learned-market.md). On the fresh
// household and alone, because it chooses favourite markets and a trip. The number field stands
// in for the camera.

const migros = 'node/e2e-11';
const coop = 'node/e2e-12';
const trip = (page: Page) => page.locator('.trip-market').filter({ hasText: 'Du kaufst hier ein' });

const post = (page: Page, path: string, fields: Record<string, string>) => page.evaluate(async ([to, more]) => {
  const token = document.querySelector<HTMLInputElement>('input[name="__RequestVerificationToken"]')!.value;
  const res = await fetch(to, { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: token, ...more }) });
  if (!res.ok) throw new Error(`${to}: ${res.status}`);
}, [path, fields] as const);

async function cleanUp(page: Page): Promise<void> {
  await page.goto('/shopping');
  const now = await page.evaluate(async () => (await (await fetch('/shopping/places')).json()) as { markets: { id: string }[] });
  await post(page, '/shopping/market', { id: '' });
  for (const market of now.markets) await post(page, '/shopping/markets/favorite', { id: market.id });
  await post(page, '/shopping/clear', {});
}

test.beforeEach(async ({ page }) => {
  await cleanUp(page);
  await post(page, '/shopping/markets/favorite', { id: migros });
  await post(page, '/shopping/markets/favorite', { id: coop });
  // The last trip was at the other shop, so a repeated run does not count as ended at this one.
  await post(page, '/shopping/market', { id: coop });
  await post(page, '/shopping/market', { id: '' });
});
test.afterEach(async ({ page }) => cleanUp(page));

test('Two own brands set the market, and ended by hand it stays ended', { tag: '@ingest' }, async ({ page }) => {
  const sheet = page.locator('#scan');
  const scan = async (code: string) => {
    await sheet.getByLabel('Oder Nummer eintippen').fill(code);
    await afterPost(page, () => sheet.getByRole('button', { name: 'Prüfen' }).click());
  };
  const tick = (name: string) => afterPost(page, () => sheet.getByRole('button', { name: `${name} abhaken` }).click());

  await page.goto('/shopping');
  await addOwnLine(page, 'Reiswaffeln');
  await addOwnLine(page, 'Hirsebrei');
  await addOwnLine(page, 'Brot');
  await page.getByRole('button', { name: 'Produkt prüfen' }).click();
  await scan('2000000000060');
  await afterPost(page, () => sheet.getByRole('link', { name: 'Nächstes Produkt' }).click());
  await scan('2000000000077');
  await tick('Hirsebrei');
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect(trip(page)).toContainText('Migros Beispielplatz');
  await expectNoHorizontalScroll(page);

  await unfoldTrip(page);
  await afterPost(page, () => page.getByRole('button', { name: 'Ohne Markt' }).click());
  await expect(trip(page)).toHaveCount(0);

  await page.getByRole('button', { name: 'Produkt prüfen' }).click();
  await scan('2000000000060');
  await tick('Reiswaffeln');
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect(trip(page)).toHaveCount(0);
});
