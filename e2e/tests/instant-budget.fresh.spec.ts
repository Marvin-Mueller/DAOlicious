import { test as base, expect, type Locator, type Page } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { formPost, ownPerson } from './diary-person';

// The instant budget (ADR 0089, docs/plans/instant.md 53i): with every request to the server
// held back for 800 ms, a tap on a core action shows its new state within `tapMs`, and a page
// opened before is on screen within `storedPageMs` (e2e/perf-budget.json). Both are measured in
// the page, from the finger leaving the glass to the frame that shows the change, and the median
// of several tries counts, so one busy moment of the machine does not fail the run. The logged
// "perf" lines are what the scorecard shows (scripts/scorecard.py).
// Plain Playwright and a silent live stream for the same reasons as instant-pages.fresh.spec.ts.
const budget = JSON.parse(readFileSync(join(__dirname, '..', 'perf-budget.json'), 'utf8')) as { tapMs: number; storedPageMs: number };
const delayMs = 800;
const recipe = '/recipe/yellow-kartoffelgratin';

const test = base.extend({
  context: async ({ context }, use) => {
    await context.addInitScript(() => {
      class Silent extends EventTarget { readyState = 1; url = location.origin + '/live'; close() { this.readyState = 2; } }
      Object.assign(Silent, { CONNECTING: 0, OPEN: 1, CLOSED: 2 });
      Object.assign(window, { EventSource: Silent });
    });
    await use(context);
  },
});
test.describe.configure({ mode: 'serial' });

/** Opens the page under the service worker, as on the installed app. */
async function start(page: Page, path: string): Promise<void> {
  await page.goto(path);
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
  await page.reload();
  await page.waitForTimeout(300);
}

const slowNetwork = (page: Page) => page.context().route('**/*', async route => {
  const request = route.request();
  if (request.serviceWorker() || request.method() === 'POST') await new Promise(done => setTimeout(done, delayMs));
  await route.continue().catch(() => { /* the test is over */ });
});

const median = (values: number[]) => values.toSorted((a, b) => a - b)[Math.floor(values.length / 2)];

function check(kind: 'tap' | 'stored', name: string, tries: number[], limit: number): void {
  const ms = Math.round(median(tries));
  console.log(`perf ${kind} ${name}: ${ms} ms (${tries.map(Math.round).join(', ')})`);
  expect.soft(ms, `${kind} ${name} (ms)`).toBeLessThanOrEqual(limit);
}

/** Taps the button; the milliseconds until a frame shows `shown` with another state or text. */
async function tap(button: Locator, shown: Locator): Promise<number> {
  await button.scrollIntoViewIfNeeded();
  const took = await shown.evaluateHandle(el => {
    const look = () => [el.getAttribute('aria-pressed'), (el as HTMLElement).hidden, el.textContent].join('|');
    const before = look();
    const measured = new Promise<number>(done => window.addEventListener('pointerup', up => {
      const frame = () => {
        if (look() === before) requestAnimationFrame(frame);
        else setTimeout(() => done(performance.now() - up.timeStamp)); // after this frame is painted
      };
      requestAnimationFrame(frame);
    }, { capture: true, once: true }));
    return { measured };
  });
  await button.click();
  return took.evaluate(({ measured }) => measured);
}

/** Taps the buttons in turn, twice, so that the last tap leaves everything as it was. */
async function taps(page: Page, name: string, buttons: Locator[], shown: Locator): Promise<void> {
  const tries: number[] = [];
  for (const button of [...buttons, ...buttons]) {
    tries.push(await tap(button, shown));
    await page.waitForTimeout(100);
  }
  check('tap', name, tries, budget.tapMs);
}

/** The taps are stored: nothing instant is on its way any more. */
const settled = (page: Page) => expect.poll(() => page.evaluate(() =>
  (window as unknown as { dao?: { saving?: number } }).dao?.saving ?? 0), { timeout: 20_000 }).toBe(0);

