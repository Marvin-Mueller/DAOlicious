import { test, expect, notSaved } from './fixtures';
import { test as plain, type Page } from '@playwright/test';
import { cookForStandard } from './cook-for';
import { ownPerson } from './diary-person';

// "plain": the made-up answers (500, an empty 204) make the browser log a console error.
// The people count beside the ingredients and everything that depends on it must never disagree
// for longer than the server needs (docs/plans/instant.md 53b): the amounts, the shopping list
// and the next page all read the count from a cookie that only the answer sets. Phone run only.
const recipe = 'yellow-kartoffelgratin';
const more = (page: Page) => page.getByRole('button', { name: 'Ein Gast mehr' });
const count = (page: Page) => page.locator('.portions__count');
const amounts = (page: Page) => page.locator('.amount-line__qty').allInnerTexts();
const people = async (page: Page) => Number.parseInt(await count(page).innerText(), 10);
// The dock's button submits the form above it by id.
const listButton = (page: Page) => page.locator('button[form]:visible').first();
// On the context, not the page: these posts go through the service worker.
// The nth post gets the nth status (0: the real answer), each after a wait.
const hold = async (page: Page, wait: number, ...statuses: number[]) => {
  let n = 0;
  await page.context().route('**/for/guests', async route => {
    const status = statuses[n++] ?? 0;
    await new Promise(resolve => setTimeout(resolve, wait));
    if (status) await route.fulfill({ status });
    else await route.continue();
  });
};
// What the server shows for the stored count: the open page has to end up the same.
const expectLikeServer = async (page: Page, before: string[]) => {
  await expect.poll(() => amounts(page)).not.toEqual(before);
  const shown = await amounts(page);
  const shownPeople = await people(page);
  await page.reload();
  expect(await amounts(page)).toEqual(shown);
  expect(await people(page)).toBe(shownPeople);
};
const controlled = async (page: Page) => {
  await page.evaluate(async () => { await navigator.serviceWorker.ready; });
  await expect.poll(() => page.evaluate(() => !!navigator.serviceWorker.controller)).toBe(true);
};

test('Instant count: text left in a closed sheet does not hold the amounts back', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  await cookForStandard(page);
  await page.goto(`/recipe/${recipe}`);
  const before = await amounts(page);
  const sheet = page.locator('#portions-sheet');
  await sheet.evaluate((el: HTMLElement) => el.showPopover());
  await sheet.locator('#portions-input').fill('6');
  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect(sheet).toBeHidden();
  await more(page).click();
  await expectLikeServer(page, before);
});

plain('Instant count: the shopping list and the cooking mode wait for the count shown', async ({ page }, info) => {
  plain.skip(info.project.name !== 'handy', 'phone run only');
  await cookForStandard(page);
  await page.goto(`/recipe/${recipe}`);
  const start = await people(page);
  await hold(page, 600);
  const cookie = async () => (await page.context().cookies()).find(c => c.name === 'dao-gaeste')?.value;

  let atPost: string | undefined;
  await page.context().route('**/shopping/recipes', async route => { atPost = await cookie(); await route.fulfill({ status: 204 }); });
  for (let i = 0; i < 3; i++) await more(page).click();
  await expect(count(page)).toHaveText(`${start + 3} Personen`);
  await listButton(page).click();
  await expect.poll(() => atPost, { timeout: 10_000 }).toBe('3');

  await page.goto(`/recipe/${recipe}`);
  let atCook: string | undefined;
  page.on('request', r => { if (new URL(r.url()).pathname.endsWith('/cook')) void cookie().then(v => { atCook ??= v; }); });
  await more(page).click();
  await page.locator('a[href*="/cook"]:visible').first().click();
  await expect(page).toHaveURL(/\/cook/, { timeout: 10_000 });
  await expect.poll(() => atCook).toBe('4');
});

