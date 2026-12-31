import { test, expect, expectNoHorizontalScroll } from './fixtures';

// The cooking mode in pictures (docs/features/cooking-mode.md): a drawing per step, amounts in the sentence,
// and a list only where no sentence has said the amount.
const cook = '/recipe/yellow-kartoffelgratin/cook';

test('A step shows its picture and the amount in the sentence', async ({ page }) => {
  await page.goto(`${cook}#schritt-3`);
  const step = page.locator('#schritt-3');
  await expect(step).toHaveClass(/is-current/);
  await expect(step.locator('.step-picture')).toBeVisible();
  await expect(step.locator('.step-picture')).toHaveAttribute('data-scene', 'cut');
  await expect(step.locator('.step-amount')).toHaveText(/^\d+\sg Kartoffeln$/);
  await expect(step.locator('.cook-step__uses').filter({ hasText: 'Kartoffeln' })).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  // Picture and words never lie on top of each other.
  const picture = (await step.locator('.step-picture').boundingBox())!;
  const text = (await step.locator('.cook-step__text').boundingBox())!;
  expect(picture.y + picture.height <= text.y || picture.x + picture.width <= text.x).toBe(true);
});

test('Laying out shows tiles that fit the screen and can be ticked off', async ({ page }) => {
  await page.goto(cook);
  const tile = page.locator('.cook-step__tiles [data-cook-check]').first();
  await tile.click();
  await expect(tile).toHaveAttribute('aria-pressed', 'true');
  await expectNoHorizontalScroll(page);
});

test('A phone on its side keeps the words, not the picture', async ({ page }) => {
  await page.setViewportSize({ width: 844, height: 390 });
  await page.goto(`${cook}#schritt-3`);
  await expect(page.locator('#schritt-3 .cook-step__text')).toBeInViewport();
  await expect(page.locator('#schritt-3 .step-picture')).toBeHidden();
});

test('An amount never breaks between its number and its unit', async ({ page }) => {
  await page.goto('/recipe/journey-at/cook#schritt-2');
  const amounts = page.locator('#schritt-2 .step-amount');
  await expect(amounts.first()).toBeVisible();
  for (const text of await amounts.allTextContents()) {
    expect(text.replace(/ \(.*$/, '')).not.toMatch(/\d (?:g|ml|dl|EL|TL)\b/);
    expect(text).not.toMatch(/\([^)]* /);
  }
});

test('The catalogue shows the real tiles', async ({ page }) => {
  await page.goto('/design');
  const tiles = page.locator('#ds-cook ~ .cook-step__tiles');
  await expect(tiles.locator('[data-cook-check]')).toHaveCount(3);
  await expect(tiles.locator('svg.ing-icon, .amount-line__qty').first()).toBeVisible();
});

test('The comma behind a long substitute never starts a line', async ({ page }) => {
  await page.goto('/recipe/journey-at/cook#schritt-1');
  const open = page.locator('#schritt-1 .adapted-open').first();
  await expect(open).toBeVisible();
  await expect(open).toHaveText(/,$/);
  await expectNoHorizontalScroll(page);
});
