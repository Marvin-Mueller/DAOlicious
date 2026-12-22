import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Cooking course paths (docs/features/course-paths.md): help lists "Kochkurse", the path shows its steps
// with the household's own recipes, and a "Wie war's?" answer on a recipe of a cook step marks
// that step as cooked for the person. Fresh household, so the shared demo answers stay as they are.
test('Cooking course: open it from help, answer on a dish, the step counts as cooked', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  await page.goto('/help#kochkurse'); // a link into a folded group opens it
  await page.locator('#kochkurse + ul.list a.row', { hasText: 'Histaminarm kochen' }).click();
  await expect(page).toHaveURL(/\/knowledge\/course\/histamine-basics\?returnUrl=/);
  await expect(page.locator('h1')).toHaveText('Histaminarm kochen: die Grundlagen');
  await expect(page.locator('[data-path-step]')).toHaveCount(5);
  await expect(page.locator('[data-path-step="1"] a.row')).toContainText('Was ist DAO?');
  const step = page.locator('[data-path-step="2"]');
  await expect(step.locator('a.row').first()).toBeVisible();
  await expect(step.locator('[data-path-answer]')).toHaveCount(0);
  await expect(page.locator('[data-path-progress]')).toContainText('0 von 3 gekocht');
  await expectNoHorizontalScroll(page);

  // Answer "Wie war's?" on the step's first dish for the first person of the party.
  const href = await step.locator('a.row').first().getAttribute('href');
  await page.goto(href!);
  await page.locator('#vertragen .fold__summary').click(); // "Wie war's?" is folded on the recipe page
  const quick = page.locator('#vertragen form.tried__quick').first();
  await afterPost(page, () => quick.getByRole('button', { name: 'Ja' }).click());
  await expect(page.locator('#vertragen .tried__row').first()).toContainText('Vertragen');

  await page.goto('/knowledge/course/histamine-basics');
  await expect(page.locator('[data-path-step="2"] [data-path-answer]').first()).toContainText('gekocht am');
  await expect(page.locator('[data-path-progress]')).toContainText(/[1-3] von 3 gekocht/);
  await expectNoHorizontalScroll(page);

  await page.locator('a.back-link').click();
  await expect(page).toHaveURL(/\/help/);
});
