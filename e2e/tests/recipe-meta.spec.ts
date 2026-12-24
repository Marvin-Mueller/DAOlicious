import { test, expect, expectNoHorizontalScroll } from './fixtures';

// The recipe's meta row and ingredient rows (docs/design/README.md, "Recipe facts", "Ingredient list").
const recipe = '/recipe/yellow-kartoffelgratin';

test('The chip of a marked line opens its reason, the rest of the row ticks it', async ({ page }) => {
  // Other specs add people to the shared household: with one person the substitute stays the same.
  await page.goto(`/for/choose?person=standard&returnUrl=${encodeURIComponent(recipe)}`);
  const row = page.locator('.ingredients__item--adapted').first();
  const tick = row.locator('.check__box');
  const chip = row.getByRole('button', { name: /^Laktosefreie?r? (Sahne|Rahm)\s*, Warum (Sahne|Rahm)\?$/ });
  await expect(page.locator('.ingredients .amount-line__icon')).toHaveCount(0);
  expect((await chip.boundingBox())!.height).toBeGreaterThanOrEqual(44);

  await chip.click();
  const sheet = page.locator('.why-sheet:popover-open');
  await expect(sheet).toBeVisible();
  await expect(sheet).toContainText('Laktose');
  await expect(tick).not.toBeChecked();
  await page.keyboard.press('Escape');
  await expect(sheet).toHaveCount(0);

  await row.locator('.amount-line__qty').click();
  await expect(tick).toBeChecked();
  await row.locator('.amount-line__qty').click();
  await expect(tick).not.toBeChecked();
  await expectNoHorizontalScroll(page);
});

test('The Nutri-Score chip keeps the text that was switched to, without a request', async ({ page }) => {
  await page.goto(`/for/choose?person=standard&returnUrl=${encodeURIComponent(recipe)}`);
  const lines = page.locator('.ingredients__item--adapted');
  await expect(lines).not.toHaveCount(0);
  await page.locator('.adapt__switch').getByText('Original', { exact: true }).click();
  await expect(page).toHaveURL(/\?version=original$/);
  await expect(lines).toHaveCount(0);

  const pages: string[] = [];
  page.on('request', r => { if (new URL(r.url()).pathname === recipe) pages.push(r.url()); });
  await page.locator('.recipe__facts a.nutri-chip').click();
  await expect(page).toHaveURL(/\?version=original#nutrition-heading$/);
  await expect(page.locator('#nutrition-heading')).toBeInViewport();
  await expect(lines).toHaveCount(0);

  await page.locator('.adapt__switch').getByText('Angepasst', { exact: true }).click();
  await expect(lines).not.toHaveCount(0);
  await page.locator('.recipe__facts a.nutri-chip').click();
  await expect(page).toHaveURL(new RegExp(`${recipe}#nutrition-heading$`));
  await expect(lines).not.toHaveCount(0);
  expect(pages).toEqual([]);
});

// The demo recipes have no hard-to-find or homemade line, so the row gets the parts such a line renders.
const find = '<button type="button" class="ingredients__find" data-testid="find-open" aria-label="Was ist das?"></button>';
const homemade = '<a class="ingredients__homemade" href="#">Selbst gemacht</a>';
const longName = 'geröstetes Sesamöl zum Beträufeln und Servieren';

test('A long name keeps the "?" at the row\'s end and the homemade link off the chip', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'narrow rows only');
  await page.setViewportSize({ width: 375, height: 800 });
  await page.goto(`/for/choose?person=standard&returnUrl=${encodeURIComponent(`${recipe}?version=original`)}`);
  const list = page.locator('.ingredients');
  const plain = list.locator('.ingredients__item:not(:has(.ingredients__why))').first();
  const marked = list.locator('.ingredients__item:has(> .ingredients__why)').first();
  for (const [row, extra] of [[plain, find], [marked, find + homemade]] as const) {
    await row.locator('.amount-line__name').evaluate((el, name) => { el.textContent = name; }, longName);
    await row.evaluate((el, html) => el.insertAdjacentHTML('beforeend', html), extra);
    const [rowBox, findBox] = [(await row.boundingBox())!, (await row.getByTestId('find-open').boundingBox())!];
    expect(findBox.x + findBox.width).toBeCloseTo(rowBox.x + rowBox.width, 0);
  }

  // Beside the name, not below it.
  const name = (await plain.locator('.check').boundingBox())!;
  const beside = (await plain.getByTestId('find-open').boundingBox())!;
  expect(beside.x).toBeGreaterThanOrEqual(name.x + name.width);
  expect(beside.y).toBeLessThan(name.y + name.height);

  const pill = (await marked.locator('.ingredients__action').boundingBox())!;
  const link = (await marked.locator('.ingredients__homemade').boundingBox())!;
  expect(link.y).toBeGreaterThanOrEqual(pill.y + pill.height);
  await expectNoHorizontalScroll(page);
});

test('The Nutri-Score chip leads to the nutrition label; a recipe without a score has none', async ({ page }) => {
  await page.goto(recipe);
  const chip = page.locator('.recipe__facts a.nutri-chip');
  await expect(chip).toHaveAccessibleName(/^Nutri-Score [A-E] \(/);
  await chip.click();
  await expect(page).toHaveURL(new RegExp(`${recipe}#nutrition-heading$`));
  await expect(page.locator('.nutri details')).toHaveAttribute('open', '');
  await expect(page.locator('#nutrition-heading')).toBeInViewport();

  await page.goto('/recipe/red-shakshuka');
  await expect(page.locator('.recipe__title')).toBeVisible();
  await expect(page.locator('.nutri-chip')).toHaveCount(0);
});
