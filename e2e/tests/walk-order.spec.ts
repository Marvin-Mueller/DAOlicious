import { test as base, type Locator, type Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, afterPost , savePerson, openItem, pickMarket } from './fixtures';
import { dragRow } from './drag-row';

// "Our walking order" at the chosen market (scripts/e2e.sh seeds one made-up favourite):
// moving a department in the sheet keeps the sheet open, moves the row and reorders the list.
// The trip and the order are shared server state, so only the phone run taps through it.

const market = 'Quartiermarkt Demo';

// Playwright calls a message visible that a sheet covers: ask the page what lies on top there.
async function expectMessageOnTop(page: Page): Promise<void> {
  const notice = page.locator('.notice--client');
  await expect(notice).toBeVisible();
  await expect.poll(() => notice.evaluate(el => {
    (el as HTMLElement).style.pointerEvents = 'auto'; // a toast lets taps through, and so the hit test
    const box = el.getBoundingClientRect();
    return el.contains(document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2));
  })).toBe(true);
}

// The carried row lies under the finger, inside the sheet's width.
const expectUnderFinger = (page: Page) => (x: number, y: number): Promise<void> => expect(async () => {
  const lifted = page.locator('#walk-order .is-lifted');
  await expect(lifted).toHaveCount(1);
  const row = (await lifted.boundingBox())!;
  const list = (await page.locator('#walk-order .walk-order__list').boundingBox())!;
  expect(row.y).toBeLessThan(y);
  expect(row.y + row.height).toBeGreaterThan(y);
  expect(row.x).toBeLessThan(x);
  expect(Math.abs(row.x - list.x)).toBeLessThan(2);
}).toPass({ timeout: 5000 });

// A failed test leaves neither its market nor its order to the next one or to its own retry.
base.afterEach(async ({ page }, info) => {
  if (info.status === info.expectedStatus) return;
  await page.context().unrouteAll({ behavior: 'ignoreErrors' });
  await page.context().setOffline(false);
  await page.goto('/shopping');
  const tap = async (target: Locator) => {
    if (await target.isVisible()) await afterPost(page, () => target.click({ timeout: 3000 })).catch(() => {});
  };
  const open = page.getByRole('button', { name: `Laufweg bei ${market} anpassen` });
  if (await open.isVisible()) {
    await open.click();
    await tap(page.locator('#walk-order').getByRole('button', { name: 'Übliche Reihenfolge' }));
    await page.goto('/shopping');
  }
  for (let i = 0; i < 3; i++) await tap(page.getByRole('button', { name: 'Nicht mehr hier' }).first());
});

test('Market sheet: a long list scrolls inside the sheet, its head stays reachable', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone height only');
  await page.goto('/shopping');
  await page.locator('button[popovertarget="shop-markets"]').first().click();
  const sheet = page.locator('#shop-markets');
  await expect(sheet).toBeVisible();
  // As many markets as a household with several chains has.
  await sheet.locator('.list').evaluate(list => {
    for (let i = 0; i < 9; i++) list.append(list.firstElementChild!.cloneNode(true));
  });
  await expect(sheet.getByRole('button', { name: 'Fertig' })).toBeInViewport({ ratio: 1 });
  expect(await sheet.evaluate(el => el.scrollHeight > el.clientHeight)).toBe(true);
});

