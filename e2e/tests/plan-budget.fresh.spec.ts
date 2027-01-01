import { test, expect, expectNoHorizontalScroll, afterPost, removeMeal } from './fixtures';

// Weekly budget on the week plan (docs/features/budget.md point 7): with a dish planned from
// today, "Budget für die Woche" in the week's "⋯" opens a sheet with one amount field; saving shows the budget under
// the week's shopping, "Kein Budget" removes it again. Runs in the second household of
// scripts/e2e.sh (project "handy-fresh"), so the shared week plan never shows a budget line.

// A red dish: freezer.fresh plans the potato mash for today too, and the vote (vote.fresh)
// never suggests a red one, so no parallel fresh spec puts the same dish on today.
const recipe = '/recipe/red-shakshuka';

test('Week plan: a weekly budget is set, shown and removed', async ({ page }) => {
  // Plan the dish for today's lunch, so the week has shopping from today on.
  await page.goto(recipe);
  await page.locator('.section-dock [data-tour="plan"]').click();
  const day = (await page.locator('form[action="/week/plan"] select[name=day] option').first().getAttribute('value'))!;
  await page.locator('form[action="/week/plan"] select[name=meal]').selectOption('Lunch');
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());

  await page.goto(`/week?from=${day}`);
  const line = page.getByTestId('plan-budget');
  await afterPost(page, async () => {
    await page.locator('.plan-nav').getByRole('button', { name: 'Mehr' }).click();
    await page.locator('#plan-more').getByRole('button', { name: 'Budget für die Woche' }).click();
    const sheet = page.locator('#plan-budget-sheet');
    await expect(sheet).toBeVisible();
    await expectNoHorizontalScroll(page);
    await sheet.getByLabel('Betrag pro Woche').fill('120');
    await sheet.getByRole('button', { name: 'Speichern' }).click();
  });

  await expect(line).toContainText(/Budget 120[.,]00(\sCHF)? pro Woche/);
  await expect(page.locator('#plan-budget-sheet')).toBeHidden();

  // A typo is said plainly and keeps the budget.
  await afterPost(page, async () => {
    await line.getByRole('button', { name: 'Budget ändern' }).click();
    await page.locator('#plan-budget-sheet').getByLabel('Betrag pro Woche').fill('zwanzig');
    await page.locator('#plan-budget-sheet').getByRole('button', { name: 'Speichern' }).click();
  });
  await expect(page.locator('.notice--error')).toContainText('kein Betrag');
  await expect(line).toContainText(/Budget 120[.,]00(\sCHF)? pro Woche/);

  // "Kein Budget" removes it.
  await afterPost(page, async () => {
    await line.getByRole('button', { name: 'Budget ändern' }).click();
    await page.locator('#plan-budget-sheet').getByRole('button', { name: 'Kein Budget' }).click();
  });
  // The box itself stays when a parallel spec has noted a price: then it shows what the week costs.
  await expect(line.filter({ hasText: /120[.,]00/ })).toHaveCount(0);

  // Tidy up: the planned dish goes again.
  const meal = page.locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });
  await afterPost(page, () => removeMeal(meal));
  await expect(meal).toHaveCount(0);
});
