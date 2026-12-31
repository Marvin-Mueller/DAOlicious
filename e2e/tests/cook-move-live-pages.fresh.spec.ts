import { test, expect, afterPost } from './fixtures';
import type { Page } from '@playwright/test';

// Going on with a cooking on another device (docs/features/cooking-on-another-device.md): the step, the timers
// and the ticks move with one tap, and exactly one device rings. Runs alone with the
// other live-pages specs (playwright.config.ts): what is being cooked shows on the start page of the
// whole household.
test.use({ live: true });

const recipe = 'red-shakshuka';
const cook = `/recipe/${recipe}/cook`;
const text = (page: Page) => page.locator('.cook-step.is-current .cook-step__text');
const next = (page: Page) => page.locator('.cook-step.is-current .cook-step__nav .btn--primary').click();
const offer = (page: Page) => page.locator('[data-cook-take]');
const timers = (page: Page) => page.locator('[data-cook-timers] .cook-timer');
const told = (page: Page) => page.waitForResponse(r => new URL(r.url()).pathname === '/cook-now' && r.request().method() === 'POST');
const startTimer = async (page: Page, seconds: number, label: string) => {
  const post = told(page);
  await page.evaluate(([s, l]) => (window as any).daoCook.startTimer({ seconds: s, label: l }), [seconds, label] as const);
  await post;
  await page.evaluate(() => (window as any).daoTimerHero.close());
};
// Counts what the page rings: the chime is the only sound it makes.
const countRings = (page: Page) => page.addInitScript(() => {
  (window as any).rings = 0;
  navigator.vibrate = () => { (window as any).rings++; return true; };
});
// What an attempt before left on the stove would be offered here.
const clearStove = async (page: Page) => {
  await page.goto(cook);
  await page.evaluate(async () => {
    const token = document.querySelector<HTMLInputElement>('input[name="__RequestVerificationToken"]')!.value;
    const post = (to: string, id: string) => {
      const body = new FormData();
      for (const [name, value] of [['__RequestVerificationToken', token], ['id', id]]) body.set(name, value);
      return fetch(to, { method: 'POST', body });
    };
    for (const { id } of await (await fetch('/cook-now')).json()) {
      await post('/cook-now/take', id);
      await post('/cook-now/end', id);
    }
  });
};
const rings = (page: Page) => page.evaluate(() => (window as any).rings as number);

test('The cooking moves to another device and back, with its timers', async ({ page, browser }, info) => {
  const context = await browser.newContext(info.project.use);
  const tablet = await context.newPage();
  await countRings(page);
  await countRings(tablet);
  try {
    await clearStove(tablet);
    await tablet.goto('/');
    await expect(offer(tablet)).toHaveCount(0);

    // Opening the page is not yet cooking; the first step is.
    await page.goto(cook);
    await page.locator('.cook-step.is-current [data-cook-check]').first().click();
    const begun = told(page);
    await next(page);
    await begun;
    const turned = told(page);
    await next(page);
    await turned;
    const step = await text(page).innerText();
    await startTimer(page, 600, 'Sauce');

    // The open start page shows it by itself; one tap goes on at the same step.
    await afterPost(tablet, () => offer(tablet).click());
    await expect(text(tablet)).toHaveText(step);
    await expect(timers(tablet)).toHaveCount(1);
    await tablet.goto(`${cook}#schritt-0`);
    await expect(tablet.locator('.cook-step.is-current [data-cook-check][aria-pressed="true"]')).toHaveCount(1);
    await next(tablet);

    // The first device stands by: the way back in place of the step, and no timer that could ring.
    await expect(page.locator('[data-cook-away]')).toBeVisible();
    await expect.poll(() => page.evaluate(() => (window as any).daoCook.timers().length)).toBe(0);

    // One that ends rings there and only there.
    await startTimer(tablet, 2, 'Reis');
    const rung = told(tablet);
    await expect.poll(() => rings(tablet)).toBe(1);
    await rung;
    expect(await rings(page)).toBe(0);
    await tablet.evaluate(() => (window as any).daoTimerHero.close());

    // And back.
    const there = await text(tablet).innerText();
    await afterPost(page, () => offer(page).click());
    await expect(text(page)).toHaveText(there);
    await expect(timers(page)).toHaveCount(2);
    await expect(tablet.locator('[data-cook-away]')).toBeVisible();
    expect(await rings(page)).toBe(0);

    // Done: nobody is offered anything any more, and the other device leaves the cooking page.
    for (const off of [1, 0]) await timers(page).nth(off).locator('[data-cook-timer-off]').click();
    await page.locator('.cook__bar [data-swipe-close]').click();
    await expect(tablet).toHaveURL(new RegExp(`/recipe/${recipe}$`));
    await tablet.goto('/');
    await expect(offer(tablet)).toHaveCount(0);
  } finally {
    await context.close();
  }
});

