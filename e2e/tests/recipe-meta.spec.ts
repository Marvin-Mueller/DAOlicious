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
