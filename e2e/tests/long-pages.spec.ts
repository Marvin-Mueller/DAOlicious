import { test, expect, afterPost, addDays } from './fixtures';
import { ownPerson } from './diary-person';

// Long pages skip rows far off screen ([data-skip-far], app.css; docs/plans/instant.md, 53h).
// A skipped row only has an estimated height, so this follows a person who scrolls down a long
// diary, opens a recipe and goes back: the same entry must be at the same place, also after a
// reload. And an entry far down can still be deleted with its own button.

const DAYS = 14;

test('Long diary: far days are skipped, back lands on the same entry, deleting works far down', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Lang ${testInfo.project.name} ${testInfo.repeatEachIndex}`);
  try {
    const today = new Date().toISOString().slice(0, 10);
    for (let i = 1; i <= DAYS; i++) {
      const day = addDays(today, -i);
      // Uneven days: an estimate that fits every row would hide a wrong restore.
      for (let meal = 0; meal <= i % 3; meal++) {
        await post('/diary/meal', { personId, recipeId: 'green-haehnchen-reis', at: `${day}T${12 + meal}:00` });
      }
    }

    await page.goto(`/diary?person=${personId}`);
    const days = page.locator('.diary-day', { has: page.locator('.diary-item') }); // today shows even when empty
    await expect(days).toHaveCount(DAYS);
    expect(await days.last().evaluate(el => getComputedStyle(el).contentVisibility)).toBe('auto');

    // Scroll like a person, so every day above the spot was on screen once.
    const meal = days.nth(DAYS - 3).locator('a.diary-item__title').first();
    await expect(async () => {
      await page.evaluate(() => window.scrollBy({ top: 300, behavior: 'instant' }));
      expect(await meal.evaluate(el => el.getBoundingClientRect().top)).toBeLessThan(500);
    }).toPass({ intervals: [50], timeout: 15_000 });
    const top = () => meal.evaluate(el => Math.round(el.getBoundingClientRect().top));
    // Rows near the screen settle to their real height within a frame or two.
    let before = await top();
    await expect.poll(async () => { const last = before; before = await top(); return before - last; }).toBe(0);

    await meal.click();
    await expect(page.locator('h1.recipe__title')).toBeVisible();
    await page.goBack();
    await expect(meal).toBeInViewport();
    await expect.poll(async () => Math.abs(await top() - before)).toBeLessThanOrEqual(2);

    await page.reload();
    await expect.poll(async () => Math.abs(await top() - before)).toBeLessThanOrEqual(2);

    const entries = page.locator('.diary-item');
    const count = await entries.count();
    await afterPost(page, () => days.nth(DAYS - 3).getByRole('button', { name: /Pochiertes Hähnchen/ }).first().click());
    await expect(page.getByText('Eintrag gelöscht.')).toBeVisible();
    await expect(entries).toHaveCount(count - 1);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});
