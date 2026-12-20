import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Gekocht" on the Today card (feature map, diary row): one tap logs today's dish in the diary of
// its party; the row then says "Im Tagebuch". Fresh household (*.fresh.spec.ts): the diary and the plan
// of the shared demo household are read by other specs. "Today for" is the built-in person alone: other
// fresh specs add people of their own while this one runs, and a dish planned for everyone would wait
// for their diary entries too and keep "Gekocht".
test('Today card: "Gekocht" logs today\'s dish in the diary', async ({ page, context, baseURL }) => {
  await context.addCookies([{ name: 'dao-fuer', value: 'standard', url: baseURL! }]);
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  const gratin = '/recipe/yellow-kartoffelgratin';
  await page.goto(gratin);
  const title = (await page.locator('h1').first().innerText()).trim();
  await page.locator('.section-dock [data-tour="plan"]').click();
  const day = page.locator('form[action="/week/plan"] select[name=day]');
  const today = (await day.locator('option').first().getAttribute('value'))!;
  await day.selectOption(today);
  await page.locator('form[action="/week/plan"] select[name=meal]').selectOption('Dinner');
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());

  await page.goto('/');
  const row = page.getByTestId('today-card').locator('.today-card__row', { has: page.locator(`a[href="${gratin}"]`) });
  const cooked = row.getByTestId('today-cooked');
  await expect(cooked).toHaveText('Gekocht');
  await expectNoHorizontalScroll(page);

  await afterPost(page, () => cooked.click());
  await expect(row.getByTestId('today-logged')).toHaveText('Im Tagebuch');
  await expect(row.getByTestId('today-cooked')).toHaveCount(0);
  // The dish stays reachable: its row, or the photo on top when it has one (redesign R4).
  await expect(page.getByTestId('today-card').locator(`a[href="${gratin}"]:visible`).first()).toBeVisible();
  await expectNoHorizontalScroll(page);

  await row.getByTestId('today-logged').click();
  await expect(page.locator('.diary-item__title', { hasText: title }).first()).toBeVisible();
  expect(errors).toEqual([]);

  // Tidy up: remove the dinner again (the diary entry stays, like a meal a person logged).
  await page.goto(`/week?from=${today}`);
  const meal = page
    .locator('.plan-day', { has: page.locator(`a[href*="day=${today}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${gratin}"]`) });
  await afterPost(page, () => meal.locator('form[action="/week/remove"] button').first().click());
  await expect(meal).toHaveCount(0);
});
