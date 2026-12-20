import { test, expect, expectNoHorizontalScroll, afterPost, afterInstant, savePerson, addDays } from './fixtures';

// "Surprise me" on the week plan (docs/features/surprise-me.md): hidden while no dish has stars from
// everyone of the party; after one person (the whole party) gives a dish 5 stars, the button
// plans that dish, says so, and hides again because nothing liked is left. Fresh household
// (project "handy-fresh"), so the shared demo plan and "Today for" stay as they are.

// Not linked by other fresh specs: they run in parallel and would see it on the today card.
const recipe = 'yellow-pasta-cremefraiche';

test('Week plan: "Überrasch mich" plans only dishes everyone liked', async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  const name = `Überrascht ${Date.now() % 100000}`;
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

    // Tomorrow's week: today's dinner may be planned by other fresh specs, and on a Sunday
    // nothing else of this week is left to fill.
    await page.goto('/week');
    const today = new URL((await page.locator('.plan-day--today .plan-day__add').getAttribute('href'))!, page.url()).searchParams.get('day')!;
    const week = `/week?from=${addDays(today, 1)}`;
    await page.goto(week);
    const fill = page.locator('form.plan-fill');
    await expect(fill).toBeVisible();
    await expect(fill.getByRole('button', { name: 'Überrasch mich' })).toHaveCount(0);

    await page.goto(`/recipe/${recipe}`);
    await page.locator('#vertragen .tried__summary').click(); // "Wie war's?" is a fold
    const stars = page.locator(`form.star-row:has(input[name=personId][value="${id}"])`);
    await stars.scrollIntoViewIfNeeded();
    await afterInstant(page, () => stars.getByRole('button', { name: `5 von 5 Sternen für ${name}` }).click());
    await expect(stars.getByRole('button', { name: `5 von 5 Sternen für ${name}` })).toHaveAttribute('aria-pressed', 'true');

    await page.goto(week);
    const surprise = page.locator('form.plan-fill').getByRole('button', { name: 'Überrasch mich' });
    await expect(surprise).toBeVisible();
    await expect(page.locator('.plan-fill__surprise')).toContainText('Nur Gerichte, denen alle 4 oder 5 Sterne gegeben haben');
    await expectNoHorizontalScroll(page);

    await afterPost(page, () => surprise.click());
    await expect(page).toHaveURL(/mode=geschmeckt/);
    await expect(page.getByText('1 Gericht eingeplant, das allen geschmeckt hat.')).toBeVisible();
    await expect(page.locator(`a[href^="/recipe/${recipe}"]`).first()).toBeVisible();
    // Nothing liked is left for this week, so the button is gone; "Woche füllen" stays for the rest.
    await expect(page.locator('form.plan-fill').getByRole('button', { name: 'Überrasch mich' })).toHaveCount(0);

    // Tidy up: the planned dish goes again, so other fresh specs see an untouched today card.
    const meal = page.locator('.plan-meal', { has: page.locator(`a[href^="/recipe/${recipe}"]`) });
    await afterPost(page, () => meal.locator('form[action="/week/remove"] button').first().click());
    await expect(meal).toHaveCount(0);
    expect(errors).toEqual([]);
  } finally {
    await context.clearCookies({ name: 'dao-fuer' });
  }
});
