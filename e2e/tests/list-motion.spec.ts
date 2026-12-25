import { test, expect, afterPost, savePerson } from './fixtures';
import type { Page } from '@playwright/test';

// js/list-motion.js: a list shows what the person's own form changed in it. Recorded are the
// animations it starts, per row key, so the test needs no timing. Shared pantry, phone run only.

type Played = { key: string; moved: boolean; grew: boolean };
type RecordingWindow = Window & { __played: Played[] };

async function recordRows(page: Page): Promise<void> {
  await page.addInitScript(() => {
    const w = window as unknown as RecordingWindow;
    w.__played = [];
    const animate = Element.prototype.animate;
    Element.prototype.animate = function (this: Element, frames, options) {
      const key = this.getAttribute('data-row-key');
      const what = frames as PropertyIndexedKeyframes;
      if (key !== null) w.__played.push({ key, moved: 'translate' in what, grew: 'scale' in what });
      return animate.call(this, frames, options);
    };
  });
}

const played = (page: Page) => page.evaluate(() => (window as unknown as RecordingWindow).__played);

async function addToPantry(page: Page, name: string): Promise<void> {
  await page.locator('#pantry-add-name').fill(name);
  await afterPost(page, () => page.locator('.shop-add__btn').click());
  await expect(page.getByRole('button', { name: new RegExp(`^${name}`) })).toBeVisible();
}

const usedUp = async (page: Page, name: string) => {
  await page.getByRole('button', { name: new RegExp(`^${name}`) }).click();
  await afterPost(page, () => page.locator('.pantry-sheet:popover-open').getByRole('button', { name: 'Aufgebraucht' }).click());
};

for (const reducedMotion of ['no-preference', 'reduce'] as const) {
  test(`Pantry: a new row shows itself, a load does not (${reducedMotion})`, async ({ page }, info) => {
    test.skip(info.project.name !== 'handy', 'shared pantry state, phone run only');
    await page.emulateMedia({ reducedMotion });
    await recordRows(page);
    const stamp = Date.now();
    const [first, second] = [`Aareis ${stamp}`, `Zzreis ${stamp}`];

    await page.goto('/shopping/pantry');
    await addToPantry(page, second);
    await page.reload();
    await expect(page.getByRole('button', { name: new RegExp(`^${second}`) })).toBeVisible();
    expect(await played(page)).toEqual([]);

    await addToPantry(page, first);
    const rows = await played(page);
    const still = reducedMotion === 'reduce';
    expect(rows.filter(r => r.grew).length > 0).toBe(!still);
    expect(rows.some(r => r.key.toLowerCase().includes(`aareis ${stamp}`) && !r.moved)).toBe(true);
    if (still) expect(rows.every(r => !r.moved && !r.grew)).toBe(true);

    await usedUp(page, first);
    await usedUp(page, second);
  });
}

// The form is on a page of its own: the list it leads back to shows the change against the last visit.
test('Groups: a new group grows on the page its form leads to', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared groups, phone run only');
  await recordRows(page);
  const stamp = Date.now() % 100000;
  const [person, name] = [`Reihe ${stamp}`, `Zzgruppe ${stamp}`];
  // Groups need two people.
  await page.goto('/profile/person/new');
  await page.locator('#name').fill(person);
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile\?saved=1/);

  await page.goto('/profile/groups');
  const add = page.locator('[data-moves="groups"] a[href="/profile/group/new"]');
  await add.click();
  await page.locator('#group-name').fill(name);
  // The default group is the household and has no row here.
  if (await page.locator('#default').isChecked()) await page.locator('label[for="default"]').click();
  await afterPost(page, () => page.locator('.person-form__footer button[type=submit]').click());
  const row = page.locator('[data-moves="groups"] [data-row-key]', { hasText: name });
  await expect(row).toBeVisible();
  const key = await row.getAttribute('data-row-key');
  await expect.poll(() => played(page)).toEqual(expect.arrayContaining([
    { key, moved: false, grew: true },
    { key: 'add', moved: true, grew: false },
  ]));

  await row.getByRole('link').click();
  await afterPost(page, () => page.locator('form[action="/groups/delete"] button').click());
  await expect(add).toBeVisible();
  await expect(row).toHaveCount(0);
  await page.goto('/profile');
  await page.locator('a.row[href^="/profile/person/"]', { hasText: person }).click();
  await page.locator('form[action="/profile/delete"] button').click();
  await expect(page.locator('a.row', { hasText: person })).toHaveCount(0);
});
