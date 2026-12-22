import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import type { Page } from '@playwright/test';
import { test, expect } from './fixtures';

// The native app tells the Apple Watch what is being cooked and does what is tapped there
// (docs/plans/native-app.md, 18f). Its script runs here on the web's pages, with a stand-in for the device.

const recipe = '/recipe/yellow-pasta-cremefraiche';
const script = readFileSync(join(__dirname, '../../src/DAOlicious.App/wwwroot/watch-link.js'), 'utf8');

type Line = { text: string; note: string | null; warn: boolean };
type Step = { label: string; text: string; note: string | null; times: { text: string; label: string; spoken: string }[]; lines: Line[] };
type Cooking = { recipe: string; title: string; step: number; steps: Step[] };

async function openWithWatch(page: Page, path: string) {
  await page.goto(path);
  await connectWatch(page);
}

async function connectWatch(page: Page) {
  await page.evaluate(script); // a script tag would be stopped by the web's content security policy
  await page.evaluate(() => {
    const w = window as any;
    w.told = {};
    w.daoWatch.connect({ invokeMethodAsync: async (method: string, json: string) => { w.told[method] = JSON.parse(json); } });
  });
}

const cooking = (page: Page) => page.evaluate(() => (window as any).told.ShowCooking as Cooking);
const timers = (page: Page) => page.evaluate(() => (window as any).told.ShowTimers as { id: string; label: string; end: number }[]);
const tap = (page: Page, command: object) => page.evaluate(json => (window as any).daoWatch.run(json) as boolean, JSON.stringify(command));

test('The watch gets the steps as the page shows them, with what to use instead', async ({ page }) => {
  await openWithWatch(page, `${recipe}/cook`);
  const told = await cooking(page);

  expect(told.title).toBe((await page.locator('.cook__title').textContent())?.trim());
  expect(told.steps).toHaveLength(await page.locator('[data-step]').count());
  expect(told.step).toBe(0);
  expect(told.steps[1].label).toContain('Schritt 1');
  expect(told.steps[1].text.length).toBeGreaterThan(10);
  // Every substitute on the page is on the watch, too: the step alone would name the original.
  const notes = told.steps.flatMap(step => step.lines).filter(line => line.note);
  expect(notes).toHaveLength(await page.locator('.cook-step__list .shop-item__note').count());
  expect(notes.length).toBeGreaterThan(0);
  expect(notes[0].text).not.toBe('');
});

test('What stands apart on the page is apart in the text for the watch', async ({ page }) => {
  await openWithWatch(page, `${recipe}/cook`);
  const adapted = (await cooking(page)).steps;
  expect(adapted.map(step => step.label)).toContain('Schritt 3 von 5 Teil 1 von 2');
  const texts = adapted.map(step => step.text);
  expect(texts).toContain('Knoblauch kurz anschwitzen, dann Zucchinischeiben zugeben und 5–7 Minuten goldgelb braten.');
  expect(texts).toContain('Hitze reduzieren, Crème fraîche → Kokosmilch einrühren und kurz aufwärmen. Mit Salz und Pfeffer abschmecken.');

  await openWithWatch(page, `${recipe}/cook?version=original`);
  const lines = (await cooking(page)).steps.flatMap(step => step.lines);
  expect(lines).toContainEqual({ text: '75 g Crème fraîche', note: 'Ersetzen durch Kokosmilch (vollfett)', warn: false });
});

test('The remark on a step is on the watch, too', async ({ page }) => {
  await page.goto(`${recipe}/cook`);
  // No demo recipe has one; the markup is CookingContent.razor's.
  await page.locator('#schritt-1 .cook-step__text').evaluate(text => {
    text.insertAdjacentHTML('afterend', '<p class="cook-step__note"><svg></svg><span>Hinweis: nicht kochen lassen.</span></p>');
  });
  await connectWatch(page);

  const { steps } = await cooking(page);
  expect(steps[1].note).toBe('Hinweis: nicht kochen lassen.');
  expect(steps[2].note).toBeNull();
});

test('Phone and watch turn to the same step', async ({ page }) => {
  await openWithWatch(page, `${recipe}/cook`);
  const id = (await cooking(page)).recipe;

  await page.locator('#schritt-0 [data-cook-go="1"]').click();
  await expect.poll(async () => (await cooking(page)).step).toBe(1);

  expect(await tap(page, { kind: 'step', recipe: id, step: 2 })).toBe(true);
  await expect(page.locator('#schritt-2')).toHaveClass(/is-current/);
  expect((await cooking(page)).step).toBe(2);
  expect(await tap(page, { kind: 'step', recipe: 'another', step: 0 })).toBe(false);
  await expect(page.locator('#schritt-2')).toHaveClass(/is-current/);
});

test('A time tapped on the watch starts one timer, which it can extend and end', async ({ page }) => {
  await openWithWatch(page, `${recipe}/cook`);
  const { recipe: id, steps } = await cooking(page);
  const step = steps.findIndex(s => s.times.length > 0);
  expect(step).toBeGreaterThan(0);
  expect(steps[step].text).toContain(steps[step].times[0].text);

  const start = { kind: 'start', recipe: id, step, time: 0 };
  expect(await tap(page, start)).toBe(true);
  expect(await tap(page, start)).toBe(true); // tapped twice
  const [timer, ...others] = await timers(page);
  expect(others).toHaveLength(0);
  expect(timer.label).toBe(steps[step].times[0].label);

  expect(await tap(page, { kind: 'plus', id: timer.id })).toBe(true);
  expect((await timers(page))[0].end - timer.end).toBe(60_000);

  expect(await tap(page, { kind: 'stop', id: timer.id })).toBe(true);
  expect(await timers(page)).toHaveLength(0);
  expect(await tap(page, { kind: 'stop', id: timer.id })).toBe(false);
});

test('The same time of another recipe does not count as started', async ({ page }) => {
  await openWithWatch(page, `${recipe}/cook`);
  const { recipe: id, steps } = await cooking(page);
  const step = steps.findIndex(s => s.times.length > 0);
  await page.evaluate(label => {
    localStorage.setItem('dao-cook-timers', JSON.stringify([
      { id: '1', label, start: Date.now(), end: Date.now() + 600_000, rung: false, clock: false, url: '/recipe/another/cook#schritt-3' },
    ]));
  }, steps[step].times[0].label);

  expect(await tap(page, { kind: 'start', recipe: id, step, time: 0 })).toBe(true);
  expect((await timers(page)).map(timer => timer.label)).toEqual([steps[step].times[0].label, steps[step].times[0].label]);
});

test('A page that cooks nothing only knows the timers', async ({ page }) => {
  await openWithWatch(page, recipe);

  expect(await cooking(page)).toBeUndefined();
  expect(await timers(page)).toEqual([]);
  expect(await tap(page, { kind: 'step', recipe: 'any', step: 1 })).toBe(false);
  expect(await tap(page, { kind: 'start', recipe: 'any', step: 1, time: 0 })).toBe(false);
});