test('Walking order: a department moves up and the list follows', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared trip state, phone run only');

  // Two departments on the list: own entries land in "other", a recipe brings produce.
  await page.goto('/recipe/yellow-kartoffelgratin');
  await afterPost(page, () => page.locator('button[form="shop-cta"]').first().click());
  await page.goto('/shopping');
  const own = `Laufweg-Test ${Date.now()}`;
  await page.locator('#shop-add-name').fill(own);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());

  // Choose the market for this trip.
  await pickMarket(page, `Hier einkaufen (${market})`);
  const open = page.getByRole('button', { name: `Laufweg bei ${market} anpassen` });
  await expect(open).toBeVisible();

  const headings = page.locator('.shop-group__title');
  await expect(headings.last()).toHaveText('Weiteres');

  await open.click();
  const sheet = page.locator('#walk-order');
  await expect(sheet).toBeVisible();
  const rows = sheet.locator('.walk-order__row');
  await expect(rows.first()).toHaveAttribute('data-department', 'produce');

  // "Weiteres" is last; nine taps up put it first, the sheet stays open throughout.
  for (let i = 0; i < 9; i++) {
    await afterPost(page, () => sheet.getByRole('button', { name: 'Weiteres nach oben' }).click());
    await expect(sheet).toBeVisible();
  }
  await expect(rows.first()).toHaveAttribute('data-department', 'other');
  await expect(sheet.getByRole('button', { name: 'Weiteres nach oben' })).toBeDisabled();
  await expectNoHorizontalScroll(page);

  await sheet.locator('button[popovertargetaction="hide"]').click();
  await expect(sheet).toBeHidden();
  await expect(headings.first()).toHaveText('Weiteres');

  // Dragged by its grip to the third place, with a finger: the sheet stays open and the list follows.
  await open.click();
  const grips = sheet.locator('[data-reorder-grip]');
  await expect(grips.first()).toBeVisible();
  await sheet.evaluate(el => Promise.all(el.getAnimations().map(a => a.finished))); // springs open
  await afterPost(page, () => dragRow(page, grips.nth(0), grips.nth(2), expectUnderFinger(page)));
  await expect(rows.nth(2)).toHaveAttribute('data-department', 'other');
  await expect(rows.locator('.walk-order__pos')).toHaveText(Array.from({ length: await rows.count() }, (_, i) => String(i + 1)));
  await expect(rows.first()).toHaveAttribute('data-department', 'produce');
  await expect(sheet).toBeVisible();

  // Offline nothing can be stored: a middle row and the last one go back, and the app says so.
  const order = () => rows.evaluateAll(all => all.map(r => (r as HTMLElement).dataset.department));
  const stored = await order();
  await page.context().setOffline(true);
  for (const from of [4, stored.length - 1]) {
    await dragRow(page, grips.nth(from), grips.nth(from - 2));
    await expectMessageOnTop(page);
    expect(await order()).toEqual(stored);
  }
  await page.context().setOffline(false);
  await page.goto('/shopping'); // back online the page refreshes by itself: start from a quiet one
  await open.click();
  await expect(grips.first()).toBeVisible();
  await sheet.evaluate(el => Promise.all(el.getAnimations().map(a => a.finished)));

  // While a drop is being saved the list takes no other drag, so none gets lost.
  // Routed on the context: the service worker sends the post, which page.route does not see.
  let release = () => {};
  const held = new Promise<void>(resolve => { release = resolve; });
  await page.context().route('**/shopping/walk', async route => { await held; await route.continue(); });
  await afterPost(page, async () => {
    await dragRow(page, grips.nth(2), grips.nth(0));
    await expect(rows.first()).toHaveAttribute('data-department', 'other');
    await expect(rows.first().locator('.walk-order__pos')).toHaveText('1'); // counted before the answer
    await dragRow(page, grips.nth(4), grips.nth(1));
    expect((await order())[4]).toBe(stored[4]);
    release();
  });
  await page.context().unroute('**/shopping/walk');
  expect(await order()).toEqual(['other', ...stored.filter(d => d !== 'other')]);
  await dragRow(page, grips.nth(1), grips.nth(1)); // free again, a tap changes nothing
  await expect(page.locator('[data-saving]')).toHaveCount(0);

  await sheet.locator('button[popovertargetaction="hide"]').click();

  // Back to the usual order, then end the trip so other tests see the plain list.
  await open.click();
  await afterPost(page, () => sheet.getByRole('button', { name: 'Übliche Reihenfolge' }).click());
  await expect(rows.first()).toHaveAttribute('data-department', 'produce');
  await sheet.locator('button[popovertargetaction="hide"]').click();
  await expect(headings.last()).toHaveText('Weiteres');
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
  await expect(open).toBeHidden();
  // Same market again: the market of the last trip leads the list and says so.
  await page.locator('.shop-market-card').click();
  const again = page.locator('.market__trip').first();
  await expect(again).toHaveText(/^Wieder hier einkaufen/);
  await expect(again).toHaveAccessibleName(`Wieder hier einkaufen (${market})`);
  await expectNoHorizontalScroll(page);
});

