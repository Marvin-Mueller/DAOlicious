import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';
import type { Page } from '@playwright/test';

// Homemade ingredients (ADR 0073, docs/plans/base-recipes-fit.md stage c): on an own recipe,
// "⋯" → "Selbst gemacht für …" sets what it stands for, the job rates the household's recipes,
// and the same sheet takes the link back. Fresh household with an ingredient no demo recipe
// uses, so no verdict another spec reads changes.
const recipe = '/recipe/green-haehnchen-reis';

async function openSheet(page: Page) {
  await page.locator('.more-btn').first().click();
  await page.getByTestId('homemade-open').click();
  const sheet = page.locator('#homemade-sheet');
  await expect(sheet).toBeVisible();
  return sheet;
}

async function waitUntilRated(page: Page) {
  // The page re-renders in place while the job runs; the line goes once it is done.
  await expect(page.getByTestId('homemade-busy')).toHaveCount(0, { timeout: 45_000 });
}

test('Recipe: use an own recipe as homemade and take it back', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  test.setTimeout(120_000);
  const ingredient = `Hausbrühe ${Date.now() % 100000}`;

  await page.goto(recipe);
  let sheet = await openSheet(page);
  await expect(sheet).toContainText('zählt bei euch, was in diesem Rezept steckt');
  await sheet.locator('input[name=other]').fill(ingredient);
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => sheet.getByRole('button', { name: 'Als selbst gemacht nutzen' }).click());
  await expect(sheet).toBeHidden();
  // While the job runs, the busy line waits for an open sheet instead of reloading under it.
  if (await page.getByTestId('homemade-busy').count() > 0) {
    sheet = await openSheet(page);
    await page.waitForTimeout(3_500);
    await expect(sheet).toBeVisible();
    await sheet.getByRole('button', { name: 'Fertig' }).click();
  }
  await waitUntilRated(page);

  try {
    sheet = await openSheet(page);
    const links = sheet.getByTestId('homemade-links');
    await expect(links).toContainText(ingredient);
  } finally {
    await page.goto(recipe);
    sheet = await openSheet(page);
    const row = sheet.getByTestId('homemade-links').locator('li', { hasText: ingredient });
    if (await row.count() > 0) {
      await afterPost(page, () => row.getByRole('button', { name: 'Nicht mehr selbst gemacht' }).click());
      await waitUntilRated(page);
    }
  }

  sheet = await openSheet(page);
  await expect(sheet.getByTestId('homemade-links')).toHaveCount(0);
});
