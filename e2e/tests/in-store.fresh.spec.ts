import { type BrowserContext, type Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, afterPost, addOwnLine, unfoldTrip, tickLine, watchClosedSheets, closedSheetsSeen } from './fixtures';

// Opening the app in a shop (js/in-store.js, docs/features/in-store.md): the list comes up with
// that market chosen. On the fresh household and alone, because it saves a market and a trip. Its
// own shops lie far from the ones of the other specs.

const shop = { name: 'Laden am Test', latitude: 46.2, longitude: 7.35 };
const nextDoor = { name: 'Laden daneben', latitude: 46.2005, longitude: 7.35 }; // 55 m further north
const line = 'Teststandort Birnen';
const trip = (page: Page) => page.locator('.trip-market').filter({ hasText: 'Du kaufst hier ein' });

const post = (page: Page, path: string, fields: Record<string, string>) => page.evaluate(async ([to, more]) => {
  const token = document.querySelector<HTMLInputElement>('input[name="__RequestVerificationToken"]')!.value;
  const res = await fetch(to, { method: 'POST', body: new URLSearchParams({ __RequestVerificationToken: token, ...more }) });
  if (!res.ok) throw new Error(`${to}: ${res.status}`);
}, [path, fields] as const);

const at = (context: BrowserContext, place: { latitude: number; longitude: number }, accuracy = 20) =>
  context.setGeolocation({ latitude: place.latitude, longitude: place.longitude, accuracy });
const switchedOn = (page: Page) => page.evaluate(() => localStorage.setItem('dao-in-store', '{"on":true}'));

const stored = (page: Page) => page.evaluate(() => (JSON.parse(localStorage.getItem('dao-in-store') ?? '{}') as { on?: boolean }).on);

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
  await afterPost(again, () => again.getByRole('button', { name: 'Ohne Markt' }).click());
  const later = await openApp(context);
  await expect(later).toHaveURL(/\/shopping$/);
  await expect(trip(later)).toHaveCount(0);
});

