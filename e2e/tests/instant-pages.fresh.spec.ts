import { test as base, expect, type Browser, type Page } from '@playwright/test';
import { afterInstant } from './fixtures';

// Stored pages open at once (ADR 0089 point 5, docs/plans/instant.md 53e): a page the device
// holds and that is still current does not wait for the network; one that turns out older
// refreshes itself in place; after an own change the old copy never comes back.
// Plain Playwright, not the fixtures: delaying every request makes the browser skip its view
// transitions, which it logs as an error.
const delayMs = 800;
const recipe = '/recipe/yellow-kartoffelgratin';
const heart = 'form[action="/recipes/favorite"] button';

const test = base.extend({
  // A live stream that never says anything: what refreshes a page here is the fetch behind it.
  context: async ({ context }, use) => {
    await context.addInitScript(() => {
      class Silent extends EventTarget { readyState = 1; url = location.origin + '/live'; close() { this.readyState = 2; } }
      Object.assign(Silent, { CONNECTING: 0, OPEN: 1, CLOSED: 2 });
      Object.assign(window, { EventSource: Silent });
      // No page is loaded ahead: these tests are about pages seen before.
      Object.defineProperty(navigator, 'connection', { configurable: true, value: { saveData: true } });
    });
    await use(context);
  },
});
test.describe.configure({ mode: 'serial' });

/** Opens the page under the service worker, so that it is stored and reported. */
async function start(page: Page, path: string): Promise<void> {
  await page.goto(path);
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  await page.reload();
  await page.waitForTimeout(300);
}

/** What the service worker asks the server for waits; its own answers to the page do not. */
const slowNetwork = (page: Page) => page.context().route('**/*', async route => {
  if (route.request().serviceWorker()) await new Promise(done => setTimeout(done, delayMs));
  await route.continue().catch(() => { /* the test is over */ });
});

/** Goes to a page like a tap on a link does; the milliseconds until it is on screen. */
const open = async (page: Page, path: string) => {
  // After a full load the page can be up before its scripts are.
  await page.waitForFunction(() => 'Blazor' in window);
  return page.evaluate(to => new Promise<number>(done => {
    const { Blazor } = window as unknown as { Blazor: {
      navigateTo: (p: string) => void; addEventListener: (e: string, f: () => void) => void; removeEventListener: (e: string, f: () => void) => void } };
    const from = performance.now();
    const shown = () => { Blazor.removeEventListener('enhancedload', shown); done(performance.now() - from); };
    Blazor.addEventListener('enhancedload', shown);
    Blazor.navigateTo(to);
  }), path);
};

const stamp = (page: Page) => page.locator('[data-live]').getAttribute('data-live-version');

async function heartElsewhere(browser: Browser, use: object): Promise<void> {
  const context = await browser.newContext(use);
  const other = await context.newPage();
  await other.goto(recipe);
  await afterInstant(other, () => other.locator(heart).click());
  await context.close();
}

test('Stored pages: a tab seen before opens at once on a slow network, a new one waits', async ({ page }) => {
  await start(page, '/week');
  await open(page, '/diary');
  await slowNetwork(page);

  expect(await open(page, '/week')).toBeLessThan(400);
  await expect(page.locator('h1')).toBeVisible();
  expect(await open(page, '/diary')).toBeLessThan(400);
  expect(await open(page, '/shopping')).toBeGreaterThan(delayMs - 50);
});

test('Stored pages: an older copy shows first, then refreshes itself in place', async ({ page, browser }, info) => {
  await start(page, recipe);
  await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'false');
  await open(page, '/week');
  await heartElsewhere(browser, info.project.use);
  await page.waitForTimeout(3000); // a copy younger than this is not fetched again
  await slowNetwork(page);

  expect(await open(page, recipe)).toBeLessThan(400);
  await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'true', { timeout: 10_000 });

  // What the refresh brought is now the stored copy, for a full load as well.
  await page.goto(recipe);
  await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'true');
  await heartElsewhere(browser, info.project.use);
});

test('Stored pages: after an own change the old copy does not come back', async ({ page }) => {
  await start(page, recipe);
  await open(page, '/week');
  await open(page, recipe);
  const pressed = page.locator(heart);
  const before = await pressed.getAttribute('aria-pressed');
  const after = before === 'true' ? 'false' : 'true';

  // A post without script: the browser follows the redirect itself.
  await page.evaluate(sel => { (document.querySelector(sel) as HTMLButtonElement).form!.submit(); }, heart);
  await expect(pressed).toHaveAttribute('aria-pressed', after);
  await open(page, '/week');
  await open(page, recipe);
  expect(await pressed.getAttribute('aria-pressed')).toBe(after);

  await afterInstant(page, () => pressed.click());
  await open(page, '/week');
  await open(page, recipe);
  expect(await pressed.getAttribute('aria-pressed')).toBe(before);
});

test('Stored pages: other people or another look never show the page made for the old ones', async ({ page }) => {
  await start(page, '/');
  const old = await stamp(page);
  await open(page, '/week');
  await open(page, '/for/choose?guests=plus&returnUrl=/week');
  await open(page, '/');
  expect(await stamp(page)).not.toBe(old);

  await open(page, '/profile/language');
  await open(page, '/language?code=en&returnUrl=/profile/language');
  await open(page, '/');
  expect(await page.locator('#dao-texts').getAttribute('data-lang')).toBe('en');
});

test('Stored pages: a tab change patches the page, also from a copy of a full load', async ({ page }) => {
  await start(page, '/week');
  await page.goto('/shopping');
  await page.evaluate(() => { (window as unknown as { kept: boolean }).kept = true; });

  await open(page, '/week');
  expect(await page.evaluate(() => (window as unknown as { kept?: boolean }).kept)).toBe(true);
});