test('Walking order: the carried row stays under the finger, and waits for an answer on its way', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared trip state, phone run only');
  test.slow(); // several drags at four sizes, two of them held for two seconds
  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(`Laufweg-Finger ${Date.now()}`);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  await pickMarket(page, `Hier einkaufen (${market})`);
  const open = page.getByRole('button', { name: `Laufweg bei ${market} anpassen` });
  const sheet = page.locator('#walk-order');
  const rows = sheet.locator('.walk-order__row');
  const grips = sheet.locator('[data-reorder-grip]');
  const order = () => rows.evaluateAll(all => all.map(r => (r as HTMLElement).dataset.department!));
  const openSheet = async () => {
    await open.click();
    await expect(grips.first()).toBeVisible();
    await sheet.evaluate(el => Promise.all(el.getAnimations().map(a => a.finished)));
  };

  // On the phone, and on a wide screen, where the sheet stands in the middle.
  const phone = page.viewportSize()!;
  for (const size of [phone, { width: 1440, height: 900 }]) {
    await page.setViewportSize(size);
    await openSheet();
    await afterPost(page, () => dragRow(page, grips.nth(3), grips.nth(1), expectUnderFinger(page)));
    await sheet.locator('button[popovertargetaction="hide"]').click();
  }

  // In a low window the list scrolls while the row is held near the sheet's lower edge.
  await page.setViewportSize({ width: phone.width, height: 420 });
  await openSheet();
  const top = () => sheet.evaluate(el => el.scrollTop);
  await sheet.evaluate(el => { el.scrollTop = 60; });
  const before = await top();
  expect(before).toBeGreaterThan(0);
  await afterPost(page, () => dragRow(page, grips.nth(1), grips.nth(3), async (x, y) => {
    await expectUnderFinger(page)(x, y);
    await sheet.evaluate(el => { el.scrollTop += 80; });
    await expect.poll(top).toBeGreaterThan(before);
    await expectUnderFinger(page)(x, y);
  }));

  // Held at the sheet's lower edge the list scrolls to its end and stops there.
  const rest = sheet.locator('.walk-order__row:not(.is-lifted)');
  for (const [height, iPhone] of [[phone.height, false], [420, false], [420, true]] as const) {
    // On an iPhone the library places the carried row in another way.
    if (iPhone) await page.addInitScript(() => Object.defineProperty(navigator, 'userAgent', { value: 'iPhone' }));
    await page.setViewportSize({ width: phone.width, height });
    await page.goto('/shopping');
    await openSheet();
    const box = (await sheet.boundingBox())!;
    const length = await sheet.evaluate(el => el.scrollHeight);
    await afterPost(page, () => dragRow(page, grips.nth(1), box.y + box.height - 8, async (x, y) => {
      await page.waitForTimeout(2000); // long enough for the edge scrolling to run away
      expect(Math.abs(await sheet.evaluate(el => el.scrollHeight) - length)).toBeLessThan(5); // a line's width may come or go
      await expect(rest.last()).toBeInViewport();
      await expectUnderFinger(page)(x, y);
    }));
  }
  await page.setViewportSize(phone);

  // The answer to a tap on "up" would exchange the rows under a carried one: no drag until then.
  await page.goto('/shopping');
  await openSheet();
  const stored = await order();
  let release = () => {};
  const held = new Promise<void>(resolve => { release = resolve; });
  let posts = 0;
  await page.context().route('**/shopping/walk', async route => { posts++; await held; await route.continue(); });
  await afterPost(page, async () => {
    await rows.nth(3).locator('button').first().click();
    await dragRow(page, grips.nth(3), grips.nth(6), async () => {
      await expect(sheet.locator('.is-lifted')).toHaveCount(0);
      release();
    });
  });
  await page.context().unroute('**/shopping/walk');
  expect(await order()).toEqual([...stored.slice(0, 2), stored[3], stored[2], ...stored.slice(4)]);
  expect(posts).toBe(1);

  await afterPost(page, () => sheet.getByRole('button', { name: 'Übliche Reihenfolge' }).click());
  await sheet.locator('button[popovertargetaction="hide"]').click();
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
});

