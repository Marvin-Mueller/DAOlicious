import { type BrowserContext, type Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, afterPost, addOwnLine, unfoldTrip } from './fixtures';

// Opening the app in a shop (js/in-store.js, docs/features/in-store.md): the list comes up with
// that market chosen. On the fresh household and alone, because it saves a market and a trip. Its
// own shops lie far from the ones of the other specs.

const shop = { name: 'Laden am Test', latitude: 46.2, longitude: 7.35 };
const nextDoor = { name: 'Laden daneben', latitude: 46.2005, longitude: 7.35 }; // 55 m further north
const line = 'Teststandort Birnen';
const trip = (page: Page) => page.locator('.trip-market');

const post = (page: Page, path: string, fields: Record<string, string>) => page.evaluate(async ([to, more]) => {
  const token = document.querySelector<HTMLInputElement>('input[name="__RequestVerificationToken"]')!.value;
  const res = await fetch(to, { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: token, ...more }) });
  if (!res.ok) throw new Error(`${to}: ${res.status}`);
}, [path, fields] as const);

const at = (context: BrowserContext, place: { latitude: number; longitude: number }, accuracy = 20) =>
  context.setGeolocation({ latitude: place.latitude, longitude: place.longitude, accuracy });
const switchedOn = (page: Page) => page.evaluate(() => localStorage.setItem('dao-in-store', '{"on":true}'));

// A new start as from the home screen: a fresh window without a page before it.
const openApp = async (context: BrowserContext, path = '/') => {
  const app = await context.newPage();
  await app.goto(path);
  return app;
};
// Long enough for the places and the position; nothing is expected to happen.
const stays = async (page: Page, path: string) => {
  await page.waitForTimeout(1500);
  expect(new URL(page.url()).pathname).toBe(path);
};

async function cleanUp(page: Page): Promise<void> {
  await page.goto('/shopping');
  const id = await page.evaluate(async () => (await (await fetch('/shopping/places')).json()) as { trip: string | null; markets: { id: string }[] });
  if (id.trip) await post(page, '/shopping/market', { id: id.trip });
  for (const market of id.markets) await post(page, '/shopping/markets/favorite', { id: market.id });
  await post(page, '/shopping/clear', {});
}

test.beforeEach(async ({ page, context }) => {
  await context.grantPermissions(['geolocation']);
  await cleanUp(page);
  await addOwnLine(page, line);
  await post(page, '/shopping/markets/own', { name: shop.name, lat: String(shop.latitude), lon: String(shop.longitude) });
});
test.afterEach(async ({ page }) => cleanUp(page));

test('Opened in the shop: the list is there, with this market', async ({ page, context }) => {
  await at(context, shop);
  await switchedOn(page);
  const app = await openApp(context);
  await expect(app).toHaveURL(/\/shopping$/);
  await expect(trip(app)).toContainText(shop.name);
  await expect(app.locator('.shop-item', { hasText: line })).toBeVisible();

  // Opened again on the same visit: still here, and the trip has not ended.
  const again = await openApp(context);
  await expect(again).toHaveURL(/\/shopping$/);
  await expect(trip(again)).toContainText(shop.name);

  // Ended by hand: the same visit does not choose the market again.
  await unfoldTrip(again);
  await afterPost(again, () => again.getByRole('button', { name: 'Nicht hier' }).click());
  const later = await openApp(context);
  await expect(later).toHaveURL(/\/shopping$/);
  await expect(trip(later)).toHaveCount(0);
});

test('It stays out of the way: not switched on, elsewhere, vague, a link, a tap, nothing to buy', async ({ page, context }) => {
  await at(context, shop);
  await stays(await openApp(context), '/');

  await switchedOn(page);
  await at(context, { latitude: shop.latitude + 0.01, longitude: shop.longitude }); // 1.1 km away
  await stays(await openApp(context), '/');
  await at(context, shop, 2000);
  await stays(await openApp(context), '/');

  await at(context, shop);
  await stays(await openApp(context, '/diary'), '/diary');

  const held = await context.newPage();
  await held.route('**/shopping/places', async route => { await new Promise(r => setTimeout(r, 600)); await route.continue(); });
  await held.goto('/');
  await held.locator('h1').first().click();
  await stays(held, '/');

  await page.goto('/shopping');
  await post(page, '/shopping/clear', {});
  await stays(await openApp(context), '/');
});

