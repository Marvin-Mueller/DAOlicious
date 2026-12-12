import { test, expect, expectNoHorizontalScroll , savePerson, openPersonSheet } from './fixtures';

// Kids can help (docs/plans/kids.md point 5, wish 26b stage 4): the ingest tags the safe steps of
// recipes that need no knife, heat or raw meat at all; the cooking mode shows "Kinder können
// mithelfen" on them only when a child is in today's party. The demo recipes all use the oven,
// the stove or a knife, so none of their steps is tagged; a cold own recipe (muesli) is.
// Fresh household, so the shared demo people stay as they are.
test('Cooking mode: a child in the party sees the steps kids can help with', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  // A cold own recipe: wash, stir, spread.
  await page.goto('/import');
  await page.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type="submit"]').click();
  await expect(page).toHaveURL(/\/import\/entwurf\//);
  const title = `Bircher ${Date.now() % 100000}`;
  await page.locator('input[name="Form.Title"]').fill(title);
  await page.locator('textarea[name="Form.Ingredients"]').fill('100 g Haferflocken\n150 g Joghurt\n100 g Beeren');
  await page.locator('textarea[name="Form.Steps"]').fill(
    'Die Beeren waschen.\nJoghurt und Haferflocken verrühren.\nDie Beeren darüber verteilen.');
  await page.locator('button[name="Form.Action"][value="save"]').click();
  await expect(page).toHaveURL(/\/recipe\/[^/]+$/, { timeout: 20_000 });
  const cook = `${new URL(page.url()).pathname}/kochen`;

  // Adults only: no tag anywhere.
  await page.goto(cook);
  await expect(page.locator('[data-kids-help]')).toHaveCount(0);

  // A unique name, so a retry does not find the person of the first try.
  const name = `Kind ${Date.now() % 100000}`;
  await page.goto('/profile/person/neu');
  const form = page.locator('form[action="/profile/speichern"]');
  await form.locator('input[name=name]').fill(name);
  await form.locator('input[name=household]').uncheck({ force: true });
  await openPersonSheet(page, 'portion');
  await form.locator('select[name=ageGroup]').selectOption('School');
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile(\?|$)/);
  await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
  const id = page.url().split('/').pop()!;

  // "Today for" the household plus the child, then cook the muesli.
  await page.goto(`/fuer/waehlen?person=${id}&returnUrl=${encodeURIComponent(cook)}`);
  await expect(page).toHaveURL(/\/kochen/);
  const tagged = page.locator('[data-step]').filter({ has: page.locator('[data-kids-help]') });
  await expect(tagged.first()).toContainText('waschen');
  await expect(tagged.first().locator('.step-tag')).toHaveText('Kinder können mithelfen');
  await expect(tagged.first()).toContainText('entscheidest du');
  await expectNoHorizontalScroll(page);

  // A recipe with an oven and a knife step gets no tag at all, not even on its mixing step.
  await page.goto('/recipe/yellow-kartoffelgratin/kochen');
  await expect(page.locator('[data-step]').first()).toBeVisible();
  await expect(page.locator('[data-kids-help]')).toHaveCount(0);
});
