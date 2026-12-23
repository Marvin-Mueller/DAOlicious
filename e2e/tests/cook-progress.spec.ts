import type { Page } from '@playwright/test';
import { test, expect } from './fixtures';

// The progress line of the cooking mode (js/cooking.js, css/cooking.css) fills a segment with
// "Weiter" and empties it with "Zurück". It never moves by itself: not when the page opens on a
// step, and not when a link jumps to one.

const recipe = '/recipe/green-haehnchen-reis';

type Watched = { barRuns: string[] };

// Notes every run of the line's own transition, by the step it ran to.
async function watchLine(page: Page): Promise<() => Promise<string[]>> {
  await page.addInitScript(() => {
    const w = window as unknown as Watched;
    w.barRuns = [];
    document.addEventListener('transitionrun', e => {
      if ((e.target as Element).matches('[data-cook-bar]')) w.barRuns.push(location.hash);
    });
  });
  return () => page.evaluate(() => (window as unknown as Watched).barRuns);
}

const line = (page: Page) => page.locator('[data-cook-bar]');
const shown = (page: Page, step: number) => expect(page.locator('.cook-step.is-current')).toHaveId(`schritt-${step}`);
// Two frames: enough for a transition started by the last change to have run.
const settled = (page: Page) => page.evaluate(() => new Promise<void>(done => requestAnimationFrame(() => requestAnimationFrame(() => done()))));

// How many screens' segments are filled once the line stands still.
const filled = (page: Page) => line(page).evaluate(async bar => {
  await Promise.all(bar.getAnimations().map(a => a.finished.catch(() => null)));
  const screens = document.querySelectorAll('[data-cook] [data-step]').length;
  return Math.round((bar.getBoundingClientRect().width / bar.parentElement!.getBoundingClientRect().width) * screens * 100) / 100;
});

const turn = (page: Page, name: 'Weiter' | 'Zurück') =>
  page.locator('.cook-step.is-current').getByRole('link', { name }).click();

test('The progress line fills with "Weiter" and empties with "Zurück"', async ({ page }) => {
  const runs = await watchLine(page);
  await page.goto(`${recipe}/cook`);
  await shown(page, 0);
  await settled(page);
  expect(await runs()).toEqual([]);
  expect(await filled(page)).toBeCloseTo(1, 1);

  await turn(page, 'Weiter');
  await shown(page, 1);
  await expect.poll(runs).toEqual(['#schritt-1']);
  expect(await filled(page)).toBeCloseTo(2, 1);

  await turn(page, 'Weiter');
  await shown(page, 2);
  await expect.poll(runs).toEqual(['#schritt-1', '#schritt-2']);
  expect(await filled(page)).toBeCloseTo(3, 1);

  await turn(page, 'Zurück');
  await shown(page, 1);
  await expect.poll(runs).toEqual(['#schritt-1', '#schritt-2', '#schritt-1']);
  expect(await filled(page)).toBeCloseTo(2, 1);
});

test('The progress line stands still when the page opens or a link jumps to a step', async ({ page }) => {
  const runs = await watchLine(page);
  // From the recipe page, without a full load.
  await page.goto(recipe);
  await page.locator(`a[href*="${recipe}/cook"]`).filter({ visible: true }).first().click();
  await expect(page.locator('.cook-step.is-current')).toBeVisible();
  await settled(page);
  expect(await runs()).toEqual([]);

  // Opened on a step, then a jump by address right after a turn.
  await page.goto(`${recipe}/cook#schritt-2`);
  await page.reload();
  await shown(page, 2);
  await settled(page);
  expect(await runs()).toEqual([]);
  expect(await filled(page)).toBeCloseTo(3, 1);
  await turn(page, 'Zurück');
  await expect.poll(runs).toHaveLength(1);
  expect(await filled(page)).toBeCloseTo(2, 1);
  await page.evaluate(() => { location.hash = '#schritt-3'; });
  await shown(page, 3);
  await settled(page);
  expect(await runs()).toHaveLength(1);
  expect(await filled(page)).toBeCloseTo(4, 1);
});

test('With reduced motion the progress line is simply there', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  const runs = await watchLine(page);
  await page.goto(`${recipe}/cook`);
  await shown(page, 0);
  await turn(page, 'Weiter');
  await shown(page, 1);
  await settled(page);
  expect(await runs()).toEqual([]);
  expect(await filled(page)).toBeCloseTo(2, 1);
});
