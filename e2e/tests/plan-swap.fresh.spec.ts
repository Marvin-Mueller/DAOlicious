import { test, expect, expectNoHorizontalScroll, afterPost, afterInstant, savePerson, addDays, removeMeal, openExtra, openMealMenu } from './fixtures';
import type { Page } from '@playwright/test';
import { recordRows, played } from './list-motion-pantry';

// One button fills the week, and any dish can be exchanged (docs/features/week-fill.md). Fresh
// household (project "handy-fresh"), so the shared demo plan and "Today for" stay as they are.

// Not linked by other fresh specs: they run in parallel and would see it on the today card.
const recipe = 'yellow-pasta-cremefraiche';

/** Removes the week's dishes from the end until only so many are left. */
async function clearAfter(page: Page, keep: number): Promise<void> {
  for (let left = await page.locator('.plan-meal').count(); left > keep; left--) {
    await afterPost(page, () => removeMeal(page.locator('.plan-meal').last()));
    await expect(page.locator('.plan-meal')).toHaveCount(left - 1);
  }
}

test('Week plan: a favourite comes first, a swipe brings another dish, one tap takes it back', { tag: '@ingest' }, async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  await recordRows(page);
  const name = `Woche ${Date.now() % 100000}`;
  await page.goto('/profile/person/new');
  const form = page.locator('form[action="/profile/save"]');
  await form.locator('input[name=name]').fill(name);
  await form.locator('input[name=household]').uncheck({ force: true });
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile(\?|$)/);
  await page.goto('/profile');
  await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
  const id = decodeURIComponent(page.url().split('/').pop()!);

  try {
    // "Today for" is only this person (the choice lives in a cookie, like a tap on the chip).
    await context.addCookies([{ name: 'dao-fuer', value: id, url: baseURL! }]);

    // The week after next: other fresh specs plan in this one and the next.
    await page.goto('/week');
    const today = new URL((await page.locator('.plan-day--today .plan-day__add').getAttribute('href'))!, page.url()).searchParams.get('day')!;
    const week = `/week?from=${addDays(today, 14)}`;

    await page.goto(`/recipe/${recipe}`);
    await openExtra(page, '#vertragen');
    const stars = page.locator(`form.star-row:has(input[name=personId][value="${id}"])`);
    await stars.scrollIntoViewIfNeeded();
    await afterInstant(page, () => stars.getByRole('button', { name: `5 von 5 Sternen für ${name}` }).click());

    // A yellow dish comes only because everyone liked it, and it takes the first evening.
    await page.goto(week);
    await expect(page.locator('form.plan-fill button')).toHaveCount(1);
    await afterPost(page, () => page.locator('form.plan-fill button').click());
    const first = page.locator('.plan-meal').first();
    await expect(first.locator(`a[href^="/recipe/${recipe}"]`)).toBeVisible();
    const title = (await first.locator('.plan-meal__title').textContent())!.trim();

    // The demo household has few dinners: the rest of the week makes room for others.
    await clearAfter(page, 1);

    // Swiped to the right another dish comes, and one tap takes it back.
    await page.reload();
    expect(await played(page)).toEqual([]);
    const row = page.locator('[data-swipe-swap]').first();
    await afterPost(page, () => row.evaluate(el => {
      const at = (x: number) => [new Touch({ identifier: 1, target: el, clientX: x, clientY: 200 })];
      el.dispatchEvent(new TouchEvent('touchstart', { bubbles: true, touches: at(40), changedTouches: at(40) }));
      el.dispatchEvent(new TouchEvent('touchend', { bubbles: true, touches: [], changedTouches: at(220) }));
      el.scrollLeft = -el.scrollWidth;
    }));
    const said = page.locator('.plan-swapped');
    await expect(said).toContainText(`Statt ${title}`);
    await expect(first.locator('.plan-meal__title')).not.toHaveText(title);
    // The other dish comes in as a new row (js/list-motion.js).
    await expect.poll(async () => (await played(page)).filter(r => r.grew)).toHaveLength(1);
    await expectNoHorizontalScroll(page);
    await afterPost(page, () => said.getByRole('button', { name: 'Rückgängig' }).click());
    await expect(first.locator('.plan-meal__title')).toHaveText(title);

    // The same without a swipe, through the dish's sheet.
    await openMealMenu(first);
    await afterPost(page, () => page.getByRole('button', { name: `Anderes Gericht statt ${title}` }).click());
    await expect(said).toContainText(`Statt ${title}`);

    // Tidy up: the week is empty again.
    await clearAfter(page, 0);
  } finally {
    await context.clearCookies({ name: 'dao-fuer' });
  }
});