// Without the fixtures' console check: the browser itself logs the request that fails here.
base('Walking order: a drop that cannot be saved goes back', async ({ page }, info) => {
  base.skip(info.project.name !== 'handy', 'shared trip state, phone run only');
  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(`Laufweg-Fehler ${Date.now()}`);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  await pickMarket(page, `Hier einkaufen (${market})`);
  await page.getByRole('button', { name: `Laufweg bei ${market} anpassen` }).click();
  const sheet = page.locator('#walk-order');
  const grips = sheet.locator('[data-reorder-grip]');
  await expect(grips.first()).toBeVisible();
  await sheet.evaluate(el => Promise.all(el.getAnimations().map(a => a.finished)));
  const order = () => sheet.locator('.walk-order__row').evaluateAll(all => all.map(r => (r as HTMLElement).dataset.department));
  const stored = await order();

  await page.context().route('**/shopping/walk', route => route.abort());
  const refused = page.context().waitForEvent('requestfailed', r => r.url().endsWith('/shopping/walk'));
  await dragRow(page, grips.nth(3), grips.nth(1));
  await refused;
  await expect.poll(order).toEqual(stored);
  await expectMessageOnTop(page);
  await expect(page.locator('[data-saving]')).toHaveCount(0);

  await page.context().unroute('**/shopping/walk');

  // The message lies over the sheet only while there is one: once it is closed the page follows
  // the household again, and the message still fades out at its time.
  await sheet.locator('button[popovertargetaction="hide"]').click();
  await expect(sheet).toBeHidden();
  await expect(page.locator('.notice--client')).toBeVisible();
  await expect(page.locator(':popover-open')).toHaveCount(0);
  const other = await page.context().newPage();
  await other.goto('/shopping');
  const line = `Laufweg-Zweite ${Date.now()}`;
  await other.locator('#shop-add-name').fill(line);
  await afterPost(other, () => other.locator('form[action="/shopping/own"] button[type=submit]').click());
  await other.close();
  await expect(page.locator('.shop-item__name', { hasText: line })).toBeVisible();
  await expect(page.locator('.notice--client')).toHaveCount(0, { timeout: 10_000 });

  await page.goto('/shopping');
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
});

// Shopping together (docs/features/shopping-together.md): in the same file as the walking order, so the two
// never share the trip at the same time (one worker runs a file's tests in order).
test('Shopping together: split by department, give one away, stop', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared trip state, phone run only');

  // A second person to shop with (deleted again at the end).
  await page.goto('/profile/person/new');
  await page.locator('#name').fill('Kim');
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile\?saved=1/);

  // Two departments on the list, then the market for this trip.
  await page.goto('/recipe/yellow-kartoffelgratin');
  await afterPost(page, () => page.locator('button[form="shop-cta"]').first().click());
  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(`Zusammen-Test ${Date.now()}`);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  await pickMarket(page, `Hier einkaufen (${market})`);

  // The sheet: pick both people, start.
  await page.getByRole('button', { name: 'Gemeinsam einkaufen' }).click();
  const sheet = page.locator('#together-sheet');
  await expect(sheet).toBeVisible();
  const chips = sheet.locator('label.chip');
  expect(await chips.count()).toBeGreaterThanOrEqual(2);
  for (const chip of await chips.all()) {
    if (!(await chip.locator('input').isChecked())) await chip.click();
  }
  await afterPost(page, () => sheet.getByRole('button', { name: "Los geht's" }).click());

  // Each person walks a stretch of the store; every open department belongs to someone.
  const together = page.locator('.together');
  await expect(together.locator('.together__status')).toHaveText('Ihr kauft gemeinsam ein');
  const parts = together.locator('.together__part');
  expect(await parts.count()).toBeGreaterThanOrEqual(2);
  const headings = await page.locator('.shop-group__title').count();
  await expect(together.locator('.together__dept')).toHaveCount(headings);

  // A tap gives a department to the next person.
  const first = parts.first().locator('.together__dept').first();
  const name = (await first.textContent())!.trim();
  await afterPost(page, () => first.click());
  await expect(parts.nth(1).locator('.together__dept', { hasText: name })).toBeVisible();
  await expect(parts.first().locator('.together__dept', { hasText: name })).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  // Stop, end the trip and remove Kim, so other tests see the plain list and household.
  await afterPost(page, () => together.getByRole('button', { name: 'Beenden' }).click());
  await expect(page.getByRole('button', { name: 'Gemeinsam einkaufen' })).toBeVisible();
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
  await page.goto('/profile');
  await page.locator('#leute a.row', { hasText: 'Kim' }).click();
  await page.locator('form[action="/profile/delete"] button').click();
  await expect(page).toHaveURL(/\/profile\?deleted=1/);
});

