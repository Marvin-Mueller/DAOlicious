import { test, expect, afterInstant, notSaved } from './fixtures';
import { test as plain, type Browser, type Page } from '@playwright/test';
import { deletePerson, formPost, ownPerson } from './diary-person';

// Live pages (ADR 0089, docs/plans/instant.md 53d): what another device changes appears on any
// open page without a tap; a page never refreshes because of its own instant action, and never
// while the person is in the middle of something. On the fresh household, one after the other,
// because every change there refreshes these pages.
test.use({ live: true });
test.describe.configure({ mode: 'serial' });

const recipe = 'yellow-kartoffelgratin';

/** Counts the refreshes of the page from now on. */
const countRefreshes = (page: Page) => page.evaluate(() => {
  const w = window as unknown as { refreshes: number; Blazor: { addEventListener: (e: string, f: () => void) => void } };
  w.refreshes = 0;
  w.Blazor.addEventListener('enhancedload', () => { w.refreshes++; });
});
const refreshes = (page: Page) => page.evaluate(() => (window as unknown as { refreshes: number }).refreshes);
const stamp = (page: Page) => page.locator('[data-live]').getAttribute('data-live-version');

/** Another person's phone: flips the heart of a recipe there. */
async function heartElsewhere(browser: Browser, use: object): Promise<void> {
  const context = await browser.newContext(use);
  const other = await context.newPage();
  await other.goto(`/recipe/${recipe}`);
  await afterInstant(other, () => other.locator('form[action="/recipes/favorite"] button').click());
  await context.close();
}

test('Live: the open recipe shows the heart another phone sets, and keeps its place', async ({ page, browser }, info) => {
  await page.goto(`/recipe/${recipe}`);
  const heart = page.locator('form[action="/recipes/favorite"] button');
  await expect(heart).toHaveAttribute('aria-pressed', 'false');
  await page.evaluate(() => window.scrollTo(0, 300));

  await heartElsewhere(browser, info.project.use);

  await expect(heart).toHaveAttribute('aria-pressed', 'true');
  expect(await page.evaluate(() => window.scrollY)).toBeGreaterThan(200);

  await heartElsewhere(browser, info.project.use);
  await expect(heart).toHaveAttribute('aria-pressed', 'false');
});

test('Live: the open week follows a change made on another phone', async ({ page, browser }, info) => {
  await page.goto('/week');
  const before = await stamp(page);
  await countRefreshes(page);

  await heartElsewhere(browser, info.project.use);

  await expect.poll(() => stamp(page)).not.toBe(before);
  expect(await refreshes(page)).toBe(1);
  await heartElsewhere(browser, info.project.use);
});

test('Live: an own instant action takes over the new stamp without a refresh', async ({ page }) => {
  await page.goto(`/recipe/${recipe}`);
  const heart = page.locator('form[action="/recipes/favorite"] button');
  const before = await stamp(page);
  await countRefreshes(page);

  await afterInstant(page, () => heart.click());
  await expect.poll(() => stamp(page)).not.toBe(before);
  await afterInstant(page, () => heart.click());
  await page.waitForTimeout(1500); // the stream's check would come after 400 ms

  expect(await refreshes(page)).toBe(0);
  await expect(heart).toHaveAttribute('aria-pressed', 'false');
});

test('Live: the diary keeps following after a chip tap', async ({ page, browser }, info) => {
  const { personId } = await ownPerson(page, `Live ${info.project.name}`);
  const context = await browser.newContext(info.project.use);
  const other = await context.newPage();
  try {
    await page.goto(`/diary?person=${personId}`);
    await page.locator('.diary__else summary').click();
    await afterInstant(page, () => page.locator('.diary__else button.chip', { hasText: 'Stress' }).click());
    await formPost(other)('/diary/meal', { personId, what: 'Apfelmus' });
    await expect(page.getByText('Apfelmus').first()).toBeVisible();
  } finally {
    await deletePerson(other, personId);
    await context.close();
  }
});

test('Live: a page waits while text is typed, then catches up', async ({ page, browser }, info) => {
  await page.goto('/shopping');
  const before = await stamp(page);
  await page.locator('#shop-add-name').fill('Kerz');

  await heartElsewhere(browser, info.project.use);
  await page.waitForTimeout(1500);
  expect(await stamp(page)).toBe(before);
  await expect(page.locator('#shop-add-name')).toHaveValue('Kerz');

  await page.locator('#shop-add-name').fill('');
  await expect.poll(() => stamp(page)).not.toBe(before);
  await heartElsewhere(browser, info.project.use);
});

test('Live: choosing who is cooked for settles, although the stream knew the old party', async ({ page }) => {
  await page.goto('/recipes');
  await page.waitForTimeout(1000); // the stream has sent its first stamp
  await countRefreshes(page);

  // The cookie stays in this test's own browser context, other pages keep their party.
  await page.evaluate(() => (window as unknown as { Blazor: { navigateTo: (path: string) => void } })
    .Blazor.navigateTo('/for/choose?guests=plus&returnUrl=/'));
  await page.waitForTimeout(3000);

  // The page itself, and at most one refresh; it used to refresh about twice a second.
  expect(await refreshes(page)).toBeGreaterThan(0);
  expect(await refreshes(page)).toBeLessThanOrEqual(2);
});

