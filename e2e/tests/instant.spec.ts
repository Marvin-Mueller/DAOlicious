import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { test as plain, type Page } from '@playwright/test';

// Instant actions (ADR 0089, docs/plans/instant.md 53b): the heart shows its new state at the
// tap although every post is held back for 800 ms, the stored state after a reload equals the
// shown one, a failing server brings the old state back with "Nicht gespeichert", and without
// script the plain form post still works. Phone run only; its own recipe, so the favourite
// specs of the other projects are not disturbed.
const recipe = 'yellow-kartoffelstock';
test.describe.configure({ mode: 'serial' }); // one recipe, one heart
const slowPosts = (page: Page, status = 0) => page.context().route('**/recipes/favorite', async route => {
  await new Promise(resolve => setTimeout(resolve, 800));
  if (status) await route.fulfill({ status });
  else await route.continue();
});
const saved = (page: Page) => page.waitForResponse(r => r.url().endsWith('/recipes/favorite') && r.request().method() === 'POST');

test('Instant: the heart answers at the tap and saves in the background', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  const heart = page.locator('form[action="/recipes/favorite"] button');
  await page.goto(`/recipe/${recipe}`);
  await expect(heart).toHaveAttribute('aria-pressed', 'false');
  await slowPosts(page);

  const answer = saved(page);
  const tapped = Date.now();
  await heart.click();
  await expect(heart).toHaveAttribute('aria-pressed', 'true', { timeout: 100 + 400 }); // click itself takes a moment in CI
  expect(Date.now() - tapped).toBeLessThan(700); // well before the held-back post comes back
  await expect(heart).not.toHaveAttribute('aria-busy', 'true');
  expect((await answer).status()).toBe(204);

  await page.reload();
  await expect(heart).toHaveAttribute('aria-pressed', 'true');

  // Two quick taps: the last one wins, also on the server.
  let answers = 0;
  page.on('response', r => { if (r.url().endsWith('/recipes/favorite') && r.request().method() === 'POST') answers++; });
  await heart.click();
  await heart.click();
  await expect(heart).toHaveAttribute('aria-pressed', 'true');
  await expect.poll(() => answers).toBe(2);
  await page.reload();
  await expect(heart).toHaveAttribute('aria-pressed', 'true');
  await expectNoHorizontalScroll(page);

  // Back to how it was.
  const back = saved(page);
  await heart.click();
  await back;
  await page.reload();
  await expect(heart).toHaveAttribute('aria-pressed', 'false');
});

// Plain test: the browser logs the held-back 500 as a console error, which is the point here.
plain('Instant: a failed save brings the old state back and says so', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  const heart = page.locator('form[action="/recipes/favorite"] button');
  await page.goto(`/recipe/${recipe}`);
  await expect(heart).toHaveAttribute('aria-pressed', 'false');
  await slowPosts(page, 500);

  await heart.click();
  await expect(heart).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByRole('alert')).toContainText('Nicht gespeichert');
  await expect(heart).toHaveAttribute('aria-pressed', 'false');

  // Two quick taps that both fail: back to the state before the first one, not to the
  // first tap's optimistic state.
  let failed = 0;
  page.on('requestfinished', r => { if (r.url().endsWith('/recipes/favorite')) failed++; });
  page.on('requestfailed', r => { if (r.url().endsWith('/recipes/favorite')) failed++; });
  await heart.click();
  await heart.click();
  await expect.poll(() => failed).toBe(2);
  await page.waitForTimeout(300); // the page handles the second failure right after it lands
  await expect(heart).toHaveAttribute('aria-pressed', 'false');

  await page.context().unroute('**/recipes/favorite');
  await page.reload();
  await expect(heart).toHaveAttribute('aria-pressed', 'false');
});

test('Instant: without script the heart is a plain form post', async ({ browser }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  const context = await browser.newContext({ ...info.project.use, javaScriptEnabled: false });
  const page = await context.newPage();
  try {
    const heart = page.locator('form[action="/recipes/favorite"] button');
    await page.goto(`/recipe/${recipe}`);
    await expect(heart).toHaveAttribute('aria-pressed', 'false');
    await heart.click();
    await expect(heart).toHaveAttribute('aria-pressed', 'true');
    await heart.click();
    await expect(heart).toHaveAttribute('aria-pressed', 'false');
  } finally {
    await context.close();
  }
});
