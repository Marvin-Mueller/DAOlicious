import { test, expect, afterPost, openItem, type Page } from './fixtures';
import { ownPerson } from './diary-person';
import { dragFinger, evenly, swipeLeft } from './swipe-left';

// Swipe left to remove, with undo (docs/features/redesign.md, js/remove-undo.js): diary entries and own shopping
// lines. The week plan's dishes: plan-remove.spec.ts.
const waiting = (page: Page) => page.evaluate(() => JSON.parse(localStorage.getItem('dao-outbox') ?? '[]').length as number);
const undo = (page: Page) => page.locator('.notice--undo').getByRole('button', { name: 'Rückgängig' });

test('Diary: a swiped entry goes at once, undo brings it back in its place', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'a swipe is a touch gesture');
  const { personId, post } = await ownPerson(page, `Wischen ${info.repeatEachIndex}`);
  try {
    const day = new Date(Date.now() - 86_400_000).toISOString().slice(0, 10);
    for (const [i, what] of ['Apfel', 'Birne', 'Quitte'].entries()) await post('/diary/meal', { personId, what, at: `${day}T1${i}:00` });
    // A recipe's photo and chip make the widest row: with its underlay it must not widen the page.
    await post('/diary/meal', { personId, recipeId: 'yellow-kartoffelstock', at: `${day}T13:00` });
    await page.goto(`/diary?person=${personId}`);
    await expect(page.locator('.diary-item__photo')).toBeVisible();
    // Against clientWidth: a phone's innerWidth grows with content that is too wide.
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(1);
    const titles = page.locator('.diary-item__title');
    const before = await titles.allInnerTexts();
    const row = page.locator('[data-swipe-remove]', { hasText: 'Birne' });

    await swipeLeft(row, false); // a trackpad or wheel scroll removes nothing
    await expect.poll(() => row.evaluate(el => el.scrollLeft)).toBe(0);
    await expect(row).toBeVisible();

    await afterPost(page, async () => {
      await swipeLeft(row);
      await expect(row).toBeHidden();
      await expect(page.locator('.notice--undo')).toContainText('Entfernt');
      await expect(page.locator('.notice--undo > .notice__icon')).toBeVisible();
    });
    await expect(titles).toHaveCount(3);

    await undo(page).tap(); // the toast outlived the re-render
    await expect(titles).toHaveText(before);
    await expect(page.locator('.notice--undo')).toHaveCount(0);
    await expect.poll(() => waiting(page)).toBe(0);
    await page.reload();
    await expect(titles).toHaveText(before);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Shopping: an own line removed offline stays away, undo keeps it, online it is gone for good', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy', 'one shared list, phone run only');
  const item = `Wischweg ${Date.now()}`;
  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(item);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  const row = page.locator('[data-swipe-remove]', { hasText: item });
  await expect(row).toBeVisible();
  try {
    await context.setOffline(true);
    await swipeLeft(row);
    await expect(row).toBeHidden();
    await undo(page).tap();
    await expect(row).toBeVisible();
    await swipeLeft(row);
    await expect(row).toBeHidden();
    expect(await waiting(page)).toBe(1); // only the last word waits
  } finally {
    await context.setOffline(false);
  }
  await expect.poll(() => waiting(page)).toBe(0);
  await page.reload();
  await expect(page.getByText(item)).toHaveCount(0);
});

test('Shopping: the item sheet removes an own line', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'one shared list, phone run only');
  const item = `Blattweg ${Date.now()}`;
  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(item);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  await openItem(page, item);
  await afterPost(page, () => page.locator('#shop-move').getByRole('button', { name: 'Entfernen' }).click());
  await expect(page.locator('#shop-move')).toBeHidden();
  await expect(page.locator('.shop-item', { hasText: item })).toHaveCount(0);
});

test('A real finger: a slow swipe removes, a short or taken back one does not', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'a swipe is a touch gesture');
  const { personId, post } = await ownPerson(page, `Finger ${info.repeatEachIndex}`);
  try {
    await post('/diary/meal', { personId, what: 'Apfel' });
    await post('/diary/meal', { personId, what: 'Birne' });
    await page.goto(`/diary?person=${personId}`);
    const row = page.locator('[data-swipe-remove]', { hasText: 'Birne' });
    const rests = () => expect.poll(() => row.evaluate(el => el.scrollLeft)).toBe(0);

    await dragFinger(page, row, evenly(-40), 20);
    await rests();
    await swipeLeft(row, false); // the short swipe before must not count for this scroll
    await rests();
    await expect(row).toBeVisible();

    await dragFinger(page, row, [...evenly(-280), ...evenly(270).map(back => back - 280)], 40);
    await rests();
    await expect(row).toBeVisible();

    await afterPost(page, async () => {
      await dragFinger(page, row, [...evenly(-300), -300, -300, -300], 80); // slow, and resting before it lifts
      await expect(row).toBeHidden();
    });
    await expect(page.locator('.diary-item', { hasText: 'Apfel' })).toBeVisible();
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Undo during the re-render: the toast does not come back, the row does', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'a swipe is a touch gesture');
  const { personId, post } = await ownPerson(page, `Langsam ${info.repeatEachIndex}`);
  try {
    await post('/diary/meal', { personId, what: 'Apfel' });
    await post('/diary/meal', { personId, what: 'Birne' });
    await page.goto(`/diary?person=${personId}`);
    let answer = () => {};
    const tapped = new Promise<void>(resolve => { answer = resolve; });
    let asked = 0;
    await page.context().route(/\/diary\?/, async route => {
      if (route.request().method() === 'GET' && asked++ === 0) await tapped;
      await route.continue();
    });
    const row = page.locator('[data-swipe-remove]', { hasText: 'Birne' });
    await swipeLeft(row);
    await expect.poll(() => asked).toBeGreaterThan(0); // the page follows the removal

    await undo(page).tap();
    answer();
    await expect.poll(() => asked).toBeGreaterThan(1); // and then the undo
    await expect(row).toBeVisible();
    await expect(row.locator(':focus')).toHaveCount(1); // the keyboard goes on where the row came back
    await expect(page.locator('.notice--undo')).toHaveCount(0);
  } finally {
    await page.context().unrouteAll({ behavior: 'ignoreErrors' });
    await post('/profile/delete', { id: personId });
  }
});

test('With a mouse there is nothing to swipe', async ({ page }, info) => {
  test.skip(info.project.name !== 'desktop', 'desktop only');
  const { personId, post } = await ownPerson(page, 'Maus');
  try {
    await post('/diary/meal', { personId, what: 'Apfel' });
    await page.goto(`/diary?person=${personId}`);
    await expect(page.locator('.diary-item', { hasText: 'Apfel' })).toBeVisible();
    await expect(page.locator('.swipe-remove__under').first()).toBeHidden();
    expect(await page.locator('.swipe-remove').first().evaluate(el => el.scrollWidth - el.clientWidth)).toBe(0);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});