test('It stays out of the way: switched off, elsewhere, vague, a link, a tap, nothing to buy', async ({ page, context }) => {
  await at(context, shop);
  await page.evaluate(() => localStorage.setItem('dao-in-store', '{"on":false}'));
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

test('Chosen and ended by hand: the same visit leaves it at that', async ({ page, context }) => {
  await switchedOn(page);
  await page.reload();
  await unfoldTrip(page);
  await afterPost(page, () => page.locator('.market-tiles').getByRole('button', { name: shop.name }).click());
  await unfoldTrip(page);
  await afterPost(page, () => page.locator('.market-tiles').getByRole('button', { name: 'Ohne Markt' }).click());
  await at(context, shop);
  const app = await openApp(context);
  await expect(app).toHaveURL(/\/shopping$/);
  await expect(trip(app)).toHaveCount(0);
});

test('The app loads itself again while it looks for its place: the list opens all the same', async ({ page, context }) => {
  await at(context, shop);
  await switchedOn(page);
  const app = await context.newPage();
  await app.route('**/shopping/places', () => {}); // never answered before the reload
  await app.goto('/');
  await expect.poll(() => app.evaluate(() => sessionStorage.getItem('dao-in-store-opening'))).not.toBeNull();
  await app.unroute('**/shopping/places');
  await app.evaluate(() => location.reload()); // as js/app.js does it
  await expect(app).toHaveURL(/\/shopping$/);
  expect(await app.evaluate(() => sessionStorage.getItem('dao-in-store-opening'))).toBeNull();

  // A mark left behind long ago does not turn a reload by hand into an opening.
  await switchedOn(page);
  const later = await context.newPage();
  await later.route('**/shopping/places', route => route.abort());
  await later.goto('/');
  await expect.poll(() => later.evaluate(() => sessionStorage.getItem('dao-in-store-opening'))).toBeNull(); // its own opening is over
  await later.unroute('**/shopping/places');
  await later.evaluate(() => {
    localStorage.setItem('dao-in-store', '{"on":true}');
    sessionStorage.setItem('dao-in-store-opening', String(Date.now() - 120000));
  });
  await later.evaluate(() => location.reload());
  await stays(later, '/');
});

test('A tap before the app loads itself again: the list stays shut', async ({ page, context }) => {
  await at(context, shop);
  await switchedOn(page);
  const app = await context.newPage();
  await app.route('**/shopping/places', () => {});
  await app.goto('/');
  await expect.poll(() => app.evaluate(() => sessionStorage.getItem('dao-in-store-opening'))).not.toBeNull();
  await app.locator('h1').first().click();
  await app.unroute('**/shopping/places');
  await app.evaluate(() => location.reload());
  await stays(app, '/');
});

test('The list opens from its stored page: with the page transition, and no closed sheet shows', async ({ page, context }) => {
  await at(context, shop);
  await switchedOn(page);
  await page.goto('/shopping'); // stored by the service worker
  const app = await context.newPage();
  await watchClosedSheets(app);
  await app.addInitScript(() => {
    const seen = { moves: 0 };
    Object.assign(window, { seenOpening: seen });
    const start = document.startViewTransition.bind(document);
    document.startViewTransition = (...args: Parameters<typeof start>) => {
      const transition = start(...args);
      transition.ready.then(() => { seen.moves++; }, () => { });
      return transition;
    };
    // The position takes a moment, as on a phone: the page has settled by then.
    const locate = navigator.geolocation.getCurrentPosition.bind(navigator.geolocation);
    navigator.geolocation.getCurrentPosition = (...args) => { setTimeout(() => locate(...args), 1500); };
  });
  await app.goto('/');
  await expect(app).toHaveURL(/\/shopping$/);
  await expect(app.locator('.shop-item', { hasText: line })).toBeVisible();
  await app.waitForTimeout(500); // longer than a sheet takes to close
  expect(await closedSheetsSeen(app)).toEqual([]);
  expect(await app.evaluate(() => (window as unknown as { seenOpening: unknown }).seenOpening)).toEqual({ moves: 1 });
});

// Which animations and transitions started on or in the element since it was watched.
const watchMotion = (page: Page, selector: string) => page.evaluate(sel => {
  const seen: string[] = [];
  Object.assign(window, { seenMotion: seen });
  const note = (e: Event) => {
    if (e.target instanceof Element && e.target.closest(sel)) seen.push(e instanceof AnimationEvent ? e.animationName : (e as TransitionEvent).propertyName);
  };
  document.addEventListener('animationstart', note);
  document.addEventListener('transitionrun', note);
}, selector);
const motion = (page: Page) => page.evaluate(() => (window as unknown as { seenMotion: string[] }).seenMotion);

for (const reducedMotion of ['no-preference', 'reduce'] as const) {
  test(`Another market glides into the line, the question opens and closes its gap (${reducedMotion})`, async ({ page }) => {
    const still = reducedMotion === 'reduce';
    await page.emulateMedia({ reducedMotion });
    await page.goto('/shopping');
    await watchMotion(page, '[data-trip-line]');
    expect(await motion(page)).toEqual([]); // not by being opened
    for (const name of [shop.name, 'Ohne Markt']) {
      await unfoldTrip(page);
      await watchMotion(page, '[data-trip-line]');
      await afterPost(page, () => page.locator('.market-tiles').getByRole('button', { name }).click());
      await expect.poll(() => motion(page)).toContain(still ? 'instant-fade' : 'market-in');
    }

    const ask = page.locator('[data-in-store-ask]');
    await page.evaluate(() => localStorage.removeItem('dao-in-store'));
    await watchMotion(page, '[data-in-store-ask]');
    for (const shown of [true, false]) {
      await ask.evaluate((el, hide) => { el.hidden = hide; }, !shown);
      await expect.poll(() => motion(page)).toContain('opacity');
      // Without motion the gap opens at once, and closes at once after the fade.
      expect((await motion(page)).includes('height')).toBe(!still || !shown);
      await (shown ? expect(ask).toBeVisible() : expect(ask).toBeHidden());
      await watchMotion(page, '[data-in-store-ask]');
    }

    // Halfway through its fade it still has its place, so the list below does not jump up before.
    if (!still) return;
    await ask.evaluate(el => { el.hidden = false; });
    await expect(ask).toHaveCSS('opacity', '1');
    const full = (await ask.boundingBox())!.height;
    const half = await ask.evaluate(el => {
      el.hidden = true;
      for (const a of el.getAnimations()) { a.pause(); a.currentTime = 50; }
      return { height: el.getBoundingClientRect().height, opacity: Number(getComputedStyle(el).opacity) };
    });
    expect(half.height).toBe(full);
    expect(half.opacity).toBeGreaterThan(0);
    expect(half.opacity).toBeLessThan(1);
  });
}

test('Without a signal: the stored places count, also those that were shut when they were stored', async ({ page, context }) => {
  const known = await page.evaluate(async () => (await fetch('/shopping/places')).json() as Promise<{ markets: { shut: boolean }[] }>);
  for (const market of known.markets) market.shut = true;
  await page.evaluate(places => localStorage.setItem('dao-in-store', JSON.stringify({ on: true, places })), known);
  await at(context, shop);
  const app = await context.newPage();
  await app.addInitScript(() => {
    const usual = window.fetch;
    window.fetch = (to, init) => to === '/shopping/places' ? Promise.reject(new TypeError('offline')) : usual(to, init);
  });
  await app.goto('/');
  await expect(app).toHaveURL(/\/shopping$/);
});

test('Refused because others are shopping: the list opens and the next opening asks again', async ({ page, context }) => {
  await at(context, shop);
  await switchedOn(page);
  let asked = 0;
  await context.route('**/shopping/arrived', route => { asked++; return route.fulfill({ status: 409 }); });
  for (const times of [1, 2]) {
    await expect(await openApp(context)).toHaveURL(/\/shopping$/);
    expect(asked).toBe(times);
  }
});

for (const by of ['tap', 'scan']) {
  test(`Gone on to the next shop after a tick by ${by}: the trip comes along`, async ({ page, context }) => {
    const next = { name: 'Laden im Nachbarort', latitude: 46.3, longitude: 7.35 };
    await post(page, '/shopping/markets/own', { name: next.name, lat: String(next.latitude), lon: String(next.longitude) });
    await addOwnLine(page, 'Reiswaffeln');
    await switchedOn(page);
    await unfoldTrip(page);
    await afterPost(page, () => page.locator('.market-tiles').getByRole('button', { name: shop.name }).click());
    if (by === 'tap') await tickLine(page, 'Reiswaffeln');
    else {
      await page.goto('/shopping?scan=2000000000060');
      await afterPost(page, () => page.locator('#scan').getByRole('button', { name: 'Reiswaffeln abhaken' }).click());
    }
    await at(context, next);
    const app = await openApp(context);
    await expect(app).toHaveURL(/\/shopping$/);
    await expect(trip(app)).toContainText(next.name);
  });
}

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

const permissions = async (page: Page) => {
  await page.goto('/profile');
  await page.getByTestId('permissions-row').click();
  return page.getByRole('switch', { name: 'Liste im Markt von selbst öffnen' });
};

test('The switch in the settings: allowed counts as on; a refusal says what to do', async ({ page }) => {
  let toggle = await permissions(page);
  await expect(toggle).toBeChecked();
  await toggle.click();
  await expect(toggle).not.toBeChecked();
  toggle = await permissions(page);
  await expect(toggle).not.toBeChecked(); // switched off by hand stays off

  await page.evaluate(() => {
    navigator.geolocation.getCurrentPosition = (_, fail) => fail?.({ code: 1 } as GeolocationPositionError);
  });
  await toggle.click();
  await expect(page.getByText('Standort nicht verfügbar')).toBeVisible();
  await expect(toggle).not.toBeChecked();
});

test('The way to a lasting permission shows only on an iPhone that refused at the start', async ({ page, context }) => {
  await context.addInitScript(() => {
    Object.defineProperty(navigator, 'userAgent', { value: 'iPhone' });
    if (localStorage.getItem('test-refuse')) navigator.geolocation.getCurrentPosition = (_, fail) => fail?.({ code: 1 } as GeolocationPositionError);
  });
  await at(context, shop);
  const way = page.getByText('Einstellungen → Apps → Safari → Standort');
  await expect(await permissions(page)).toBeVisible();
  await expect(way).toBeHidden();

  await switchedOn(page);
  await page.evaluate(() => localStorage.setItem('test-refuse', '1'));
  const app = await openApp(context);
  await expect.poll(() => stored(app)).toBe(false);
  await permissions(page);
  await expect(way).toBeVisible();

  await page.evaluate(() => localStorage.removeItem('test-refuse'));
  const toggle = await permissions(page);
  await toggle.click();
  await expect(way).toBeHidden();
});

test('Another market is one tap away, and back again', async ({ page }) => {
  await post(page, '/shopping/markets/own', { name: nextDoor.name, lat: String(nextDoor.latitude), lon: String(nextDoor.longitude) });
  await page.goto('/shopping');
  const tile = (name: string) => page.locator('.market-tiles').getByRole('button', { name });
  for (const name of [shop.name, nextDoor.name, shop.name]) {
    await unfoldTrip(page);
    await afterPost(page, () => tile(name).click());
    await expect(page.locator('.trip-market__fold')).not.toHaveAttribute('open', '');
    await expect(trip(page).locator('summary')).toContainText(name);
  }
  await unfoldTrip(page);
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => tile('Ohne Markt').click());
  await expect(trip(page)).toHaveCount(0);
});

// The tests' browser has the location allowed, which alone counts as a yes.
const notAskedYet = (context: BrowserContext, refuse = false) => context.addInitScript(no => {
  navigator.permissions.query = () => Promise.resolve({ state: 'prompt' } as PermissionStatus);
  if (no) navigator.geolocation.getCurrentPosition = (_, fail) => fail?.({ code: 1 } as GeolocationPositionError);
}, refuse);

test('Asked once while ticking: yes turns it on and chooses the market here', async ({ page, context }) => {
  await notAskedYet(context);
  await at(context, shop);
  for (const more of ['Testfrage Eins', 'Testfrage Zwei']) await addOwnLine(page, more);
  await page.evaluate(() => localStorage.removeItem('dao-in-store'));
  await page.reload();
  const ask = page.getByRole('group', { name: 'Im Markt von selbst öffnen?' });
  await tickLine(page, 'Testfrage Eins');
  await expect(ask).toBeHidden();
  await tickLine(page, 'Testfrage Zwei');
  await expect(ask).toBeVisible();
  await expectNoHorizontalScroll(page);
  await ask.getByRole('button', { name: 'Ja' }).click();
  await expect(ask).toBeHidden();
  await expect(trip(page)).toContainText(shop.name);
  expect(await stored(page)).toBe(true);
});

test('No, or the system turned down: off without a word, and never asked again', async ({ page, context }) => {
  await notAskedYet(context, true);
  for (const more of ['Testfrage Eins', 'Testfrage Zwei']) await addOwnLine(page, more);
  for (const answer of ['Nein', 'Ja']) {
    await page.evaluate(() => localStorage.removeItem('dao-in-store'));
    await page.reload();
    const ask = page.getByRole('group', { name: 'Im Markt von selbst öffnen?' });
    for (const each of ['Testfrage Eins', 'Testfrage Zwei']) await tickLine(page, each);
    await ask.getByRole('button', { name: answer }).click();
    await expect.poll(() => stored(page)).toBe(false);
    await expect(ask).toBeHidden();
    await expect(page.getByText('Standort nicht verfügbar')).toHaveCount(0);
    await post(page, '/shopping/clear', {});
    await page.reload();
    for (const more of [line, 'Testfrage Eins', 'Testfrage Zwei']) await addOwnLine(page, more);
    for (const each of ['Testfrage Eins', 'Testfrage Zwei']) await tickLine(page, each);
    await expect(ask).toBeHidden();
    await post(page, '/shopping/clear', {});
    await page.reload();
    for (const more of [line, 'Testfrage Eins', 'Testfrage Zwei']) await addOwnLine(page, more);
  }
});