test('Two shops next to each other: the list opens, the market is left to the person', async ({ page, context }) => {
  await post(page, '/shopping/markets/own', { name: nextDoor.name, lat: String(nextDoor.latitude), lon: String(nextDoor.longitude) });
  await at(context, { latitude: 46.20025, longitude: shop.longitude }, 40);
  await switchedOn(page);
  const app = await openApp(context);
  await expect(app).toHaveURL(/\/shopping$/);
  await expect(trip(app)).toHaveCount(0);
});

test('Back in the app after a while on a tab: the list opens; after a moment it does not', async ({ page, context }) => {
  await at(context, { latitude: 47, longitude: 9 });
  await switchedOn(page);
  const app = await context.newPage();
  await app.clock.install();
  await app.goto('/week');
  const look = (state: string) => app.evaluate(s => {
    Object.defineProperty(document, 'visibilityState', { value: s, configurable: true });
    document.dispatchEvent(new Event('visibilitychange'));
  }, state);
  await at(context, shop);
  await look('hidden');
  await app.clock.fastForward(60_000);
  await look('visible');
  await stays(page, '/shopping');
  await expect(app).toHaveURL(/\/week$/);
  await look('hidden');
  await app.clock.fastForward(6 * 60_000);
  await look('visible');
  await expect(app).toHaveURL(/\/shopping$/);
});

test('A list left at once three times stays closed there, until the switch is set again', async ({ page, context }) => {
  await at(context, shop);
  await switchedOn(page);
  for (let i = 0; i < 3; i++) {
    const app = await openApp(context);
    await expect(app).toHaveURL(/\/shopping$/);
    await afterPost(app, () => app.goBack().then(() => {}));
    await expect.poll(() => app.evaluate(() => Object.values(JSON.parse(localStorage.getItem('dao-in-store')!).left as object)[0])).toBe(i + 1);
    await app.close();
  }
  await stays(await openApp(context), '/');
});

test('Switched on from the trip card, off in the settings; a refusal says what to do', async ({ page, context }) => {
  await at(context, shop);
  const toggle = page.getByRole('switch', { name: 'Liste im Markt von selbst öffnen' });
  await expect(toggle).toHaveCount(0); // no market chosen: no question
  const { markets } = await page.evaluate(async () => (await (await fetch('/shopping/places')).json()) as { markets: { id: string }[] });
  await post(page, '/shopping/market', { id: markets[0]!.id });
  await page.goto('/shopping');
  await expect(toggle).toBeHidden(); // the line alone, until it is unfolded
  await unfoldTrip(page);

  await page.evaluate(() => {
    navigator.geolocation.getCurrentPosition = (_, fail) => fail?.({ code: 1 } as GeolocationPositionError);
  });
  await toggle.click();
  await expect(page.getByText('Standort nicht verfügbar')).toBeVisible();
  await expect(toggle).not.toBeChecked();

  await page.reload();
  await toggle.click();
  await expect(toggle).toBeEnabled();
  await expect(toggle).toBeChecked();
  await expectNoHorizontalScroll(page);

  await page.goto('/profile');
  await page.getByTestId('permissions-row').click();
  await expect(toggle).toBeChecked();
  await toggle.click();
  await expect(toggle).not.toBeChecked();
  await page.goto('/shopping');
  await expect(toggle).not.toBeChecked();
});

test('The way to a lasting permission shows only on an iPhone that refused at the start', async ({ page, context }) => {
  await context.addInitScript(() => {
    Object.defineProperty(navigator, 'userAgent', { value: 'iPhone' });
    if (localStorage.getItem('test-refuse')) navigator.geolocation.getCurrentPosition = (_, fail) => fail?.({ code: 1 } as GeolocationPositionError);
  });
  await at(context, shop);
  const { markets } = await page.evaluate(async () => (await (await fetch('/shopping/places')).json()) as { markets: { id: string }[] });
  await post(page, '/shopping/market', { id: markets[0]!.id });
  await page.goto('/shopping');
  await unfoldTrip(page);
  const way = trip(page).getByText('Einstellungen → Apps → Safari');
  await expect(trip(page).getByRole('switch')).toBeVisible();
  await expect(way).toBeHidden();

  await switchedOn(page);
  await page.evaluate(() => localStorage.setItem('test-refuse', '1'));
  const app = await openApp(context);
  await expect.poll(() => app.evaluate(() => JSON.parse(localStorage.getItem('dao-in-store')!).on)).toBe(false);
  await page.goto('/shopping');
  await expect(way).toBeVisible();

  await page.evaluate(() => localStorage.removeItem('test-refuse'));
  await page.reload();
  await trip(page).getByRole('switch').click();
  await expect(way).toBeHidden();
});
