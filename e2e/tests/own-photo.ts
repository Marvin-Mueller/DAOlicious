import type { Page } from '@playwright/test';
import { expect, afterPost } from './fixtures';

/** Gives a recipe a light own photo of 600 x 400 as its picture while `check` runs. */
export const withSmallPhoto = (page: Page, recipe: string, check: () => Promise<void>): Promise<void> =>
  withPhoto(page, recipe, { width: 600, height: 400, colour: '#e9e2d6' }, check);

/** Gives a recipe an own photo of one colour as its picture while `check` runs. */
export async function withPhoto(page: Page, recipe: string, photo: { width: number; height: number; colour: string }, check: () => Promise<void>): Promise<void> {
  const own = page.locator('#photo-viewer form[action="/recipes/photo/delete"]');
  await page.goto(`/recipe/${recipe}`);
  await page.locator('button[data-tour="recipe-more"]').click();
  await page.locator('#recipe-more [popovertarget="photo-add"]').click();
  const png = await page.evaluate(({ width, height, colour }) => {
    const canvas = Object.assign(document.createElement('canvas'), { width, height });
    const pen = canvas.getContext('2d')!;
    pen.fillStyle = colour;
    pen.fillRect(0, 0, width, height);
    return canvas.toDataURL('image/png').split(',')[1];
  }, photo);
  // As at the end of the cooking mode: the photo becomes the recipe's picture, not one more in the gallery.
  await page.locator('form:has(#photo-add input[type="file"]), #photo-add form').first()
    .evaluate(form => form.insertAdjacentHTML('beforeend', '<input type="hidden" name="titelbild" value="1">'));
  await page.locator('#photo-add input[type="file"]').setInputFiles({ name: 'small.png', mimeType: 'image/png', buffer: Buffer.from(png, 'base64') });
  await expect(own).toHaveCount(1);
  try {
    await check();
  } finally {
    await page.goto(`/recipe/${recipe}`);
    await afterPost(page, () => own.evaluate(form => (form as HTMLFormElement).requestSubmit()));
    await expect(own).toHaveCount(0);
  }
}
