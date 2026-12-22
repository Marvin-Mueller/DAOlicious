import { test, expect } from './fixtures';
import { test as plain, type BrowserContext, type Page } from '@playwright/test';
import { ownPerson } from './diary-person';

// The outbox for taps without a connection (docs/plans/instant.md 53c): a heart and a diary mark
// made offline show at once, survive a reload of the stored page and are sent exactly once when
// the connection is back. Phone run only; a recipe and a person of its own.
const recipe = 'yellow-kartoffelgratin';
const waiting = (page: Page) => page.evaluate(() => (JSON.parse(localStorage.getItem('dao-outbox') ?? '[]') as { path: string }[]).map(e => e.path));
const underServiceWorker = async (page: Page) => {
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
};
type Outbox = { add: (entry: object) => boolean };
const keep = (page: Page, entry: object) => page.evaluate(e => (window as unknown as { dao: { outbox: Outbox } }).dao.outbox.add(e), entry);
const favorite = (id: string) => ({ path: '/recipes/favorite', fields: [['recipeId', id], ['favorite', 'true']] });
const addLine = async (page: Page, name: string) => {
  await page.locator('#shop-add-name').fill(name);
  await page.locator('form[action="/shopping/own"] button[type=submit]').tap();
  const line = page.locator('form[action="/shopping/tick"] button', { hasText: name });
  await expect(line).toBeVisible();
  return line;
};
// Lets the first post of the shopping sync through once goOn is called; later ones fail. The route
// says when it is on its way: page.waitForRequest hears of it late under the service worker.
const storeOnlyTheFirstSync = async (context: BrowserContext) => {
  const sending = Promise.withResolvers<void>();
  const tapped = Promise.withResolvers<void>();
  let posts = 0;
  await context.route('**/shopping/sync', async route => {
    if (posts++ > 0) { await route.fulfill({ status: 500 }); return; }
    sending.resolve();
    await tapped.promise;
    await route.continue();
  });
  return { sending: sending.promise, goOn: () => tapped.resolve(), posts: () => posts };
};
const countPosts = (context: BrowserContext, path: string) => {
  const ids: string[] = [];
  // The page's own posts: the service worker passes each one on as a request of its own.
  context.on('request', r => { if (!r.serviceWorker() && r.method() === 'POST' && r.url().endsWith(path)) ids.push(r.headers()['x-dao-action-id'] ?? ''); });
  return ids;
};

test('Outbox: a heart tapped offline survives a reload and is sent once', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  const heart = page.locator('form[action="/recipes/favorite"] button');
  await page.goto(`/recipe/${recipe}`);
  await underServiceWorker(page);
  await page.reload({ waitUntil: 'load' }); // stored by the service worker from now on
  await expect(heart).toHaveAttribute('aria-pressed', 'false');
  await page.waitForTimeout(500);
  const posts = countPosts(context, '/recipes/favorite');

  await context.setOffline(true);
  await heart.tap();
  await expect(heart).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByRole('alert')).toHaveCount(0);
  expect(await waiting(page)).toEqual(['/recipes/favorite']);

  // The stored page is from before the tap: it shows the waiting tap all the same.
  await page.reload();
  await expect(page.locator('[data-offline-bar]')).toBeVisible();
  await expect(heart).toHaveAttribute('aria-pressed', 'true');

  await context.setOffline(false);
  await expect.poll(() => waiting(page)).toEqual([]);
  await page.reload();
  await expect(heart).toHaveAttribute('aria-pressed', 'true');
  expect(posts).toHaveLength(1);
  expect(posts[0]).not.toBe('');

  // Two taps offline arrive in their order: the last one wins. Back to how it was.
  await context.setOffline(true);
  await heart.tap();
  await heart.tap();
  await heart.tap();
  await expect(heart).toHaveAttribute('aria-pressed', 'false');
  await context.setOffline(false);
  await expect.poll(() => waiting(page)).toEqual([]);
  expect(posts).toHaveLength(4);
  await page.reload();
  await expect(heart).toHaveAttribute('aria-pressed', 'false');
});

