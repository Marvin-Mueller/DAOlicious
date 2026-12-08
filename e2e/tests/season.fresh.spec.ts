import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Wish 19b (ADR 0039): "in season" marks. scripts/e2e.sh fixes the month to July
// (Daolicious__SeasonMonth=7), when Swiss potatoes are fresh; chicken and rice has no
// seasonal main ingredient and stays neutral. Fresh household (*.fresh.spec.ts): the shared
// demo household changes "Today for" in other specs, which can hide the gratin.
test('In season: the list row, the ingredient line and the hint show the leaf', async ({ page }) => {
  await page.goto('/');
  const gratin = page.locator('a.row', { hasText: 'Kartoffelgratin mit Sahne' });
  await expect(gratin.locator('.row__season')).toHaveText('Saison');
  const chicken = page.locator('a.row', { hasText: 'Pochiertes Hähnchen mit Basmatireis' });
  await expect(chicken).toBeVisible();
  await expect(chicken.locator('.row__season')).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  await gratin.click();
  await expect(page).toHaveURL(/\/recipe\/yellow-kartoffelgratin/);
  const potatoes = page.locator('.ingredients__item', { hasText: /g Kartoffeln/ });
  await expect(potatoes.locator('.ingredients__season')).toHaveText('Gerade Saison');
  await expect(page.locator('.ingredients__item', { hasText: 'Sahne' }).locator('.ingredients__season')).toHaveCount(0);
  await expect(page.locator('.season-hint')).toHaveText('Gerade Saison in der Schweiz');
  await expectNoHorizontalScroll(page);

  await page.goto('/recipe/green-haehnchen-reis');
  await expect(page.locator('.season-hint')).toHaveCount(0);
});

test('Help explains what "in season" means', async ({ page }) => {
  await page.goto('/hilfe');
  await expect(page.getByText('Was heisst „Saison“?')).toBeVisible();
});