// One trip, several markets (48b, docs/features/multi-market-trip.md): in the same file as the
// walking order, so the trip is never shared with another test at the same time.
test('Several markets: a second stop, a line moved there (also offline), "Jetzt hier" swaps the order', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'shared trip state, phone run only');
  const second = 'dm Beispielgasse';
  // The markets page draws a map: its tiles stay local.
  await page.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 204 }));

  // A second favourite market (one of the made-up nearby ones), removed again at the end.
  await page.goto('/shopping/markets');
  await afterPost(page, () => page.getByRole('button', { name: `${second} als Lieblingsmarkt markieren` }).click());

  await page.goto('/shopping');
  const own = `Mehrmarkt-Test ${Date.now()}`;
  await page.locator('#shop-add-name').fill(own);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  await pickMarket(page, `Hier einkaufen (${market})`);
  await pickMarket(page, `Auch hier (${second})`);

  // The trip card names the next stop; with nothing to buy there yet the list stays as it was.
  const stops = page.locator('.trip-stops');
  await expect(stops.locator('.trip-stop__name')).toHaveText(second);
  await expect(page.locator('.market-section')).toHaveCount(0);
  // The route (48d): one maps link through both stops, the current one first. Both markets'
  // hours are unknown here, so their order already fits and "Nach Öffnungszeiten ordnen" stays away.
  await expect(page.getByRole('link', { name: 'Weg über alle 2 Märkte in der Karten-App' }))
    .toHaveAttribute('href', 'https://maps.apple.com/directions?destination=47.384%2C8.54&waypoint=47.38%2C8.54');
  await expect(page.getByRole('button', { name: 'Nach Öffnungszeiten ordnen' })).toHaveCount(0);

  // "Wo kaufen?" in the item sheet moves the line to the second market's section.
  await openItem(page, own);
  const sheet = page.locator('#shop-move');
  await expect(sheet.getByRole('button', { name: 'Egal wo' })).toHaveAttribute('aria-pressed', 'true');
  await afterPost(page, () => sheet.getByRole('button', { name: second }).click());
  await expect(sheet).toBeHidden();
  // Now each market has its own section, the current one first.
  await expect(page.locator('.market-section__title').first()).toHaveText(market);
  const section = page.locator('.market-section', { has: page.locator('.market-section__title', { hasText: second }) });
  await expect(section.locator('.shop-item__name', { hasText: own })).toBeVisible();
  await expectNoHorizontalScroll(page);

  // Offline (48b2): moving the line back to "Egal wo" waits on the phone, the sheet shows the
  // new choice, and once online the move syncs and the list is one section again.
  await context.setOffline(true);
  await openItem(page, own);
  await expect(sheet.getByRole('button', { name: second })).toHaveAttribute('aria-pressed', 'true');
  await sheet.getByRole('button', { name: 'Egal wo' }).click();
  await expect(sheet).toBeHidden();
  await expect(page.locator('[data-shop-pending]')).toBeVisible();
  await openItem(page, own);
  await expect(sheet.getByRole('button', { name: 'Egal wo' })).toHaveAttribute('aria-pressed', 'true');
  await page.keyboard.press('Escape');
  await expect(sheet).toBeHidden();
  await context.setOffline(false);
  await expect(page.locator('[data-shop-pending]')).toBeHidden();
  await expect(page.locator('.market-section')).toHaveCount(0);
  await expect(page.locator('.shop-item__name', { hasText: own })).toBeVisible();
  await openItem(page, own);
  await afterPost(page, () => sheet.getByRole('button', { name: second }).click());
  await expect(section.locator('.shop-item__name', { hasText: own })).toBeVisible();

  // "Jetzt hier": the second market becomes the current one; the lines bought anywhere move on
  // with you, so everything is bought there and the list is one section again.
  await afterPost(page, () => stops.getByRole('button', { name: `Jetzt hier (${second})` }).click());
  await expect(page.locator('.trip-market .market__name').first()).toHaveText(second);
  await expect(stops.locator('.trip-stop__name')).toHaveText(market);
  await expect(page.locator('.market-section')).toHaveCount(0);
  await expect(page.locator('.shop-item__name', { hasText: own })).toBeVisible();

  // Clean up: end the trip stop by stop, tick the line off and remove the second favourite.
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
  await expect(stops).toBeHidden();
  await afterPost(page, () => page.locator('.shop-item', { hasText: own }).click());
  await page.goto('/shopping/markets');
  await afterPost(page, () => page.getByRole('button', { name: `${second} nicht mehr als Lieblingsmarkt` }).first().click());
});