test('Live: the full-screen kitchen card stays open and catches up after closing', async ({ page, browser }, info) => {
  await page.goto('/eating-out');
  await page.locator('[data-card-full]').first().click();
  const card = page.locator('#kitchen-card');
  await expect(card).toHaveClass(/allergy-card--full/);
  const before = await stamp(page);

  await heartElsewhere(browser, info.project.use);
  await page.waitForTimeout(1500);
  await expect(card).toHaveClass(/allergy-card--full/);
  expect(await stamp(page)).toBe(before);

  await page.locator('[data-card-close]').click();
  await expect.poll(() => stamp(page)).not.toBe(before);
  await heartElsewhere(browser, info.project.use);
});

test('Live: a choice holds the page only until it is undone', async ({ page, browser }, info) => {
  await page.goto('/shopping');
  const before = await stamp(page);
  // Stands for any select in a form of the page that is not sent yet.
  await page.evaluate(() => {
    const form = Object.assign(document.createElement('form'), { method: 'post', id: 'unsent' });
    form.innerHTML = '<select><option>a</option><option>b</option></select>';
    document.querySelector('main')!.append(form);
  });
  await page.locator('#unsent select').selectOption('b');
  await heartElsewhere(browser, info.project.use);
  await page.waitForTimeout(1500);
  expect(await stamp(page)).toBe(before);

  await page.locator('#unsent select').selectOption('a');
  await expect.poll(() => stamp(page)).not.toBe(before);
  await heartElsewhere(browser, info.project.use);
});

// It hears of changes, because the cooking may move to another device, but keeps the step in place.
test('Live: the cooking mode never follows', async ({ page, browser }, info) => {
  await page.goto(`/recipe/${recipe}/cook`);
  await page.getByRole('link', { name: 'Weiter' }).first().click();
  const step = page.locator('[data-step]:visible');
  const before = await step.innerText();
  await countRefreshes(page);
  const heard = page.waitForResponse(r => r.url().endsWith('/cook-now') && r.request().method() === 'GET');
  await heartElsewhere(browser, info.project.use);
  await heard;
  await page.waitForTimeout(1500);
  expect(await refreshes(page)).toBe(0);
  expect(await step.innerText()).toBe(before);
  await heartElsewhere(browser, info.project.use);
});

for (const path of ['/', '/recipes', '/week', '/shopping', '/shopping/pantry', '/diary', '/profile', '/eating-out', '/help', '/news', `/recipe/${recipe}`]) {
  test(`Live: ${path} does not refresh by itself`, async ({ page }) => {
    await page.goto(path);
    await countRefreshes(page);
    await page.waitForTimeout(1500);
    expect(await refreshes(page)).toBe(0);
  });
}

/** Puts a heart into the outbox (js/outbox.js) that the server refuses. */
const refusedTap = (page: Page) => page.evaluate(() =>
  (window as unknown as { dao: { outbox: { add: (entry: object) => boolean } } }).dao.outbox
    .add({ path: '/recipes/stars', fields: [['recipeId', 'refused']] }));

// Without the fixture's console check: a refused post and a lost connection are logged as errors.
plain('Live: "not saved" outlives the refresh after a reconnect, not the next page', async ({ page, context, browser }, info) => {
  await context.route('**/recipes/stars', route => route.fulfill({ status: 422 }));
  await page.goto('/week');
  const before = await stamp(page);

  await context.setOffline(true);
  await refusedTap(page);
  await heartElsewhere(browser, info.project.use);
  await context.setOffline(false);

  await expect.poll(() => stamp(page)).not.toBe(before);
  await expect(notSaved(page)).toBeVisible();

  await page.locator('.tabbar a[href="/shopping"]').tap();
  await expect(page).toHaveURL(/\/shopping/);
  await expect(notSaved(page)).toHaveCount(0);
  await heartElsewhere(browser, info.project.use);
});

plain('Live: "not saved" said while a refresh is on its way stays', async ({ page, context, browser }, info) => {
  await context.route('**/recipes/stars', route => route.fulfill({ status: 422 }));
  await page.goto('/week');
  const before = await stamp(page);
  const refreshing = Promise.withResolvers<void>();
  const said = Promise.withResolvers<void>();
  await context.route('**/week', async route => {
    refreshing.resolve();
    await said.promise;
    await route.continue();
  });

  await heartElsewhere(browser, info.project.use);
  await refreshing.promise;
  await refusedTap(page);
  await expect(notSaved(page)).toBeVisible();
  said.resolve();

  await expect.poll(() => stamp(page)).not.toBe(before);
  await expect(notSaved(page)).toBeVisible();
  await heartElsewhere(browser, info.project.use);
});

plain('Live: later changes elsewhere do not play "not saved" again', async ({ page, context, browser }, info) => {
  await context.route('**/recipes/stars', route => route.fulfill({ status: 422 }));
  await page.goto('/week');
  await refusedTap(page);
  await expect(notSaved(page)).toBeVisible();
  const shown = Date.now();
  // Its place in its animation. It moves on frame by frame, so on a busy machine it lags a little
  // behind the clock; played again, it would be near its start.
  const played = () => notSaved(page).evaluate(el => Math.min(...el.getAnimations().map(a => Number(a.currentTime))));

  const before = await stamp(page);
  await heartElsewhere(browser, info.project.use);
  await expect.poll(() => stamp(page)).not.toBe(before);
  const since = Date.now() - shown;
  expect(await played()).toBeGreaterThan(since / 2);
  await expect(page.getByRole('alert')).toHaveCount(0); // a screen reader says it once
  await expect(notSaved(page)).toBeHidden({ timeout: 10_000 });

  // Gone for good, also when the page refreshes once more.
  const later = await stamp(page);
  await heartElsewhere(browser, info.project.use);
  await expect.poll(() => stamp(page)).not.toBe(later);
  await expect(notSaved(page)).toBeHidden();
});
