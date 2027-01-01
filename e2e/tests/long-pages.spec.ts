import { test, expect, afterPost, addDays, type Page } from './fixtures';
import { ownPerson } from './diary-person';

// Long pages skip rows far off screen ([data-skip-far], css/base/05-lists.css; docs/plans/instant.md, 53h).
// A skipped row only has an estimated height, so these follow a person far down a long diary:
// going back, reloading and deleting keep the entry where it was, two quick deletes both count,
// a tour's spot sits on its element, and each delete button on the line of its entry.

const DAYS = 14;

/** Opens the diary of a person of its own with uneven days: an estimate that fits every row would hide a wrong restore. */
async function withLongDiary(page: Page, name: string, run: (days: ReturnType<Page['locator']>) => Promise<void>) {
  const { personId, post } = await ownPerson(page, name);
  try {
    const today = new Date().toISOString().slice(0, 10);
    for (let i = 1; i <= DAYS; i++) {
      const day = addDays(today, -i);
      for (let meal = 0; meal <= i % 3; meal++) {
        await post('/diary/meal', { personId, recipeId: 'green-haehnchen-reis', at: `${day}T${12 + meal}:00` });
      }
    }
    await page.goto(`/diary?person=${personId}`);
    const days = page.locator('.diary-day', { has: page.locator('.diary-item') }); // today shows even when empty
    await expect(days).toHaveCount(DAYS);
    await run(days);
  } finally {
    await post('/profile/delete', { id: personId });
  }
}

type Row = ReturnType<Page['locator']>;
const topOf = (row: Row) => row.evaluate(el => Math.round(el.getBoundingClientRect().top));

/** Scrolls like a person, so every day above was on screen once, and returns where the row settled. */
async function scrollTo(page: Page, row: Row): Promise<number> {
  await expect(async () => {
    await page.evaluate(() => window.scrollBy({ top: 300, behavior: 'instant' }));
    expect(await topOf(row)).toBeLessThan(500);
  }).toPass({ intervals: [50], timeout: 15_000 });
  // Rows near the screen settle to their real height within a frame or two.
  let at = await topOf(row);
  await expect.poll(async () => { const last = at; at = await topOf(row); return at - last; }).toBe(0);
  return at;
}

/** Playwright's own click may scroll first (e.g. while the page still slides in), which would move the row under test. */
const tapInPlace = (button: Row) => button.evaluate((el: HTMLElement) => el.click());

// "Entfernen" waits in each entry's "⋯" sheet; a script click reaches it there without opening the sheet.
const deleteButtons = (day: Row) => day.getByRole('button', { name: /^Eintrag entfernen: Pochiertes Hähnchen/, includeHidden: true });

test('Long diary: far days are skipped; back, reload and delete keep the entry in place', async ({ page }, testInfo) => {
  await withLongDiary(page, `Lang ${testInfo.project.name} ${testInfo.repeatEachIndex}`, async days => {
    expect(await days.last().evaluate(el => getComputedStyle(el).contentVisibility)).toBe('auto');

    const day = days.nth(DAYS - 4); // three meals: still there after two deletes
    const meal = day.locator('a.diary-item__title').first();
    // People other specs add meanwhile wrap the row of people above: that much the rows below may move.
    const people = () => page.locator('.diary__people').evaluate(el => Math.round(el.getBoundingClientRect().height));
    const before = await scrollTo(page, meal) - await people();
    const inPlace = () => expect.poll(async () => Math.abs(await topOf(meal) - await people() - before)).toBeLessThanOrEqual(2);

    await meal.click();
    await expect(page.locator('h1.recipe__title')).toBeVisible();
    await page.goBack();
    await expect(meal).toBeInViewport();
    await inPlace();

    // Blazor's patch drops the kept heights: they must be back before the page scrolls.
    const entries = page.locator('.diary-item');
    const count = await entries.count();
    await afterPost(page, () => tapInPlace(deleteButtons(day).last()));
    await expect(entries).toHaveCount(count - 1);
    await inPlace();

    await page.reload();
    await inPlace();
    await afterPost(page, () => tapInPlace(deleteButtons(day).last()));
    await expect(entries).toHaveCount(count - 2);
    await expect(page.locator('.notice--undo')).toBeVisible();
    await inPlace();
  });
});

test('Long diary: two quick deletes both count, a double tap only once', async ({ page }, testInfo) => {
  await withLongDiary(page, `Flink ${testInfo.project.name} ${testInfo.repeatEachIndex}`, async days => {
    let posts = 0;
    page.on('request', r => { if (r.method() === 'POST' && r.url().endsWith('/diary/delete')) posts++; });
    // The answer comes late, not the request: routes do not see what the service worker fetches.
    await page.evaluate(() => {
      const send = window.fetch;
      window.fetch = async (...args) => {
        const answer = await send(...args);
        await new Promise(resolve => setTimeout(resolve, 1200));
        return answer;
      };
    });
    const entries = page.locator('.diary-item');
    const count = await entries.count();
    const first = deleteButtons(days.nth(0)).first();
    await tapInPlace(first);
    await tapInPlace(first);
    await expect.poll(() => posts).toBe(1);
    await tapInPlace(deleteButtons(days.nth(1)).first());
    await expect(entries).toHaveCount(count - 2);
    expect(posts).toBe(2);
  });
});

test('A tour points at an element far down although the rows above grow on the way', async ({ page }, testInfo) => {
  await withLongDiary(page, `Rundgang ${testInfo.project.name} ${testInfo.repeatEachIndex}`, async days => {
    await page.goto(`${page.url()}&tour=tagebuch`);
    await expect(page.locator('.tour-tip')).toBeVisible();
    // No tour has a step this far down yet: lend the next step's name to a far entry.
    await page.evaluate(() => document.querySelectorAll('[data-tour="diary-add"]').forEach(el => el.removeAttribute('data-tour')));
    const far = days.nth(DAYS - 2).locator('.diary-item').first();
    await far.evaluate(el => el.setAttribute('data-tour', 'diary-add'));
    await page.locator('.tour-tip .btn--primary').click();

    await expect(far).toBeInViewport();
    const spot = page.locator('.tour-spot');
    await expect.poll(async () => Math.abs(await topOf(spot) + 6 - await topOf(far))).toBeLessThanOrEqual(2);
  });
});

test('Diary: the "⋯" stays on the line of its entry, at the right', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Zeile ${testInfo.project.name} ${testInfo.repeatEachIndex}`);
  try {
    const day = addDays(new Date().toISOString().slice(0, 10), -1);
    // With and without the energy column between the title and the button.
    await post('/diary/meal', { personId, recipeId: 'green-haehnchen-reis', at: `${day}T12:00` });
    await post('/diary/symptoms', { personId, at: `${day}T18:00`, complaint: 'Headache', strength: '2' });
    await page.goto(`/diary?person=${personId}`);
    const entries = page.locator('.diary-item');
    await expect(entries).toHaveCount(2);
    for (const entry of await entries.all()) {
      const [row, title, button] = await Promise.all(
        [entry, entry.locator('.diary-item__title'), entry.getByRole('button', { name: /^Mehr zu / })].map(async part => (await part.boundingBox())!));
      expect(button.x).toBeGreaterThanOrEqual(title.x + title.width);
      expect(Math.abs(row.x + row.width - (button.x + button.width))).toBeLessThanOrEqual(24);
      expect(button.y).toBeLessThan(title.y + title.height);
    }
  } finally {
    await post('/profile/delete', { id: personId });
  }
});