// Shopping together in different markets (42c, docs/features/shopping-together.md): with open
// lines in two markets of the trip, the split hands out markets instead of departments.
// Clean-up runs in `finally`, so a retry starts from the same state as the first attempt.
test('Shopping together: split by market, give one away, stop', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared trip state, phone run only');
  const second = 'dm Beispielgasse';
  const person = 'Ilka';
  const here = `Zusammen-hier ${Date.now()}`;
  const there = `Zusammen-dort ${Date.now()}`;
  await page.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 204 }));

  try {
    // A second person and a second favourite market (both removed again at the end).
    await page.goto('/profile/person/new');
    await page.locator('#name').fill(person);
    await savePerson(page);
    await expect(page).toHaveURL(/\/profile\?saved=1/);
    await page.goto('/shopping/markets');
    await afterPost(page, () => page.getByRole('button', { name: `${second} als Lieblingsmarkt markieren` }).click());

    // One line for anywhere (joins the current market), one moved to the second market.
    await page.goto('/shopping');
    for (const name of [here, there]) {
      await page.locator('#shop-add-name').fill(name);
      await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
    }
    await pickMarket(page, `Hier einkaufen (${market})`);
    await pickMarket(page, `Auch hier (${second})`);
    await openItem(page, there);
    await afterPost(page, () => page.locator('#shop-move').getByRole('button', { name: second }).click());
    await expect(page.locator('.market-section')).toHaveCount(2);

    // A market each; start with exactly two people (the first and the new one): parallel
    // phone specs add people of their own, and with a third part the moved market would not
    // come back to the first person.
    await page.getByRole('button', { name: 'Gemeinsam einkaufen' }).click();
    const sheet = page.locator('#together-sheet');
    await expect(sheet).toBeVisible();
    for (const [i, chip] of (await sheet.locator('label.chip').all()).entries()) {
      const wanted = i === 0 || (await chip.innerText()).includes(person);
      if ((await chip.locator('input').isChecked()) !== wanted) await chip.click();
    }
    await afterPost(page, () => sheet.getByRole('button', { name: "Los geht's" }).click());

    // One market per person: chips are markets, each section says who goes there.
    const together = page.locator('.together');
    const parts = together.locator('.together__part');
    await expect(parts).toHaveCount(2);
    await expect(parts.first().locator('.together__dept')).toHaveText([market]);
    await expect(parts.nth(1).locator('.together__dept')).toHaveText([second]);
    await expect(together.locator('.hint')).toHaveText('Tippe auf einen Markt, um ihn der nächsten Person zu geben.');
    const owners = page.locator('.market-section__owner');
    await expect(owners).toHaveCount(2);
    await expect(owners.first()).not.toHaveText(await owners.nth(1).innerText());
    await expectNoHorizontalScroll(page);

    // A tap gives the second market to the next person (back to the first); its section follows.
    const firstOwner = await owners.first().innerText();
    await afterPost(page, () => parts.nth(1).getByRole('button', { name: `${second} an die nächste Person geben` }).click());
    await expect(parts.first().locator('.together__dept')).toHaveText([market, second]);
    await expect(owners.nth(1)).toHaveText(firstOwner);

    // "Jetzt hier" keeps a split by market.
    await afterPost(page, () => page.locator('.trip-stops').getByRole('button', { name: `Jetzt hier (${second})` }).click());
    await expect(together.locator('.together__status')).toHaveText('Ihr kauft gemeinsam ein');
  } finally {
    await cleanUpMarketSplit(page, second, person, [here, there]);
  }
});

/** Best effort: ends the split and the trip, ticks the test's lines, drops the favourite and the person. */
async function cleanUpMarketSplit(page: Page, second: string, person: string, lines: string[]): Promise<void> {
  const quick = { timeout: 3000 };
  const tap = async (target: Locator) => {
    if (await target.isVisible().catch(() => false)) await afterPost(page, () => target.click(quick)).catch(() => {});
  };
  await page.goto('/shopping');
  await tap(page.locator('.together').getByRole('button', { name: 'Beenden' }));
  for (let i = 0; i < 3; i++) await tap(page.getByRole('button', { name: 'Nicht mehr hier' }).first());
  for (const name of lines) await tap(page.locator('.shop-item', { hasText: name }).first());
  await page.goto('/shopping/markets');
  await tap(page.getByRole('button', { name: `${second} nicht mehr als Lieblingsmarkt` }).first());
  await page.goto('/profile');
  const row = page.locator('#leute a.row', { hasText: person });
  if (await row.first().isVisible().catch(() => false)) {
    await row.first().click();
    await page.locator('form[action="/profile/delete"] button').click();
    await expect(page).toHaveURL(/\/profile\?deleted=1/);
  }
}

