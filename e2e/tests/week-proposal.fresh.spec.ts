import { afterPost, expect, expectNoHorizontalScroll, removeMeal, test } from './fixtures';

// The finished week on the day before the usual shopping (docs/features/week-fill.md). A household
// of its own (scripts/e2e.sh) that always shops on tomorrow's weekday.
test.use({ baseURL: process.env.E2E_TRIP_URL ?? 'http://localhost:5244' });

test('Before the shopping day the finished week is proposed and planned with one tap', async ({ page }) => {
  await page.goto('/');
  const proposal = page.getByTestId('week-proposal');
  await expect(proposal).toBeVisible();
  await expect(page.locator('.week-proposal-head__week')).toBeVisible();
  const titles = (await proposal.locator('.week-proposal__title').allTextContents()).map(t => t.trim());
  expect(titles.length).toBeGreaterThan(1);
  await expectNoHorizontalScroll(page);

  await afterPost(page, () => proposal.getByRole('button', { name: 'Übernehmen' }).click());

  await expect(page).toHaveURL(/\/week\?from=/);
  const meals = page.locator('.plan-meal');
  await expect(meals.locator('.plan-meal__title')).toHaveText(titles);
  await expect(proposal).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  // Tidy up: without the dishes the proposal is back, on the week's own page too.
  for (let left = titles.length; left > 0; left--) {
    await afterPost(page, () => removeMeal(meals.last()));
    await expect(meals).toHaveCount(left - 1);
  }
  await page.reload();
  await expect(proposal).toBeVisible();
});
