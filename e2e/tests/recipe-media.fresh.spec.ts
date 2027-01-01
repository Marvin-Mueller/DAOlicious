import type { Page } from '@playwright/test';
import { test, expect, openExtra } from './fixtures';

// Adding a video or photo from the "⋯" sheet: the sheet closes, the page stands at the result.
const link = async (page: Page, url: string) => {
  await page.locator('button[data-tour="recipe-more"]').click();
  await page.locator('#recipe-more [popovertarget="video-add"]').click();
  await page.getByLabel('Link zum Video').fill(url);
  await page.getByRole('button', { name: 'Hinzufügen', exact: true }).click();
};

test('A linked video, a refused link and a photo are seen at once', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelgratin');
  await link(page, 'http://example.org/film');
  const refused = page.getByText('Das ist kein gültiger Link.');
  await expect(refused).toBeInViewport();
  // A trial click fails when a sheet still covers it.
  await refused.click({ trial: true });

  await link(page, 'https://example.org/film');
  const remove = page.getByRole('button', { name: /^Video von .+ entfernen$/ });
  await expect(remove).toBeInViewport();
  await remove.click({ trial: true });

  await page.locator('button[data-tour="recipe-more"]').click();
  await page.locator('#recipe-more [popovertarget="photo-add"]').click();
  const png = await page.evaluate(() => {
    const canvas = Object.assign(document.createElement('canvas'), { width: 60, height: 40 });
    canvas.getContext('2d')!.fillRect(0, 0, 60, 40);
    return canvas.toDataURL('image/png').split(',')[1];
  });
  await page.locator('#photo-add input[type="file"]').setInputFiles({ name: 'a.png', mimeType: 'image/png', buffer: Buffer.from(png, 'base64') });
  const thumb = page.locator('.gallery__thumb');
  await expect(thumb).toBeInViewport();
  await thumb.click();
  await page.locator('#photo-viewer .viewer__remove').first().click();
  await expect(thumb).toHaveCount(0);

  await openExtra(page, '.recipe__photos');
  await remove.click();
  await expect(remove).toHaveCount(0);
});
