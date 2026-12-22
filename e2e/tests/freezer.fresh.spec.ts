import { test, expect, expectNoHorizontalScroll, afterPost, addDays, removeMeal, openMealMenu } from './fixtures';
import type { Page } from '@playwright/test';

// What is in the freezer: a batch cooked today puts its freezer portion into
// "At home", "+" on tomorrow offers the frozen dish first, the "Today" card says to thaw it in
// the fridge tonight, and "Taken out" takes it out again.
// Runs in the second household of scripts/e2e.sh (project "handy-fresh"), so the pantry and
// the week plan are not shared with pantry.spec.ts or the meal-prep specs; it tidies up.

const recipe = '/recipe/yellow-kartoffelstock';
const title = 'Kartoffelstock mit Sahne';

// plan-occasion.fresh plans the same dish for today's dinner in parallel: today ours is breakfast.
const mealOn = (page: Page, day: string, slot?: string) => {
  const meals = page
    .locator('.plan-day', { has: page.locator(`a[href*="day=${day}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });
  return slot ? meals.filter({ has: page.locator('.plan-meal__slot', { hasText: slot }) }) : meals;
};

test('Freezer: a batch goes in, tomorrow is planned from it and takes it out', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  // Today's breakfast, cooked with one portion more for the freezer.
  await page.goto(recipe);
  await page.locator('.section-dock [data-tour="plan"]').click();
  const day = page.locator('form[action="/week/plan"] select[name=day]');
  const today = (await day.locator('option').first().getAttribute('value'))!;
  await day.selectOption(today);
  await page.locator('form[action="/week/plan"] select[name=meal]').selectOption('Breakfast');
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());

  await page.goto(`/week?from=${today}`);
  await openMealMenu(mealOn(page, today, 'Frühstück'));
  await mealOn(page, today, 'Frühstück').locator('[data-tour=plan-meal-prep]').click();
  const sheet = mealOn(page, today, 'Frühstück').locator('form[action="/week/prep"]');
  await sheet.locator('[data-step="1"]').click();
  await expect(sheet.locator('input[name=einfrieren]')).toHaveValue('1');
  await afterPost(page, () => sheet.locator('button[type=submit]').click());

  // After cooking: one tap puts the portion in; the button goes, the row is at home.
  await openMealMenu(mealOn(page, today, 'Frühstück'));
  const putIn = mealOn(page, today, 'Frühstück').getByRole('button', { name: /1 Portion in den Tiefkühler/ });
  await expect(putIn).toBeVisible();
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => putIn.click());
  await openMealMenu(mealOn(page, today, 'Frühstück'));
  await expect(mealOn(page, today, 'Frühstück').getByRole('button', { name: /in den Tiefkühler/ })).toHaveCount(0);
  await expect(mealOn(page, today, 'Frühstück').getByRole('link', { name: 'Im Tiefkühler unter „Zu Hause“.' })).toBeVisible();

  await page.goto('/shopping/pantry');
  const row = page.getByRole('button', { name: `${title}: Menge, geöffnet, aufgebraucht` });
  await expect(row).toContainText('1 Portion');
  await expect(row).toContainText('eingefroren heute');

  // "+" on tomorrow: the frozen dish comes first in the picker.
  // Tomorrow's week: on a Sunday that is the next one.
  const tomorrow = addDays(today, 1);
  await page.goto(`/week?from=${tomorrow}`);
  await page.locator(`.plan-day__plus[popovertarget="plan-add-${tomorrow}"]`).click();
  await page.locator(`.plan-day__add[href*="day=${tomorrow}"]`).click();
  const pick = page.getByRole('region', { name: 'Im Tiefkühler' });
  await expect(pick).toContainText(title);
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => pick.getByRole('button', { name: `${title} aus dem Tiefkühler planen` }).click());

  // Planned from the freezer: nothing to cook, and "Taken out" from the evening before.
  await expect(page).toHaveURL(/\/week/);
  const frozen = mealOn(page, tomorrow);
  await expect(frozen).toContainText('Aus dem Tiefkühler: Nichts zu kochen oder einzukaufen.');

  // The "Today" card says to thaw it in the fridge tonight (histamine-sensitive party), until it is taken out.
  await page.goto('/');
  const thaw = page.getByTestId('today-thaw');
  await expect(thaw).toHaveText(`Für morgen: ${title} heute Abend im Kühlschrank auftauen lassen, nicht bei Zimmertemperatur.`);
  await expectNoHorizontalScroll(page);
  await page.goto(`/week?from=${tomorrow}`);
  await openMealMenu(frozen);
  await afterPost(page, () => frozen.getByRole('button', { name: `${title}: aus dem Tiefkühler genommen` }).click());
  await expect(mealOn(page, tomorrow)).toContainText('Herausgenommen: Im Kühlschrank auftauen lassen');

  await page.goto('/shopping/pantry');
  await expect(page.getByRole('button', { name: `${title}: Menge, geöffnet, aufgebraucht` })).toHaveCount(0);
  await page.goto('/');
  await expect(page.getByTestId('today-thaw')).toHaveCount(0);

  // Tidy up: remove both meals.
  for (const d of [today, tomorrow]) {
    await page.goto(`/week?from=${d}`);
    await afterPost(page, () => removeMeal(mealOn(page, d, d === today ? 'Frühstück' : undefined)));
  }

  expect(errors).toEqual([]);
});