test('A timer nobody hears on the new device rings on the old one', async ({ page, browser }, info) => {
  test.slow();
  const context = await browser.newContext(info.project.use);
  const tablet = await context.newPage();
  await countRings(page);
  try {
    await clearStove(tablet);
    await page.goto(cook);
    const begun = told(page);
    await next(page);
    await begun;
    await startTimer(page, 12, 'Sauce');
    await tablet.goto('/');
    await afterPost(tablet, () => offer(tablet).click());
    await expect(timers(tablet)).toHaveCount(1);
    await expect(page.locator('[data-cook-away]')).toBeVisible();
    await expect.poll(() => page.evaluate(() => (window as any).daoCook.timers().length)).toBe(0);
    await tablet.close(); // its battery is empty

    await expect.poll(() => rings(page), { timeout: 45_000 }).toBe(1);

    await afterPost(page, () => offer(page).click());
    await expect(text(page)).toBeVisible();
    await expect(timers(page)).toHaveCount(1);
    await page.waitForTimeout(2500); // two ticks
    expect(await rings(page)).toBe(1); // heard already
    await page.locator('[data-cook-timer-off]').first().click();
    await page.locator('.cook__bar [data-swipe-close]').click();
    await expect(page).toHaveURL(new RegExp(`/recipe/${recipe}$`));
  } finally {
    await context.close();
  }
});

test('A minute more on the new device counts, even after the old one rang', async ({ page, browser }, info) => {
  const context = await browser.newContext(info.project.use);
  const tablet = await context.newPage();
  try {
    await clearStove(tablet);
    await page.goto(cook);
    const begun = told(page);
    await next(page);
    await begun;
    await startTimer(page, 600, 'Sauce');
    await tablet.goto('/');
    await afterPost(tablet, () => offer(tablet).click());
    await expect(timers(tablet)).toHaveCount(1);
    await expect(page.locator('[data-cook-away]')).toBeVisible();

    await expect.poll(() => page.evaluate(() => (window as any).daoCook.timers().length)).toBe(0);

    // As if it had rung here a moment ago, with the end from before the extra minute.
    await page.evaluate(() => {
      const [item] = JSON.parse(localStorage.getItem('dao-cook-away')!);
      const timer = { ...item.timer, end: Date.now() - 20_000, rung: true };
      localStorage.setItem('dao-cook-away', JSON.stringify([{ ...item, timer, heard: true }]));
      (window as any).daoCook.replaceTimers([], [timer]);
    });
    // The device asks every five seconds.
    await expect.poll(() => page.evaluate(() => (window as any).daoCook.timers().length), { timeout: 15_000 }).toBe(0);
    const [watched] = await page.evaluate(() => JSON.parse(localStorage.getItem('dao-cook-away')!));
    expect(watched.heard).toBeFalsy();
    expect(watched.timer.end).toBeGreaterThan(Date.now());

    // Given more time on both: the longer one here stays.
    await page.evaluate(() => {
      const [item] = JSON.parse(localStorage.getItem('dao-cook-away')!);
      localStorage.setItem('dao-cook-away', JSON.stringify([{ ...item, timer: { ...item.timer, end: Date.now() - 20_000 }, heard: true }]));
      (window as any).daoCook.replaceTimers([], [{ ...item.timer, end: Date.now() + 3_600_000 }]);
    });
    await expect.poll(() => page.evaluate(() => JSON.parse(localStorage.getItem('dao-cook-away')!)[0].next ?? 0), { timeout: 15_000 }).toBeGreaterThan(0);
    expect(await page.evaluate(() => (window as any).daoCook.timers().length)).toBe(1);
  } finally {
    await clearStove(tablet);
    await context.close();
  }
});