test('Instant budget: heart, stars and people count', async ({ page }) => {
  await start(page, recipe);
  await page.locator('#vertragen .fold__summary').click(); // "Wie war's?" is folded
  await slowNetwork(page);

  const heart = page.locator('form[action="/recipes/favorite"] button');
  await taps(page, 'heart', [heart, heart], heart);

  const stars = page.locator('form.star-row').first();
  const fourth = stars.locator('[data-instant-step="4"]');
  await taps(page, 'stars', [fourth, fourth], fourth);

  const guests = page.locator('form[action="/for/guests"]');
  await taps(page, 'people count', [guests.locator('[data-instant-step="1"]'), guests.locator('[data-instant-step="-1"]')],
    guests.locator('.portions__count'));
  await settled(page);
});

test('Instant budget: ticks on the shopping list and in the cooking mode', async ({ page }) => {
  await start(page, '/shopping');
  await page.locator('#shop-add-name').fill('Tempo-Brot');
  await page.locator('form[action="/shopping/own"] button[type=submit]').click();
  const line = page.locator('form[action="/shopping/tick"] button', { hasText: 'Tempo-Brot' });
  await expect(line).toHaveAttribute('aria-pressed', 'false');
  await slowNetwork(page);
  await taps(page, 'shopping tick', [line, line], line);

  await page.goto(`${recipe}/cook`);
  const ingredient = page.locator('#schritt-0 [data-cook-check="0"]');
  await taps(page, 'cooking tick', [ingredient, ingredient], ingredient);

  // The specs that follow in this household expect an empty list.
  await page.context().unrouteAll({ behavior: 'ignoreErrors' });
  await formPost(page)('/shopping/clear', {});
});

test('Instant budget: "Ohne Beschwerden" in the diary', async ({ page }) => {
  const { personId, post } = await ownPerson(page, 'Tempo');
  try {
    // A one-way mark: three days, one tap each.
    const day = (ago: number) => new Date(Date.now() - ago * 86_400_000).toISOString().slice(0, 10);
    for (const ago of [1, 2, 3]) await post('/diary/meal', { personId, what: 'Reis', at: `${day(ago)}T12:00` });
    await start(page, `/diary?person=${personId}`);
    await slowNetwork(page);
    const tries: number[] = [];
    for (let left = 3; left > 0; left--) {
      // The timeline's day marks; the today card's "Gut" posts to the same endpoint.
      const forms = page.locator('form[action="/diary/no-symptoms"][data-instant]');
      await expect(forms).toHaveCount(left, { timeout: 10_000 });
      tries.push(await tap(forms.first().getByRole('button'), forms.first().locator('[data-instant-done]')));
    }
    check('tap', 'no symptoms', tries, budget.tapMs);
    await settled(page);
  } finally {
    await page.context().unrouteAll({ behavior: 'ignoreErrors' });
    await post('/profile/delete', { id: personId });
  }
});

test('Instant budget: tabs and a recipe opened before', async ({ page }) => {
  const paths = ['/', '/recipes', '/week', '/shopping', '/diary', recipe];
  await start(page, '/');
  const open = (path: string) => page.evaluate(to => new Promise<number>(done => {
    const { Blazor } = window as unknown as { Blazor: {
      navigateTo: (p: string) => void; addEventListener: (e: string, f: () => void) => void; removeEventListener: (e: string, f: () => void) => void } };
    const from = performance.now();
    const shown = () => {
      Blazor.removeEventListener('enhancedload', shown);
      requestAnimationFrame(() => setTimeout(() => done(performance.now() - from))); // after the frame is painted
    };
    Blazor.addEventListener('enhancedload', shown);
    Blazor.navigateTo(to);
  }), path);

  // Twice: hints that show only once are gone in the copies of the second round.
  for (const path of [...paths, ...paths]) {
    await open(path);
    await page.waitForTimeout(150);
  }
  await slowNetwork(page);
  const tries = new Map(paths.map(path => [path, [] as number[]]));
  for (let round = 0; round < 5; round++) {
    for (const path of paths) {
      tries.get(path)!.push(await open(path));
      await page.waitForTimeout(150);
    }
  }
  for (const [path, ms] of tries) check('stored', path, ms, budget.storedPageMs);
});