test('Outbox: "Ohne Beschwerden" marked offline is in the diary once back online', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  const { personId, post } = await ownPerson(page, 'Offline gut');
  try {
    const day = new Date(Date.now() - 86_400_000).toISOString().slice(0, 10);
    await post('/diary/meal', { personId, what: 'Reis', at: `${day}T12:00` });
    await page.goto(`/diary?person=${personId}`);
    const form = page.locator('form[action="/diary/no-symptoms"]');

    await context.setOffline(true);
    await form.getByRole('button').tap();
    await expect(form.locator('[data-instant-done]')).toBeVisible();
    expect(await waiting(page)).toEqual(['/diary/no-symptoms']);

    await context.setOffline(false);
    await expect(page.locator('.diary-item', { hasText: 'Ohne Beschwerden' })).toHaveCount(1);
    await expect(form).toHaveCount(0);
    expect(await waiting(page)).toEqual([]);
  } finally {
    await context.setOffline(false);
    await post('/profile/delete', { id: personId });
  }
});

test('Outbox: the people count needs a connection, its amounts come from the server', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  await page.goto(`/recipe/${recipe}`);
  const count = page.locator('.portions__count');
  const before = await count.innerText();

  await context.setOffline(true);
  await page.locator('form[action="/for/guests"]').getByRole('button', { name: 'Ein Gast mehr' }).tap();
  await expect(page.getByRole('alert')).toBeVisible();
  await expect(count).toHaveText(before);
  expect(await waiting(page)).toEqual([]);
});

test('Outbox: ticks a phone kept before the update move along and are sent', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  const item = `Umzug-Reis ${Date.now()}`;
  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(item);
  await page.locator('form[action="/shopping/own"] button[type=submit]').tap();
  const tick = page.locator('form[action="/shopping/tick"]', { hasText: item });
  await expect(tick).toBeVisible();
  const key = await tick.locator('input[name="key"]').inputValue();

  await page.evaluate(k => localStorage.setItem('dao-shop-pending', JSON.stringify({ [k]: true })), key);
  // The answer counts, not the list afterwards: other specs clear ticked lines of the shared list.
  const synced = page.waitForResponse(r => r.url().endsWith('/shopping/sync'));
  await page.reload();
  const answer = await synced;
  expect(answer.status()).toBe(204);
  expect(new URLSearchParams(answer.request().postData() ?? '').getAll('key')).toContain(key);
  await expect.poll(() => waiting(page)).toEqual([]);
  expect(await page.evaluate(() => localStorage.getItem('dao-shop-pending'))).toBeNull();
});

// Plain tests: the browser logs the made-up 500 as a console error, which is the point here.
plain('Outbox: a tap the server cannot store does not hold back the shopping list', async ({ page, context }, info) => {
  plain.skip(info.project.name !== 'handy', 'phone run only');
  await context.route('**/recipes/favorite', route => route.fulfill({ status: 500 }));
  await page.goto('/shopping');
  const line = await addLine(page, `Stau-Reis ${Date.now()}`);
  await keep(page, favorite('no-such-recipe'));
  await expect.poll(() => waiting(page)).toEqual(['/recipes/favorite']);

  const synced = page.waitForResponse(r => r.url().endsWith('/shopping/sync'));
  await line.tap();
  expect((await synced).status()).toBe(204);
  await expect.poll(() => waiting(page)).toEqual(['/recipes/favorite']);
});

