import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Own step photos (docs/features/step-media.md point 4, wish 41b stage 2): on the cooking mode's step,
// "Foto zu diesem Schritt" sends the chosen picture at once; the page comes back to the same
// screen and shows "Euer Foto" instead of the source's picture; the cross removes it and the
// source's picture is back. Runs in the second household (project "handy-fresh"), so the
// demo household's step picture spec is not touched; it removes its photo again.

// A 2 x 2 px PNG: enough for the browser to shrink and the server to check.
const png = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGM4UaEBRAwQCgAp7gWhjAnOiAAAAABJRU5ErkJggg==',
  'base64');

const recipe = '/recipe/green-haehnchen-reis';

test('Cooking mode: an own photo replaces the step picture and goes again', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto(`${recipe}/kochen`);
  const id = await page.locator('[data-step]').filter({ has: page.locator('.cook-step__media') }).last().getAttribute('id');
  expect(id).not.toBeNull();
  await page.goto(`${recipe}/kochen#${id}`);
  const screen = page.locator(`#${id}`);
  await expect(screen.getByRole('img', { name: 'So sieht Schritt 5 aus' })).toBeVisible();

  try {
    await screen.locator('input[type=file][name=file]').setInputFiles({ name: 'schritt.png', mimeType: 'image/png', buffer: png });

    // Back on the same screen, with the own picture instead of the source's.
    await expect(page).toHaveURL(new RegExp(`#${id}$`));
    const own = screen.getByRole('img', { name: 'Euer Foto zu Schritt 5' });
    await expect(own).toBeVisible();
    await expect(own).toHaveAttribute('src', /\/rezept\/foto\/[0-9a-f]{32}\.jpg$/);
    await expect.poll(() => own.evaluate(img => (img as HTMLImageElement).complete ? (img as HTMLImageElement).naturalWidth : 0)).toBeGreaterThan(0);
    await expect(screen.getByText('Euer Foto', { exact: true })).toBeVisible();
    await expect(screen.getByRole('img', { name: 'So sieht Schritt 5 aus' })).toHaveCount(0);
    await expect(screen.getByText('Foto zu diesem Schritt')).toHaveCount(0);
    await expectNoHorizontalScroll(page);
  } finally {
    // The cross brings the source's picture back, still on this screen.
    await screen.getByRole('button', { name: 'Foto zu Schritt 5 entfernen' }).click();
  }

  await expect(screen.getByRole('img', { name: 'So sieht Schritt 5 aus' })).toBeVisible();
  await expect(screen.getByText('Foto zu diesem Schritt')).toBeVisible();
  await expect(page).toHaveURL(new RegExp(`#${id}$`));
  expect(errors).toEqual([]);
});
