import { test, expect } from './fixtures';
import type { BrowserContext, Page } from '@playwright/test';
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
const countPosts = (context: BrowserContext, path: string) => {
  const ids: string[] = [];
  context.on('request', r => { if (r.method() === 'POST' && r.url().endsWith(path)) ids.push(r.headers()['x-dao-action-id'] ?? ''); });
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
  expect(answer.request().postData() ?? '').toContain(key);
  await expect.poll(() => waiting(page)).toEqual([]);
  expect(await page.evaluate(() => localStorage.getItem('dao-shop-pending'))).toBeNull();
});
