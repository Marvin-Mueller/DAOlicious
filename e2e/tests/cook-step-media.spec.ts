import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Pictures per step (docs/features/step-media.md, wish 41b): the demo chicken rice has a picture on its last
// step. The cooking mode shows it under the step text, loaded and within the screen; tapping
// it opens the picture at full size. The recipe page only marks the step.

const recipe = '/recipe/green-haehnchen-reis';

test('A step picture shows in the cooking mode and opens at full size', async ({ page, context }) => {
  await page.goto(`${recipe}/kochen`);
  const step = await page.locator('[data-step]').filter({ has: page.locator('.cook-step__media') }).first().getAttribute('id');
  expect(step).not.toBeNull();
  await page.goto(`${recipe}/kochen#${step}`);
  const screen = page.locator(`#${step}`);
  await expect(screen).toBeVisible();
  await expect(screen.locator('.cook-step__label')).toContainText('Schritt 5 von 5');

  const picture = screen.getByRole('img', { name: 'So sieht Schritt 5 aus' });
  await expect(picture).toBeVisible();
  expect(await picture.evaluate((img: HTMLImageElement) => img.naturalWidth)).toBeGreaterThan(0);
  const box = await picture.boundingBox();
  const viewport = page.viewportSize();
  expect(box!.height).toBeLessThanOrEqual(viewport!.height * 0.4 + 1);
  await expectNoHorizontalScroll(page);

  const opened = context.waitForEvent('page');
  await picture.click();
  const full = await opened;
  await expect(full).toHaveURL(/\/recipe-images\/green-haehnchen-reis-s5\.jpg$/);
  await full.close();
  await expect(screen).toBeVisible();
});

test('The recipe page marks the step with a picture without showing it', async ({ page }) => {
  await page.goto(recipe);
  const marks = page.locator('.steps .steps__media');
  await expect(marks).toHaveCount(1);
  await expect(page.locator('.steps__item').nth(4).getByRole('img', { name: 'Bild oder Video im Kochmodus' })).toBeVisible();
  await expect(page.locator('.steps img')).toHaveCount(0);
});