test('Instant count: a server restart and a slow page keep the tap', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  await cookForStandard(page);
  await page.goto(`/recipe/${recipe}`);
  await controlled(page);
  await page.reload(); // the service worker keeps a copy of the page with the old count
  const start = await people(page);
  const before = await amounts(page);
  let posts = 0;
  let slow = true;
  await context.route('**/for/guests', async route => {
    if (posts++ === 0) await route.fulfill({ status: 502 });
    else await route.continue();
  });
  await context.route(`**/recipe/${recipe}`, async route => {
    if (slow) await new Promise(resolve => setTimeout(resolve, 7000)); // longer than NETWORK_WAIT_MS
    await route.continue();
  });
  await more(page).click();
  await expect.poll(() => posts, { timeout: 10_000 }).toBe(2);
  await expect(page.getByRole('alert')).toHaveCount(0);
  await expect.poll(async () => {
    expect(await people(page)).toBe(start + 1); // never back to the stored copy
    return amounts(page);
  }, { timeout: 15_000 }).not.toEqual(before);
  slow = false;
  await expect(page.getByRole('alert')).toHaveCount(0);
});

plain('Instant count: a stored tap before a failed one still moves the amounts', async ({ page }, info) => {
  plain.skip(info.project.name !== 'handy', 'phone run only');
  await cookForStandard(page);
  await page.goto(`/recipe/${recipe}`);
  const start = await people(page);
  const before = await amounts(page);
  await hold(page, 300, 0, 500);
  await more(page).click();
  await more(page).click();
  await expect(notSaved(page)).toBeVisible();
  await expect(count(page)).toHaveText(`${start + 1} Personen`);
  await expect.poll(() => amounts(page)).not.toEqual(before);
  await expect(notSaved(page)).toBeVisible(); // outlives the re-render
  await expectLikeServer(page, before);
});

plain('Instant count: "not saved" goes with the next tap, once that is stored too', async ({ page }, info) => {
  plain.skip(info.project.name !== 'handy', 'phone run only');
  await cookForStandard(page);
  await page.goto(`/recipe/${recipe}`);
  const start = await people(page);
  const before = await amounts(page);
  const shown = await count(page).innerText();
  await hold(page, 100, 500);
  await more(page).click();
  await expect(notSaved(page)).toBeVisible();
  await expect(count(page)).toHaveText(shown);
  await more(page).click();
  // Right at the tap, long before the message would fade by itself.
  await expect(notSaved(page)).toHaveCount(0, { timeout: 1500 });
  await expect(count(page)).toHaveText(`${start + 1} Personen`);
  await expect.poll(() => amounts(page)).not.toEqual(before);
  await expect(notSaved(page)).toHaveCount(0);
  await expectLikeServer(page, before);
});

plain('Instant count: nothing goes on the list with a count that was not saved', async ({ page }, info) => {
  plain.skip(info.project.name !== 'handy', 'phone run only');
  await cookForStandard(page);
  await page.goto(`/recipe/${recipe}`);
  const shown = await count(page).innerText();
  await hold(page, 600, 500);
  let listed = 0;
  await page.context().route('**/shopping/recipes', route => { listed++; return route.fulfill({ status: 204 }); });
  await more(page).click();
  await listButton(page).click();
  await expect(notSaved(page)).toBeVisible();
  await expect(count(page)).toHaveText(shown);
  await page.waitForTimeout(500);
  expect(listed).toBe(0);
});

plain('Instant: an answer "nothing stored" brings the page up to date', async ({ page }, info) => {
  plain.skip(info.project.name !== 'handy', 'phone run only');
  const { personId, post } = await ownPerson(page, 'Sofort schon da');
  try {
    const day = new Date(Date.now() - 86_400_000).toISOString().slice(0, 10);
    await post('/diary/meal', { personId, what: 'Reis', at: `${day}T12:00` });
    await page.goto(`/diary?person=${personId}`);
    const form = page.locator('form[action="/diary/no-symptoms"][data-instant]');
    await expect(form).toHaveCount(1);
    // Meanwhile recorded on another device.
    await page.request.post('/diary/no-symptoms', { form: Object.fromEntries(await form.evaluate((el: HTMLFormElement) => [...new FormData(el)].map(([k, v]) => [k, String(v)]))) });
    await page.context().route('**/diary/no-symptoms', async route => {
      await new Promise(resolve => setTimeout(resolve, 600));
      await route.fulfill({ status: 422 });
    });
    await form.getByRole('button').press('Enter');
    await expect(form.locator('[data-instant-done]')).toBeFocused({ timeout: 1000 });
    await expect(notSaved(page)).toBeVisible();
    await expect(page.locator('.diary-item', { hasText: 'Ohne Beschwerden' })).toBeVisible();
    await expect(form).toHaveCount(0);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});
