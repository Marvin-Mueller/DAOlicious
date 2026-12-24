import { test, expect, expectNoHorizontalScroll, afterPost, openSavedRecipe, fillRows } from './fixtures';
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

test('Recipe: use an own recipe as homemade and take it back', { tag: '@ingest' }, async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  test.setTimeout(120_000);
  const ingredient = `Hausbrühe ${Date.now() % 100000}`;

  await page.goto(recipe);
  let sheet = await openSheet(page);
  await expect(sheet).toContainText('zählt dann, was in diesem steckt');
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
  // Only its own ingredient: a first try that died half-way leaves its link behind for the retry.
  await expect(sheet.getByTestId('homemade-links').locator('li', { hasText: ingredient })).toHaveCount(0);
});

async function saveOwn(page: Page, title: string, ingredients: string) {
  await page.goto('/import');
  await page.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type="submit"]').click();
  await expect(page).toHaveURL(/\/import\/draft\//);
  await page.locator('input[name="Form.Title"]').fill(title);
  await fillRows(page, 'Ingredient', ingredients);
  await fillRows(page, 'Step', 'Alles verrühren.');
  await page.locator('button[name="Form.Action"][value="save"]').click();
  await openSavedRecipe(page, title, 30_000);
  return new URL(page.url()).pathname;
}

async function trash(page: Page, path: string) {
  await page.goto(path);
  await page.locator('.more-btn').first().click();
  await afterPost(page, () => page.locator('#recipe-more form[action="/recipes/delete"] button').click());
}

// Stage c2: the own recipe is offered where the bought ingredient does not fit. Both recipes are
// the test's own and quark is in no demo recipe, so nothing another spec reads changes.
test('Substitute sheet: the own recipe stands in for the ingredient from now on', { tag: '@ingest' }, async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  test.setTimeout(180_000);
  const n = Date.now() % 100000;
  const own = await saveOwn(page, `Haus${n} Quark`, '100 g Reis\n1 l Wasser');
  const host = await saveOwn(page, `Auflauf ${n}`, '200 g Quark\n100 g Reis');

  try {
    const line = page.locator('.ingredients__item', { hasText: 'Quark' });
    await line.locator('.ingredients__why').click();
    const why = page.locator('.why-sheet:popover-open');
    await why.locator('.why__head button').click();
    const offer = page.locator('.swap-sheet:popover-open').getByTestId('homemade-swap');
    await expect(offer).toContainText(`Haus${n} Quark`);
    await expect(offer).toContainText('Passt');
    await expectNoHorizontalScroll(page);
    await afterPost(page, () => offer.getByRole('button', { name: 'Bei uns immer selbst gemacht' }).click());

    // Still on the recipe being read; once rated, the line leads to the own recipe without a warning.
    await expect(page).toHaveURL(new RegExp(`${host}$`));
    await waitUntilRated(page);
    await expect(line.getByTestId('homemade-line')).toHaveText(`Selbst gemacht: Haus${n} Quark`);
    await expect(line.locator('.ingredients__why')).toHaveCount(0);
    await expect(page.locator('.verdict-panel__label')).toHaveText('Passt');
  } finally {
    await trash(page, own);
    await trash(page, host);
  }
});

// With several problems inside, the line of the homemade ingredient names each and opens its reason.
test('Ingredient line: every problem the own recipe brings along opens its reason', { tag: '@ingest' }, async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  test.setTimeout(180_000);
  const n = Date.now() % 100000;
  const own = await saveOwn(page, `Topf${n} Quark`, '500 g Reis\n200 g Tomaten\n200 ml Rahm\n1 l Wasser\n100 ml Rahm\n50 g Quark');
  const host = await saveOwn(page, `Gratin ${n}`, '200 g Quark\n100 g Reis');

  try {
    await page.goto(own);
    const sheet = await openSheet(page);
    await sheet.locator('input[name=other]').fill('Quark');
    await afterPost(page, () => sheet.getByRole('button', { name: 'Als selbst gemacht nutzen' }).click());
    await waitUntilRated(page);

    await page.goto(host);
    const line = page.locator('.ingredients__item', { hasText: 'Quark' });
    const chips = line.locator('button.ingredients__why');
    // Cream is listed twice and still has one chip: two of the same name could not be told apart.
    // The quark it is started with is bought there and no reason to drop the link here.
    await expect(chips).toHaveCount(3);
    await expectNoHorizontalScroll(page);
    for (const name of ['Tomate', 'Rahm', 'Quark']) {
      await chips.filter({ hasText: name }).click();
      const why = page.locator('.why-sheet:popover-open');
      await expect(why.locator('.why__head')).toContainText(name);
      await expect(why.getByTestId('why-via')).toContainText(`Topf${n} Quark`);
      await page.keyboard.press('Escape');
      await expect(why).toHaveCount(0);
    }
    // The substitute for that quark belongs into the own recipe, so this line keeps its text.
    await expect(line.getByTestId('homemade-line')).toHaveText(`Selbst gemacht: Topf${n} Quark`);
    await expect(line).not.toHaveClass(/ingredients__item--adapted/);

    await page.goto(`${host}/cook`);
    await expect(page.locator('.cook-step__watch li').filter({ hasText: 'Rahm' })).toHaveCount(1);
  } finally {
    await trash(page, own);
    await trash(page, host);
  }
});
