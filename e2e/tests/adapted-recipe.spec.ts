import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Original · Angepasst" on a Yellow recipe (ADR 0034, wish 15b): the adapted view is the
// default, the substitute stands in the ingredient line and next to the original in the
// steps; "Original" shows the recipe as written and keeps the switch in view.

const recipe = '/recipe/yellow-kartoffelgratin';

test('The switch toggles between the adapted and the original recipe', async ({ page, hasTouch }) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const errors: string[] = [];
  page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto(recipe);
  const toggle = page.getByRole('navigation', { name: 'Fassung' });
  const original = toggle.getByRole('link', { name: 'Original' });
  const adapted = toggle.getByRole('link', { name: 'Angepasst' });
  await expect(adapted).toHaveAttribute('aria-current', 'page');
  await expect(page.locator('.adapt__summary')).toContainText('1 Zutat ersetzt');
  const marks = page.locator('.ingredients mark.adapted');
  // Swiss German shows the cream as "Rahm" (ADR 0008): either name is right.
  await expect(marks).toHaveText([/Laktosefreie Sahne|Laktosefreier Rahm/]);
  await expect(page.locator('.ingredients .adapted__was')).toHaveText(/statt (Sahne|Rahm)/);
  await expect(page.locator('.steps mark.adapted').first()).toContainText(/Laktosefreie Sahne|Laktosefreier Rahm/);
  await expectNoHorizontalScroll(page);

  await tap(original);
  await expect(page).toHaveURL(/fassung=original/);
  await expect(original).toHaveAttribute('aria-current', 'page');
  await expect(page.locator('mark.adapted')).toHaveCount(0);
  await expect(page.locator('.adapt__summary')).toHaveCount(0);
  await expect(toggle).toBeInViewport();

  await tap(adapted);
  await expect(page).not.toHaveURL(/fassung=/);
  await expect(marks).toHaveCount(1);
  expect(errors).toEqual([]);
});

test('Green and Red recipes have no switch', async ({ page }) => {
  await page.goto('/recipe/green-haehnchen-reis');
  await expect(page.locator('[data-tour="recipe-adapt"]')).toHaveCount(0);
  await page.goto('/recipe/red-shakshuka');
  await expect(page.locator('[data-tour="recipe-adapt"]')).toHaveCount(0);
});