// Suggested market per line (48c, docs/features/multi-market-trip.md): free-from items on a trip
// with a drugstore get that drugstore suggested, with its reason; "Übernehmen" moves one line and
// keeps the block open, "Alle übernehmen" moves the rest and the block goes away.
test('Suggested market: free-from items go to the drugstore on the round', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared trip state, phone run only');
  const second = 'dm Beispielgasse';
  await page.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 204 }));
  await page.goto('/shopping/markets');
  await afterPost(page, () => page.getByRole('button', { name: `${second} als Lieblingsmarkt markieren` }).click());

  await page.goto('/shopping');
  const stamp = Date.now();
  const lines = [`Laktosefreier Rahm ${stamp}`, `Glutenfreies Brot ${stamp}`, `Laktosefreie Butter ${stamp}`];
  for (const name of lines) {
    await page.locator('#shop-add-name').fill(name);
    await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  }
  await pickMarket(page, `Hier einkaufen (${market})`);
  await expect(page.locator('.shop-suggest')).toHaveCount(0); // one market: nothing to suggest
  await pickMarket(page, `Auch hier (${second})`);

  // Folded below the trip card; opened, each line names the market and why.
  const suggest = page.locator('.shop-suggest');
  await expect(suggest).not.toHaveAttribute('open', /.*/);
  await suggest.locator('summary').click();
  const row = (name: string) => suggest.locator('.shop-suggest__item', { hasText: name });
  await expect(row(lines[0]).locator('.shop-suggest__name')).toHaveText(`${lines[0]} bei ${second}`);
  await expect(row(lines[0]).locator('.shop-suggest__why')).toHaveText('Frei-von-Produkt, eine Drogerie liegt auf deiner Runde');
  await expectNoHorizontalScroll(page);

  // One take: the line moves, the block stays open with the others.
  const section = page.locator('.market-section', { has: page.locator('.market-section__title', { hasText: second }) });
  await afterPost(page, () => row(lines[0]).getByRole('button', { name: `Übernehmen (${lines[0]})` }).click());
  await expect(section.locator('.shop-item__name', { hasText: lines[0] })).toBeVisible();
  await expect(row(lines[0])).toHaveCount(0);
  await expect(suggest).toHaveAttribute('open', /.*/);
  await expect(row(lines[1])).toBeVisible();

  // "Alle übernehmen": both other lines move, nothing is left to suggest.
  await afterPost(page, () => suggest.getByRole('button', { name: 'Alle übernehmen' }).click());
  for (const name of lines) {
    await expect(section.locator('.shop-item__name', { hasText: name })).toBeVisible();
  }
  await expect(page.locator('.shop-suggest')).toHaveCount(0);

  // Clean up: end the trip, tick the lines off and remove the second favourite.
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
  for (const name of lines) {
    await afterPost(page, () => page.locator('.shop-item', { hasText: name }).click());
  }
  await page.goto('/shopping/markets');
  await afterPost(page, () => page.getByRole('button', { name: `${second} nicht mehr als Lieblingsmarkt` }).first().click());
});