test('A bad line loses neither the timers nor the step', async ({ page, browser }, info) => {
  const context = await browser.newContext({ ...info.project.use, serviceWorkers: 'block' });
  const tablet = await context.newPage();
  try {
    await clearStove(tablet);
    await page.goto(cook);
    await page.locator('.cook-step.is-current [data-cook-check]').first().click();
    const begun = told(page);
    await next(page);
    await begun;
    await startTimer(page, 600, 'Sauce');
    await tablet.goto('/');

    // The first question after the move gets no answer, and the step is turned meanwhile.
    let refused = 0;
    await tablet.route('**/cook-now', route => (route.request().method() === 'GET' && refused++ < 2 ? route.fulfill({ status: 502 }) : route.continue()));
    await afterPost(tablet, () => offer(tablet).click());
    await expect(text(tablet)).toBeVisible();
    const before = await text(tablet).innerText();
    await next(tablet);
    const turned = await text(tablet).innerText();
    expect(turned).not.toBe(before);

    await expect(timers(tablet)).toHaveCount(1);
    await expect(page.locator('[data-cook-away]')).toBeVisible();
    await expect(text(tablet)).toHaveText(turned);
    await expect(tablet.locator('[data-cook-check][aria-pressed="true"]')).not.toHaveCount(0);
  } finally {
    await clearStove(tablet);
    await context.close();
  }
});

test('A device that missed the move asks again, and a step told on a bad line still arrives', async ({ browser }, info) => {
  const tablet = await (await browser.newContext(info.project.use)).newPage();
  const phone = await (await browser.newContext({ ...info.project.use, serviceWorkers: 'block' })).newPage();
  try {
    await clearStove(tablet);
    await phone.goto(cook);
    const begun = told(phone);
    await next(phone);
    await begun;

    // The step is turned while nothing gets through, and the page is left.
    await phone.route('**/cook-now', route => (route.request().method() === 'POST' ? route.fulfill({ status: 502 }) : route.continue()));
    const lost = told(phone);
    await next(phone);
    await lost;
    const step = await text(phone).innerText();
    await phone.evaluate(() => (window as any).Blazor.navigateTo('/'));
    await phone.waitForURL(url => url.pathname === '/');
    await phone.unroute('**/cook-now');
    await told(phone);
    await tablet.goto('/');
    await tablet.locator('[data-cook-offer]').waitFor();

    // Back at the step; it moves away while this device hears no answer.
    await phone.locator('[data-cook-offer] .cook-move__go').click();
    await expect(text(phone)).toHaveText(step);
    let refused = 0;
    await phone.route('**/cook-now', route => (route.request().method() === 'GET' && refused++ < 2 ? route.fulfill({ status: 502 }) : route.continue()));
    await afterPost(tablet, () => offer(tablet).click());
    await expect(text(tablet)).toHaveText(step);
    await expect(phone.locator('[data-cook-away]')).toBeVisible({ timeout: 15_000 });
    expect(refused).toBeGreaterThan(1);
  } finally {
    await clearStove(tablet);
    await phone.context().close();
    await tablet.context().close();
  }
});

test('A step turned before the first answer is not turned back when the page is left', async ({ browser }, info) => {
  const phone = await (await browser.newContext({ ...info.project.use, serviceWorkers: 'block' })).newPage();
  const screenThere = () => phone.evaluate(async () => (await (await fetch('/cook-now?check')).json())[0]?.place.screen);
  try {
    await clearStove(phone);
    await phone.goto(cook);
    const begun = told(phone);
    await next(phone);
    await begun;

    // The machine wakes up: the questions of the loaded page get no answer.
    await phone.route('**/cook-now', route => (route.request().method() === 'GET' ? route.fulfill({ status: 502 }) : route.continue()));
    await phone.reload();
    const turned = told(phone);
    await next(phone);
    await turned;
    const screen = await phone.evaluate(() => (window as any).daoCook.current());
    expect(await screenThere()).toBe(screen);
    await phone.evaluate(() => (window as any).Blazor.navigateTo('/'));
    await phone.waitForURL(url => url.pathname === '/');
    await phone.waitForTimeout(1500); // what is still untold would be told now
    expect(await screenThere()).toBe(screen);
  } finally {
    await phone.unrouteAll({ behavior: 'ignoreErrors' });
    await clearStove(phone);
    await phone.context().close();
  }
});

