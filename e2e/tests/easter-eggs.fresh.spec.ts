import { test, expect, afterPost } from './fixtures';
import type { Page } from '@playwright/test';

// The easter eggs (js/eggs.js, js/pull-refresh.js, js/pages/dao-enzyme.js). On the fresh
// household, because the basket needs a shopping list only this spec writes to.

const shake = (page: Page) => page.evaluate(async () => {
  for (let i = 0; i < 3; i++) {
    window.dispatchEvent(new DeviceMotionEvent('devicemotion', { accelerationIncludingGravity: { x: 30, y: 20, z: 5 } }));
    await new Promise(resolve => { setTimeout(resolve, 120); });
  }
});

async function pull(page: Page, by: number, midway?: () => Promise<void>): Promise<void> {
  const cdp = await page.context().newCDPSession(page);
  const x = 200;
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x, y: 120 }] });
  for (let dy = 20; dy <= by; dy += 20) {
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x, y: 120 + dy }] });
  }
  await midway?.();
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
}

const installed = (page: Page) =>
  page.addInitScript(() => Object.defineProperty(navigator, 'standalone', { get: () => true }));

test('The basket rolls through once the last line is ticked, not before', async ({ page }) => {
  const names = [`Korbtest A ${Date.now()}`, `Korbtest B ${Date.now()}`];
  await page.goto('/shopping');
  for (const name of names) {
    await page.locator('#shop-add-name').fill(name);
    await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  }
  const open = page.locator('form[action="/shopping/tick"] button[type=submit]:not([aria-pressed="true"])');
  await page.evaluate(() => {
    const w = window as unknown as { __baskets: number };
    w.__baskets = 0;
    new MutationObserver(records => records.forEach(r => r.addedNodes.forEach(n => {
      if ((n as Element).className === 'egg-basket') w.__baskets++;
    }))).observe(document.getElementById('egg-stage')!, { childList: true });
  });
  const baskets = () => page.evaluate(() => (window as unknown as { __baskets: number }).__baskets);

  await expect(async () => {
    const left = await open.count();
    if (left > 1) {
      await open.first().click({ timeout: 2_000 });
      expect(await baskets()).toBe(0);
    }
    expect(await open.count()).toBe(1);
  }).toPass({ timeout: 20_000 });
  expect(await baskets()).toBe(0);

  await open.first().click();
  await expect.poll(baskets).toBe(1);
  await expect(page.locator('.egg-basket')).toHaveCount(0, { timeout: 6_000 });
});

test('Shaking the phone on the week plan rolls one dinner into a free evening', async ({ page }) => {
  // Next week: other specs plan today's dinner.
  const next = new Date(Date.now() + 7 * 86_400_000).toISOString().slice(0, 10);
  await page.goto(`/week?from=${next}`);
  const meals = page.locator('.plan-meal');
  const before = await meals.count();
  try {
    await afterPost(page, async () => {
      await shake(page);
      await expect(page.locator('.egg-dice')).toHaveCount(1);
    });
    await expect(meals).toHaveCount(before + 1);
    await expect(page.locator('.notice')).toContainText('1 Abendessen eingeplant.');
    await expect(page.locator('.egg-dice')).toHaveCount(0);
  } finally {
    await page.goto(`/week?from=${next}`);
    for (let left = await meals.count(); left > before; left--) {
      await afterPost(page, () => page.locator('form[action="/week/remove"]').first().evaluate(f => (f as HTMLFormElement).requestSubmit()));
    }
  }
});

test('One jolt, as when the phone is put down, rolls nothing', async ({ page }) => {
  await page.goto('/week');
  await page.evaluate(() => {
    window.dispatchEvent(new DeviceMotionEvent('devicemotion', { accelerationIncludingGravity: { x: 30, y: 20, z: 5 } }));
  });
  await expect(page.locator('.egg-dice')).toHaveCount(0);
});

test('A stored plan from an earlier day, whose fill buttons are off, rolls nothing', async ({ page }) => {
  await page.goto('/week');
  await page.locator('.plan-fill button').evaluateAll(all => all.forEach(b => { (b as HTMLButtonElement).disabled = true; }));
  await shake(page);
  await expect(page.locator('.egg-dice')).toHaveCount(0);
});

test('Pulling down in the installed app refreshes the page and lets it settle again', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a pull is a touch gesture');
  await installed(page);
  await page.goto('/week');
  const top = () => page.locator('.main').evaluate(el => el.style.top);

  await pull(page, 60);
  await expect.poll(top).toBe('');
  await expect(page.locator('.pull-logo')).not.toHaveClass(/is-held/);

  await afterPost(page, () => pull(page, 160, async () => {
    expect(await top()).toMatch(/^\d+(\.\d+)?px$/);
    expect(Number(await page.locator('.pull-logo').evaluate(el => getComputedStyle(el).opacity))).toBe(1);
  }));
  await expect.poll(top).toBe('');
  await expect.poll(() => page.locator('.pull-logo').evaluate(el => getComputedStyle(el).opacity)).toBe('0');
});

test('In the browser its own pull to refresh stays alone', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'a pull is a touch gesture');
  await page.goto('/week');
  await pull(page, 100, async () => {
    expect(await page.locator('.main').evaluate(el => el.style.top)).toBe('');
  });
});

test('Seven taps on the version open the enzyme; histamine is fed by drag, tap and keyboard', async ({ page }) => {
  await page.goto('/help');
  const version = page.locator('[data-dao-taps]');
  const enzyme = page.locator('.dao-enzyme');
  for (let i = 0; i < 6; i++) await version.click();
  await expect(enzyme).toBeHidden();
  await version.click();
  await expect(enzyme).toBeVisible();

  const text = page.locator('.dao-enzyme__text');
  const balls = page.locator('.dao-enzyme__h:not(.is-gone)');
  // The substance, not the intolerance named after it.
  await expect(balls.first()).toHaveAccessibleName('Histamin');
  const scene = (await page.locator('.dao-enzyme__scene').boundingBox())!;
  const ball = (await balls.first().boundingBox())!;
  await page.mouse.move(ball.x + ball.width / 2, ball.y + ball.height / 2);
  await page.mouse.down();
  await page.mouse.move(scene.x + scene.width / 2, scene.y + scene.height / 2, { steps: 6 });
  await page.mouse.up();
  await expect(text).toHaveText('1 von 6 abgebaut');

  await balls.first().click();
  await expect(text).toHaveText('2 von 6 abgebaut');

  await balls.first().focus();
  for (let i = 0; i < 4; i++) await page.keyboard.press('Enter');
  await expect(text).toHaveText('Alles abgebaut');

  const again = page.locator('.dao-enzyme__again');
  await expect(again).toBeFocused();
  await again.click();
  await expect(balls).toHaveCount(6);
  await page.keyboard.press('Escape');
  await expect(enzyme).toBeHidden();
});

test('A drag turns the enzyme', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/knowledge/dao');
  await page.locator('.dao-drawing').click();
  const enzyme = page.locator('.dao-enzyme');
  await expect(enzyme).toBeVisible();
  const turned = () => enzyme.evaluate(el => parseFloat(el.style.getPropertyValue('--ry')));
  await expect.poll(turned).toBe(0);
  const scene = (await page.locator('.dao-enzyme__scene').boundingBox())!;
  const [x, y] = [scene.x + scene.width / 2, scene.y + scene.height / 2 + 60];
  await page.mouse.move(x, y);
  await page.mouse.down();
  await page.mouse.move(x + 100, y, { steps: 5 });
  await page.mouse.up();
  await expect.poll(turned).toBeGreaterThan(40);
});