// The aisle of an item at the trip's market (ADR 0079, docs/features/learned-walk.md): written
// down in the item sheet, shown again on reopening, and lines of one aisle stay together.
test('Aisle: written down in the item sheet, kept on reopening, lines of one aisle together', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared trip state, phone run only');
  const stamp = Date.now();
  const lines = [`Gang-A ${stamp}`, `Gang-B ${stamp}`, `Gang-C ${stamp}`];

  await page.goto('/shopping');
  for (const name of lines) {
    await page.locator('#shop-add-name').fill(name);
    await page.getByLabel('Abteilung', { exact: true }).selectOption('other');
    await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  }
  await pickMarket(page, `Hier einkaufen (${market})`);

  try {
    // The first and the last line are in the same aisle; the one between is not.
    const sheet = page.locator('#shop-move');
    const field = sheet.getByLabel(`Gang bei ${market}`);
    for (const name of [lines[0], lines[2]]) {
      await openItem(page, name);
      await expect(sheet).toBeVisible();
      await expect(field).toHaveValue('');
      await field.fill('7');
      await afterPost(page, () => sheet.getByRole('button', { name: 'Merken' }).click());
      await expect(sheet).toBeHidden();
    }

    // Reopened, the sheet shows the aisle written down; the other line has none.
    await openItem(page, lines[2]);
    await expect(field).toHaveValue('7');
    await expect(sheet.locator('input[name="key"][data-move-key]').first()).not.toHaveValue('');
    await page.keyboard.press('Escape');
    await openItem(page, lines[1]);
    await expect(field).toHaveValue('');
    await page.keyboard.press('Escape');
    await expectNoHorizontalScroll(page);

    // Both lines of aisle 7 follow each other in the list.
    const names = (await page.locator('.shop-item__name').allInnerTexts()).map(n => n.trim());
    const a = names.indexOf(lines[0]);
    const c = names.indexOf(lines[2]);
    expect(a).toBeGreaterThanOrEqual(0);
    expect(c).toBeGreaterThanOrEqual(0);
    expect(Math.abs(a - c)).toBe(1);
  } finally {
    // Clean up: tick the lines off and end the trip, so other tests see the plain list.
    for (const name of lines) {
      await afterPost(page, () => page.locator('.shop-item', { hasText: name }).first().click()).catch(() => {});
    }
    await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click()).catch(() => {});
  }
});

// The learnt walk (ADR 0079): a trip's ticks reach the server with how long ago each was made
// (seeded here through the sync the phone uses); the Laufweg sheet says what it learnt from and
// "Gelerntes vergessen" drops it.
test('Learnt walk: the sheet says it learnt from a trip, "Gelerntes vergessen" drops it', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared trip state, phone run only');
  const stamp = Date.now();
  const lines = [`Weg-A ${stamp}`, `Weg-B ${stamp}`, `Weg-C ${stamp}`];

  await page.goto('/shopping');
  for (const name of lines) {
    await page.locator('#shop-add-name').fill(name);
    await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  }
  await pickMarket(page, `Hier einkaufen (${market})`);
  const open = page.getByRole('button', { name: `Laufweg bei ${market} anpassen` });
  const sheet = page.locator('#walk-order');
  const learned = sheet.locator('.walk-order__learned');

  try {
    // One trip: three lines ticked off over four minutes, in the order C, A, B.
    const keys: string[] = [];
    for (const name of [lines[2], lines[0], lines[1]]) {
      const key = await page.getByLabel(`${name}: Abteilung und Produkt`).getAttribute('data-move-key');
      expect(key).toBeTruthy();
      keys.push(key!);
    }
    const status = await page.evaluate(async (keys: string[]) => {
      const body = new FormData();
      body.append('__RequestVerificationToken',
        document.querySelector<HTMLInputElement>('input[name="__RequestVerificationToken"]')?.value ?? '');
      keys.forEach(key => { body.append('key', key); body.append('done', 'true'); });
      keys.forEach((key, i) => { body.append('walkKey', key); body.append('walkAgo', String((4 - 2 * i) * 60_000)); });
      return (await fetch('/shopping/sync', { method: 'POST', body, credentials: 'same-origin' })).status;
    }, keys);
    expect(status).toBe(204);

    await page.reload();
    await open.click();
    await expect(sheet).toBeVisible();
    await expect(learned).toHaveText(/^Gelernt aus \d+ Eink(auf|äufen) hier\.$/);
    await expectNoHorizontalScroll(page);

    // Forgetting drops what the trips taught: no "learnt" line, no button, the default order.
    await afterPost(page, () => sheet.getByRole('button', { name: 'Gelerntes vergessen' }).click());
    await expect(sheet.getByRole('button', { name: 'Gelerntes vergessen' })).toHaveCount(0);
    await expect(learned).toHaveCount(0);
    await expect(sheet.locator('.walk-order__row').first()).toHaveAttribute('data-department', 'produce');
  } finally {
    // Clean up: close the sheet, tick off what is left and end the trip.
    await page.goto('/shopping');
    for (const name of lines) {
      const row = page.locator('.shop-item:not(.shop-item--done)', { hasText: name });
      if (await row.count()) await afterPost(page, () => row.first().click()).catch(() => {});
    }
    await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click()).catch(() => {});
  }
});