test('Both cook it already: the card moves the step, and every timer stays', async ({ page, browser }, info) => {
  const context = await browser.newContext(info.project.use);
  const tablet = await context.newPage();
  try {
    await clearStove(tablet);
    for (const [device, label] of [[tablet, 'Reis'], [page, 'Sauce']] as const) {
      await device.goto(cook);
      const begun = told(device);
      await next(device);
      await begun;
      await startTimer(device, 600, label);
    }
    await tablet.goto('/');
    await afterPost(tablet, () => offer(tablet).click());
    await expect(timers(tablet)).toHaveCount(2);
    await expect(page.locator('[data-cook-away]')).toBeVisible();
  } finally {
    await clearStove(tablet);
    await context.close();
  }
});

test('The start page leads back to the step, and offers what is cooked, not what was looked at', async ({ page, browser }, info) => {
  const context = await browser.newContext(info.project.use);
  const tablet = await context.newPage();
  try {
    await clearStove(tablet);
    for (const url of [cook, '/recipe/yellow-kartoffelstock/cook', `${cook}#schritt-1`]) {
      await page.goto(url);
      const begun = told(page);
      await next(page);
      await begun;
      await page.waitForTimeout(2000); // the page's own stream has answered and compared
    }
    const step = await text(page).innerText();
    await tablet.goto('/');
    await expect(tablet.locator('[data-cook-offer]')).toHaveAttribute('data-cook-offer', recipe);
    await page.goto('/');
    await page.locator('[data-cook-offer] .cook-move__go').click();
    await expect(text(page)).toHaveText(step);

    // Done: the open start page offers what is left, and after that the card closes instead of vanishing.
    await tablet.evaluate(() => {
      new MutationObserver(() => {
        const leaving = document.querySelector('.cook-move.is-leaving');
        if (leaving?.getAnimations().length) (window as any).leaving = true;
      }).observe(document.body, { childList: true, subtree: true });
    });
    while (await page.locator('.cook-step.is-current [data-cook-go]').getByText('Weiter').count()) await next(page);
    const ended = page.waitForResponse(r => new URL(r.url()).pathname === '/cook-now/end');
    await page.locator('.cook-step.is-current').getByText('Fertig', { exact: true }).click();
    await ended;
    await expect(tablet.locator('[data-cook-offer]')).toHaveAttribute('data-cook-offer', 'yellow-kartoffelstock');
    await clearStove(page);
    await expect(tablet.locator('.cook-move')).toHaveCount(0);
    expect(await tablet.evaluate(() => (window as any).leaving)).toBe(true);
  } finally {
    await clearStove(tablet);
    await context.close();
  }
});

test('A late answer does not turn the step back', async ({ page, browser }, info) => {
  const context = await browser.newContext({ ...info.project.use, serviceWorkers: 'block' });
  const tablet = await context.newPage();
  try {
    await clearStove(tablet);
    await page.goto(cook);
    const begun = told(page);
    await next(page);
    await begun;
    await tablet.goto('/');
    // The second question after the move is answered from before the first one was worked in.
    let asked = 0;
    let late: Promise<void> | undefined;
    await tablet.route('**/cook-now', async route => {
      if (route.request().method() !== 'GET') return route.continue();
      const answer = await route.fetch();
      if (++asked === 1) {
        late = tablet.evaluate(() => { document.dispatchEvent(new CustomEvent('dao-household')); });
        await late;
      } else if (asked === 2) {
        await new Promise(done => setTimeout(done, 1500));
      }
      await route.fulfill({ response: answer });
    });
    const held = told(tablet);
    await afterPost(tablet, () => offer(tablet).click());
    await held;
    await tablet.locator('.cook-step.is-current [data-cook-go]').first().click();
    const turned = await tablet.evaluate(() => (window as any).daoCook.current());
    await tablet.waitForTimeout(2500);
    expect(asked).toBeGreaterThan(1);
    expect(await tablet.evaluate(() => (window as any).daoCook.current())).toBe(turned);
  } finally {
    await tablet.unrouteAll({ behavior: 'ignoreErrors' });
    await clearStove(tablet);
    await context.close();
  }
});