plain('Outbox: a stored tick stays ticked while a later one has to wait', async ({ page, context }, info) => {
  plain.skip(info.project.name !== 'handy', 'phone run only');
  await page.goto('/shopping');
  const first = await addLine(page, `Erst-Reis ${Date.now()}`);
  const second = await addLine(page, `Dann-Reis ${Date.now()}`);
  const { sending, goOn, posts } = await storeOnlyTheFirstSync(context);

  const stored = page.waitForResponse(r => r.url().endsWith('/shopping/sync') && r.status() === 204);
  await first.tap();
  await sending;
  await second.tap();
  goOn();
  await stored;
  await expect(page.locator('[data-shop-pending]')).toBeVisible();
  expect(await waiting(page)).toEqual(['/shopping/sync']);
  await expect(first).toHaveAttribute('aria-pressed', 'true');
  await expect(second).toHaveAttribute('aria-pressed', 'true');
});

test('Outbox: another open tab hears that everything is through', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  const other = await context.newPage();
  await other.goto('/help');
  await other.evaluate(() => {
    const w = window as unknown as { heard: string[] };
    w.heard = [];
    window.addEventListener('dao:synced', e => w.heard.push(...(e as CustomEvent<{ paths: string[] }>).detail.paths));
  });
  await page.goto('/shopping');
  const line = await addLine(page, `Tab-Reis ${Date.now()}`);
  await line.tap();
  await expect.poll(() => other.evaluate(() => (window as unknown as { heard: string[] }).heard)).toEqual(['/shopping/sync']);
  await other.close();
});

plain('Outbox: an own line that is stored stays in sight while a later change has to wait', async ({ page, context }, info) => {
  plain.skip(info.project.name !== 'handy', 'phone run only');
  // No live refresh: it would bring the stored line from the server and hide what is tested here.
  await context.addInitScript(() => { Reflect.deleteProperty(window, 'EventSource'); });
  await page.goto('/shopping');
  const line = await addLine(page, `Rest-Reis ${Date.now()}`);
  const own = `Milch ${Date.now()}`;
  const { sending, goOn, posts } = await storeOnlyTheFirstSync(context);

  await context.setOffline(true);
  await page.locator('#shop-add-name').fill(own);
  await page.locator('form[action="/shopping/own"] button[type=submit]').tap();
  const queued = page.locator('[data-shop-queued]', { hasText: own });
  await expect(queued).toBeVisible();

  const stored = page.waitForResponse(r => r.url().endsWith('/shopping/sync') && r.status() === 204);
  await context.setOffline(false);
  await sending;
  await line.tap();
  goOn();
  await stored;
  await expect.poll(posts).toBeGreaterThan(1);
  await expect(page.locator('[data-shop-pending]')).toBeVisible();
  await line.tap(); // draws the waiting changes again
  await expect(queued).toBeVisible();
});

plain('Outbox: a refused tap is reported although another of its path waits, in the tab in view', async ({ page, context }, info) => {
  plain.skip(info.project.name !== 'handy', 'phone run only');
  await context.route('**/recipes/favorite', route =>
    route.fulfill({ status: (route.request().postData() ?? '').includes('refused') ? 422 : 500 }));
  await context.route('**/recipes/stars', route => route.fulfill({ status: 422 }));
  await page.goto('/help');
  const other = await context.newPage();
  await other.goto('/help');
  const inView = (tab: Page, state: string) => tab.evaluate(value => {
    Object.defineProperty(document, 'visibilityState', { value, configurable: true });
    document.dispatchEvent(new Event('visibilitychange'));
  }, state);

  await inView(page, 'hidden');
  await keep(page, favorite('refused'));
  await keep(page, favorite('waits'));
  await expect(other.getByRole('alert')).toContainText('Nicht gespeichert');
  await expect.poll(() => waiting(page)).toEqual(['/recipes/favorite']);
  await inView(page, 'visible');
  await expect(page.getByRole('alert')).toHaveCount(0); // said once is enough

  await inView(page, 'hidden');
  await inView(other, 'hidden');
  await keep(page, { path: '/recipes/stars', fields: [['recipeId', 'refused']] });
  await expect.poll(() => waiting(page)).toEqual(['/recipes/favorite']);
  await inView(page, 'visible');
  await expect(page.getByRole('alert')).toContainText('Nicht gespeichert');
  await other.close();
});
