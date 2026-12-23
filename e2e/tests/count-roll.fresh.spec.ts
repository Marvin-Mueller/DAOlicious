import type { Page } from '@playwright/test';
import { test, expect, afterPost, removeMeal } from './fixtures';
import { cookForStandard } from './cook-for';
import { formPost } from './diary-person';

// A number that a tap changed rolls to its new value (js/count-roll.js, css/motion.css): at the
// tap or with the answer to it, again on the next tap, never when a page opens.

type Watched = { rolls: string[] };

// Every roll as "what: old>new way". One that goes on after a page patch starts again; it counts once.
async function watchRolls(page: Page): Promise<(what: string) => Promise<string[]>> {
  await page.addInitScript(() => {
    const w = window as unknown as Watched;
    w.rolls = [];
    document.addEventListener('animationstart', e => {
      if (e.animationName !== 'count-in') return;
      const el = e.target as HTMLElement;
      const roll = `${el.dataset.countRoll}: ${el.dataset.rollFrom}>${el.dataset.rollTo} ${el.style.getPropertyValue('--roll-way')}`;
      if (w.rolls.at(-1) !== roll) w.rolls.push(roll);
    });
  });
  return what => page.evaluate(w => (window as unknown as Watched).rolls.filter(r => r.startsWith(w)), what);
}
// Two frames: enough for an animation of a page that just opened to have started.
const settled = (page: Page) => page.evaluate(() => new Promise<void>(done => requestAnimationFrame(() => requestAnimationFrame(() => done()))));
const running = (page: Page) => page.locator('[data-roll-from], [data-roll-to]');

test('The people count rolls at every tap, up and down, not on load', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'phone run only');
  const rolls = await watchRolls(page);
  await cookForStandard(page); // other specs add people to this household
  await page.goto('/recipe/yellow-kartoffelgratin');
  const count = page.locator('.portions__count');
  const start = Number.parseInt(await count.innerText(), 10);
  await settled(page);
  expect(await rolls('people')).toEqual([]);

  await page.getByRole('button', { name: 'Ein Gast mehr' }).click();
  const up = `people: ${start}>${start + 1} 1`;
  await expect.poll(() => rolls('people')).toEqual([up]);
  // The text itself is the new value at once, whatever is drawn over it.
  await expect(count).toHaveText(new RegExp(`^${start + 1} `));
  await expect(running(page)).toHaveCount(0);

  await page.getByRole('button', { name: 'Ein Gast mehr' }).click();
  await expect.poll(() => rolls('people')).toEqual([up, `people: ${start + 1}>${start + 2} 1`]);
  await expect(running(page)).toHaveCount(0);
  await page.getByRole('button', { name: 'Ein Gast weniger' }).click();
  await expect.poll(async () => (await rolls('people')).at(-1)).toBe(`people: ${start + 2}>${start + 1} -1`);
  await expect(running(page)).toHaveCount(0);

  await page.reload();
  await settled(page);
  expect(await rolls('people')).toEqual([]);
});

test('With reduced motion the people count just changes', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'phone run only');
  await page.emulateMedia({ reducedMotion: 'reduce' });
  const rolls = await watchRolls(page);
  await cookForStandard(page); // other specs add people to this household
  await page.goto('/recipe/yellow-kartoffelgratin');
  const count = page.locator('.portions__count');
  const start = Number.parseInt(await count.innerText(), 10);
  await page.getByRole('button', { name: 'Ein Gast mehr' }).click();
  await expect(count).toHaveText(new RegExp(`^${start + 1} `));
  await settled(page);
  expect(await rolls('people')).toEqual([]);
  await expect(running(page)).toHaveCount(0);
});

test('The open count of the shopping list rolls after a tick, not on load', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'phone run only');
  const rolls = await watchRolls(page);
  await page.goto('/shopping');
  const items = [1, 2, 3].map(n => `Rolltest ${n} ${Date.now()}`);
  for (const item of items) {
    await page.locator('#shop-add-name').fill(item);
    await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  }
  await page.reload();
  await settled(page);
  expect(await rolls('shop-open')).toEqual([]);

  // Other specs share this list, so only the direction and that it ran are certain.
  const downs = async () => (await rolls('shop-open')).filter(r => r.endsWith(' -1')).length;
  await page.locator('.shop-item', { hasText: items[0] }).tap();
  await expect.poll(downs).toBeGreaterThanOrEqual(1);
  const first = await downs();
  await expect(running(page)).toHaveCount(0);
  await page.locator('.shop-item', { hasText: items[1] }).tap();
  await expect.poll(downs).toBeGreaterThan(first);

  await page.reload();
  await settled(page);
  expect(await rolls('shop-open')).toEqual([]);
  await page.locator('.shop-item', { hasText: items[2] }).tap();
  await expect.poll(downs).toBeGreaterThanOrEqual(1);
});

test('"Rest der Woche" rolls when a dish goes, not on load or in another week', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'phone run only');
  const rolls = await watchRolls(page);
  // What both dishes put on the list, a price for each, so the week has a sum.
  const form = new URLSearchParams();
  let day = '';
  for (const recipe of ['yellow-kartoffelgratin', 'red-shakshuka']) {
    await page.goto(`/recipe/${recipe}`);
    for (const name of await page.locator('.amount-line__name').allInnerTexts()) {
      form.append('name', name.trim());
      form.append('price', '4.35');
    }
    // The last day that can be planned: no other spec has a dish in that week.
    day = (await page.locator('form[action="/week/plan"] select[name=day] option').last().getAttribute('value'))!;
  }
  form.append('__RequestVerificationToken', await page.locator('input[name="__RequestVerificationToken"]').first().inputValue());
  await page.request.post('/shopping/prices', { data: form.toString(), headers: { 'Content-Type': 'application/x-www-form-urlencoded' } });
  const post = formPost(page);
  await post('/week/plan', { recipeId: 'yellow-kartoffelgratin', day, meal: 'Lunch' });
  await post('/week/plan', { recipeId: 'red-shakshuka', day, meal: 'Dinner' });

  await page.goto(`/week?from=${day}`);
  const sum = page.getByTestId('shop-cost');
  const amount = async () => (await sum.innerText()).match(/\d+[.,]\d+/)![0];
  const both = await amount();
  await settled(page);
  expect(await rolls('week')).toEqual([]);

  const meal = (recipe: string) => page.locator('.plan-meal', { has: page.locator(`a[href="/recipe/${recipe}"]`) });
  await afterPost(page, () => removeMeal(meal('red-shakshuka')));
  await expect.poll(async () => (await rolls('week')).length).toBe(1);
  const one = await amount();
  expect((await rolls('week'))[0]).toMatch(new RegExp(`: ${both}>${one} -1$`));
  await expect(running(page)).toHaveCount(0);

  // There and back by link: the same element shows another number, but no tap changed it.
  await page.getByRole('link', { name: 'Vorige Woche' }).click();
  await expect(sum).toHaveCount(0);
  await page.getByRole('link', { name: 'Nächste Woche' }).click();
  await expect(sum).toHaveText(new RegExp(one));
  await settled(page);
  expect(await rolls('week')).toHaveLength(1);

  await afterPost(page, () => removeMeal(meal('yellow-kartoffelgratin')));
});
